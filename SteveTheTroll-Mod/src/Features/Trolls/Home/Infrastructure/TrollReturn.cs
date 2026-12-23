// TrollReturn.cs - D-162 (user 2026-10-31): a tamed troll that ends up further than 2000 m from its hub ...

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
    private const int PipelineFact = 2;
    private const float WhyLogPause = 10f;

    private const float WaypointMetres = 30f;
    private static readonly Dictionary<int, float> Said = new();

    /// Called once a second for each own troll (TrollIdle). Expected outcome: true = the troll walks back (already, or
    /// it starts now) and must not be given another job.
    private static readonly HubReturnPipeline Returns = new();

    private static readonly Dictionary<int, float> WhyLogged = new();

    /// One AI step (MonsterAI.UpdateAI prefix). Expected outcome: true = the walk drove the troll this frame (the
    /// game's AI is skipped).
    // D-175 (Architecture V2, P3 leftover "TrollReturn still owns its walking"): the walk goes through the troll's
    // movement capability (TrollContext), built once
    private TrollContext _ctx;

    private HubInfo _hub;
    private float _nextLog;
    private float _start;

    /// The hub the troll should walk back to: the one chosen by hand if it still exists, else its owner's nearest (any
    /// distance). `distance` = flat metres (-1 = none).
    internal static HubInfo Target(Character c, out float distance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.Target", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.Target", RuleLog.StatusSeconds, $"TrollReturn.Target(c={c})");
        }

        distance = -1f;
        ZDO z = TrollTaming.Zdo(c);
        long owner = z != null && ModSettings.HubsOn ? TrollTaming.Owner(c) : 0L;
        HubInfo h = owner != 0L ? Assigned(z, c, owner, out distance) : null;
        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.Target:71", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.Target:71", RuleLog.StatusSeconds, $"TrollReturn.Target: returns {h}");
        }

        return h;
    }

    // The hub a troll belongs to: the one the player assigned (HubRegistry.AssignKey), else the nearest of the owner's.
    // Expected outcome: the hub with `distance` from its outer edge (D-217: AutoReach / FarmLeash count from there), or
    // null with -1 / the registry's value when the owner has none.
    private static HubInfo Assigned(ZDO z, Character c, long owner, out float distance)
    {
        distance = -1f;
        int manual = z.GetInt(HubRegistry.AssignKey);
        HubInfo h = manual > 0 ? HubRegistry.Find(owner, manual) : null;
        if (h == null)
        {
            h = HubRegistry.Nearest(owner, c.transform.position, out distance);
        }

        if (h != null)
        {
            distance = HubGeometry.FromEdge(h.Pos, c.transform.position);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.Assigned:98", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.Assigned:98", RuleLog.StatusSeconds,
                $"TrollReturn.Assigned: returns {h} - distance {distance}, inputs (owner={owner})");
        }

        return h;
    }

    internal static bool Check(Character c, MonsterAI ai)
    {
        bool result = c != null && ai != null && CheckHub(c, ai);
        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.Check:108", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.Check:108", RuleLog.StatusSeconds,
                $"TrollReturn.Check: returns {result} - inputs (c={c}, ai={ai})");
        }

        return result;
    }

    private static bool CheckHub(Character c, MonsterAI ai)
    {
        bool result;
        TrollReturn running = c.GetComponent<TrollReturn>();
        float d;
        HubInfo hub = Target(c, out d);
        if (running != null)
        {
            running._hub = hub;
            result = true;
        }
        else
        {
            // D-173 (Architecture V2, P7): HubReturnPipeline.Start decides (owner, then HubRules.ShouldStartReturn);
            // the cheap distance test first keeps the component reads off most trolls
            result = HubRules.ShouldReturn(hub != null, d, false) && TryStart(c, ai, hub, d);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.CheckHub:134", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.CheckHub:134", RuleLog.StatusSeconds,
                $"TrollReturn.CheckHub: returns {result} - inputs (c={c}, hub={hub}, d={d})");
        }

        return result;
    }

    // Asks the start pipeline; on yes the troll walks back (the farmer component goes), on no the reasons are logged.
    private static bool TryStart(Character c, MonsterAI ai, HubInfo hub, float d)
    {
        TrollFarmer farmer = c.GetComponent<TrollFarmer>();
        ZNetView view = c.GetComponent<ZNetView>();
        bool ownerHere = view != null && view.IsValid() && view.IsOwner();
        OperationResponse<bool> start = Returns.Start(new HubReturnInput
        {
            TrollOwner = ownerHere,
            HasHub = hub != null,
            Distance = d,
            FollowOrder = ai.GetFollowTarget() != null,
            Arriving = c.GetComponent<TrollArrival>() != null,
            OwnerWears = TrollHome.OwnerWears(c),
            Fighting = ai.GetTargetCreature() != null || c.GetComponent<TrollRage>() != null,
            Unloading = farmer != null && farmer.Unloading
        });
        bool started = start.IsSuccess && start.Value;
        if (started)
        {
            BeginReturn(c, ai, hub, d, farmer);
        }
        else
        {
            LogNoWalk(c, ai, hub, d, new[] { ownerHere, farmer != null && farmer.Unloading, start.IsSuccess });
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.TryStart:169", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.TryStart:169", RuleLog.StatusSeconds,
                $"TrollReturn.TryStart: returns {started} - inputs (c={c}, hub={hub}, d={d})");
        }

        return started;
    }

    // 2026-11-05 (final gate run 3, hub-walk-back: a troll 1 km from its hub did not walk back and nothing said why):
    // the refusal names every input, once per 10 s per troll. `facts` = owner here, unloading, pipeline ok.
    private static void LogNoWalk(Character c, MonsterAI ai, HubInfo hub, float d, bool[] facts)
    {
        float next;
        int key = c.GetInstanceID();
        if (!WhyLogged.TryGetValue(key, out next) || Time.time >= next)
        {
            WhyLogged[key] = Time.time + WhyLogPause;
            Character prey = ai.GetTargetCreature();
            bool follow = ai.GetFollowTarget() != null;
            ModLog.Decision("TrollReturn.start", "no walk back", "troll " + TrollTaming.Tag(c) + ", " +
                                                                 d.ToString("F0", CultureInfo.InvariantCulture) + " m from hub, owner here " +
                                                                 facts[0] + ", follow order " + follow +
                                                                 ", pipeline ok " + facts[PipelineFact]);
            if (!facts[PipelineFact] && facts[0])
            {
                FlightRecorder.Dump("TrollReturn: the start pipeline failed for " + TrollTaming.Tag(c) +
                                    " although this client owns it (" + d.ToString("F0", CultureInfo.InvariantCulture) + " m from the hub)");
            }

            ModLog.Verbose("TrollReturn: " + TrollTaming.Tag(c) + " is " + d.ToString("F0", CultureInfo.InvariantCulture) + " m from " +
                           hub.Name + " but does not walk back - owner here " + facts[0] + ", follow order " + follow +
                           ", arriving " + (c.GetComponent<TrollArrival>() != null) + ", owner wears slippers " +
                           TrollHome.OwnerWears(c) + ", AI target " + (prey != null ? prey.name : "none") +
                           ", rage " + (c.GetComponent<TrollRage>() != null) + ", unloading " + facts[1] +
                           (facts[PipelineFact] ? "" : ", pipeline error"));
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.LogNoWalk:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.LogNoWalk:0", RuleLog.StatusSeconds,
                $"TrollReturn.LogNoWalk: done - inputs (c={c}, hub={hub}, d={d})");
        }
    }

    private static void BeginReturn(Character c, MonsterAI ai, HubInfo hub, float d, TrollFarmer farmer)
    {
        if (farmer != null)
        {
            Destroy(farmer);
        }

        TrollReturn r = c.gameObject.AddComponent<TrollReturn>();
        r._hub = hub;
        r._start = Time.time;
        ai.SetPatrolPoint();
        ModLog.Info("TrollReturn: " + TrollTaming.Tag(c) + " is " + d.ToString("F0", CultureInfo.InvariantCulture) + " m from " + hub.Name +
                    " (more than " + HubRules.AutoReach.ToString("0", CultureInfo.InvariantCulture) +
                    " m) and has no follow order - walks back to the " + HubRules.FarmLeash.ToString("0", CultureInfo.InvariantCulture) +
                    " m farm zone");
        if (Player.m_localPlayer != null && TrollTaming.Owner(c) == Player.m_localPlayer.GetPlayerID())
        {
            Notify.Show(
                Loc.T("stevethetroll_hub_return", TrollTaming.ShownName(r), d.ToString("0", CultureInfo.InvariantCulture), hub.Name,
                    HubRules.FarmLeash.ToString("0", CultureInfo.InvariantCulture)), Notify.Kind.Farm);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.BeginReturn:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollReturn.BeginReturn:0", RuleLog.StatusSeconds,
                $"TrollReturn.BeginReturn: done - inputs (c={c}, hub={hub}, d={d})");
        }
    }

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

        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.Step:258", RuleLog.StatusSeconds))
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
        float d = _hub != null ? HubGeometry.FromEdge(_hub.Pos, transform.position) : -1f;
        bool fighting = ai.GetTargetCreature() != null || GetComponent<TrollRage>() != null ||
                        GetComponent<TrollChase>() != null || GetComponent<TrollSlam>() != null;
        ZNetView view = GetComponent<ZNetView>();
        OperationResponse<HubRules.ReturnStep> step = Returns.Step(new HubReturnInput
        {
            TrollOwner = view != null && view.IsValid() && view.IsOwner(),
            HasHub = _hub != null,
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.Decide:299", RuleLog.StatusSeconds))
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.Act:326", RuleLog.StatusSeconds))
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
                    TrollTaming.Tag(c) + " " + d.ToString("F0", CultureInfo.InvariantCulture) + " m from " + _hub.Name +
                    ", walking back for " + (Time.time - _start).ToString("F0", CultureInfo.InvariantCulture) + " s");
            }
        }

        Vector3 dir = _hub.Pos - transform.position;
        dir.y = 0f;
        Vector3 ahead = transform.position + dir.normalized * Mathf.Min(WaypointMetres, dir.magnitude);
        // D-167: the walk back had no stuck detection at all; a hub is never abandoned, so a failed cycle only starts
        // the next one (turning the other way first)
        long ka;
        long kb;
        RecoveryKeys.KeyOfHub(_hub.Pos, out ka, out kb);
        if (!rec.Tick(dt, _hub.Pos, ka, kb, false, true, null))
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollReturn.WalkBack:0", RuleLog.StatusSeconds))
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
        ModLog.Info("TrollReturn: " + TrollTaming.Tag(c) + " is back inside the farm zone of " + _hub.Name + " (" +
                    d.ToString("F0", CultureInfo.InvariantCulture) + " m, " + (Time.time - _start).ToString("F0", CultureInfo.InvariantCulture) + " s) - farms again");
        string name = _hub.Name;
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
