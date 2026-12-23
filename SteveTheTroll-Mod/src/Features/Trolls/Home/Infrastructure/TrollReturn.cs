// TrollReturn.cs - D-162 (user 2026-10-31): a tamed troll that ends up further than 2000 m from its hub ...

using Object = UnityEngine.Object;
using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using KydlCore.Core;
using KydlCore.Features.Diagnostics.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Application;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>
///     D-162 (user 2026-10-31): a tamed troll that ends up further than 2000 m from its hub with no follow order (the
///     player let it go far away) walks back to the hub until it is inside the 1950 m farm zone, then farms again. Only
///     two things stop the walk: the troll or the player (in range) is attacked - the combat / rage code drives (at the
///     50 % speed of HubSpeed when the hub is out of reach) and the walk goes on afterwards - and a new follow order.
///     The decisions are HubRules.ShouldReturn / ReturnNext.
/// </summary>
internal sealed class TrollReturn : MonoBehaviour
{
    private const float ArrivedMetres = 0.5f;
    private const double WalkLogSeconds = 30d;
    private const float LogPause = 30f;

    private const float WaypointMetres = 30f;
    private static readonly Dictionary<int, float> Said = new();

    /// Called once a second for each own troll (TrollIdle). Expected outcome: true = the troll walks back (already, or
    /// it starts now) and must not be given another job.
    internal static readonly HubReturnPipeline Returns = new();

    /// One AI step (MonsterAI.UpdateAI prefix). Expected outcome: true = the walk drove the troll this frame (the
    /// game's AI is skipped).
    // D-175 (Architecture V2, P3 leftover "TrollReturn still owns its walking"): the walk goes through the troll's
    // movement capability (TrollContext), built once
    private TrollContext _ctx;

    internal HubInfo Hub { get; set; }
    private float _nextLog;
    internal float Started { get; set; }

    internal bool Step(MonsterAI ai, float dt)
    {
        bool result = false;
        Character c = GetComponent<Character>();
        // T-217 R1: a ridden troll is not walked back to its hub (false = this step did not drive the troll)
        if (!RiddenGate.Refuses(c, "TrollReturn.Step"))
        {
            if (c == null || c.IsDead())
            {
                Destroy(this);
            }
            else
            {
                var rec = TrollRecovery.Of(this); // D-167: a running rage / detour drives first
                result = (rec.Busy && rec.Continue(dt)) || Decide(c, ai, dt, rec);
            }
        }

        if (RuleLog.Due("TrollReturn.Step:258", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.Step:258", RuleLog.StatusSeconds,
                $"TrollReturn.Step: returns {result} - inputs (ai={ai}, dt={dt})");
        }

        return result;
    }

    // D-173 (Architecture V2, P7): HubReturnPipeline.Step decides (owner, hub, then HubRules.ReturnNext).
    private bool Decide(Character c, MonsterAI ai, float dt, TrollRecovery rec)
    {
        bool result = false;
        float d = Hub != null ? HubGeometry.FromEdge(Hub.Pos, transform.position) : -1f;
        bool fighting = ai.GetTargetCreature() != null || GetComponent<TrollRage>() != null ||
                        GetComponent<TrollChase>() != null || GetComponent<TrollSlam>() != null;
        ZNetView view = GetComponent<ZNetView>();
        OperationResponse<HubRules.ReturnStep> step = Returns.Step(new HubReturnInput
        {
            TrollOwner = view != null && view.IsValid() && view.IsOwner(),
            HasHub = Hub != null,
            Distance = d,
            FollowOrder = ai.GetFollowTarget() != null,
            Arriving = false,
            OwnerWears = true,
            Fighting = fighting,
            Unloading = false
        });
        if (step.Status == ResponseStatus.Rejected)
        {
            result = false; // another client owns the troll: its AI runs there
        }
        else if (!step.IsSuccess)
        {
            ModLog.Info("TrollReturn: " + TrollTaming.Tag(c) + " lost its hub - stops walking back");
            Destroy(this);
        }
        else
        {
            result = Act(step.Value, c, ai, dt, d, rec);
        }

        if (RuleLog.Due("TrollReturn.Decide:299", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.Decide:299", RuleLog.StatusSeconds,
                $"TrollReturn.Decide: returns {result} - inputs (ai={ai}, dt={dt}, d={d})");
        }

        return result;
    }

    private bool Act(HubRules.ReturnStep next, Character c, MonsterAI ai, float dt, float d, TrollRecovery rec)
    {
        bool result = false;
        if (next == HubRules.ReturnStep.Cancel)
        {
            ModLog.Info("TrollReturn: " + TrollTaming.Tag(c) + " got a follow order - stops walking back");
            Destroy(this);
        }
        else if (next == HubRules.ReturnStep.Done)
        {
            Arrived(c, ai, d);
            result = true;
        }
        else if (next != HubRules.ReturnStep.Yield)
        {
            WalkBack(c, dt, d, rec);
            result = true;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("TrollReturn.Act:326", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.Act:326", RuleLog.StatusSeconds,
                $"TrollReturn.Act: returns {result} - inputs (next={next}, dt={dt}, d={d})");
        }

        return result;
    }

    // A hub 1 km away is far outside the loaded area (the game's path search fails for it): walk to a point a short way
    // ahead, a new one every step.
    private void WalkBack(Character c, float dt, float d, TrollRecovery rec)
    {
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogPause;

            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollReturn.walk." + c.GetInstanceID(), WalkLogSeconds,
                    TrollTaming.Tag(c) + " " + d.ToString("F0", CultureInfo.InvariantCulture) + " m from " + Hub.Name +
                    ", walking back for " + (Time.time - Started).ToString("F0", CultureInfo.InvariantCulture) + " s");
            }
        }

        Vector3 dir = Hub.Pos - transform.position;
        dir.y = 0f;
        Vector3 ahead = transform.position + dir.normalized * Mathf.Min(WaypointMetres, dir.magnitude);
        // D-167: the walk back had no stuck detection at all; a hub is never abandoned, so a failed cycle only starts
        // the next one (turning the other way first)
        long ka;
        long kb;
        RecoveryKeys.KeyOfHub(Hub.Pos, out ka, out kb);
        if (!rec.Tick(dt, Hub.Pos, ka, kb, false, true, null))
        {
            if (_ctx == null)
            {
                _ctx = new TrollContext(c);
            }

            ITrollMovement mv = _ctx.Capabilities.Movement;
            if (mv != null)
            {
                mv.MoveTo(dt, ahead, ArrivedMetres, true);
            }
        }

        if (RuleLog.Due("TrollReturn.WalkBack:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.WalkBack:0", RuleLog.StatusSeconds, $"TrollReturn.WalkBack: done - inputs (c={c}, dt={dt}, d={d})");
        }
    }

    private void Arrived(Character c, MonsterAI ai, float d)
    {
        ai.StopMoving();
        ai.SetPatrolPoint();
        TrollRecovery rr = GetComponent<TrollRecovery>();
        if (rr != null)
        {
            rr.Reached();
        }
        ModLog.Info("TrollReturn: " + TrollTaming.Tag(c) + " is back inside the farm zone of " + Hub.Name + " (" +
                    d.ToString("F0", CultureInfo.InvariantCulture) + " m, " + (Time.time - Started).ToString("F0", CultureInfo.InvariantCulture) + " s) - farms again");
        string name = Hub.Name;
        if (Player.m_localPlayer != null && TrollTaming.Owner(c) == Player.m_localPlayer.GetPlayerID())
        {
            Notify.Show(Loc.T("stevethetroll_hub_return_done", TrollTaming.ShownName(this), name), Notify.Kind.Farm);
        }

        ZDO z = TrollTaming.Zdo(c);
        string focus = z != null ? TrollFocus.Normalize(z.GetString(TrollRegistry.FocusKey)) : "";
        bool full = z != null && BackpackStore.IsFullCached(z);
        Destroy(this);
        if (full)
        {
            TrollOrderService.Send(new UnloadCommand(c));
        }
        else
        {
            TrollOrderService.Send(new FarmFocusCommand(c, focus, true));
        }
    }
}
