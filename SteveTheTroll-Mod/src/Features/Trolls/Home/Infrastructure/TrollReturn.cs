using System.Collections.Generic;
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
    private float _nextLog, _start;

    /// The hub the troll should walk back to: the one chosen by hand if it still exists, else its owner's nearest (any
    /// distance). `distance` = flat metres (-1 = none).
    internal static HubInfo Target(Character c, out float distance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Target", 2d))
        {
            ModLog.Every("TrollReturn.Target", 2d, $"TrollReturn.Target(c={c})");
        }

        distance = -1f;
        ZDO z = TrollTaming.Zdo(c);
        if (z == null || !ModSettings.HubsOn)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Target:57", 2d))
                {
                    ModLog.Every("TrollReturn.Target:57", 2d,
                        $"TrollReturn.Target: returns null (line 57) - inputs (c={c})");
                }

                return null;
            }
        }

        long owner = TrollTaming.Owner(c);
        if (owner == 0L)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Target:63", 2d))
                {
                    ModLog.Every("TrollReturn.Target:63", 2d,
                        $"TrollReturn.Target: returns null (line 63) - inputs (c={c})");
                }

                return null;
            }
        }

        HubInfo h = null;
        int manual = z.GetInt(HubRegistry.AssignKey);
        if (manual > 0)
        {
            h = HubRegistry.Find(owner, manual);
        }

        if (h == null)
        {
            h = HubRegistry.Nearest(owner, c.transform.position, out distance);
        }

        if (h != null)
        {
            distance = HubGeometry.FromEdge(h.Pos,
                c.transform.position); // D-217: AutoReach / FarmLeash count from the hub's outer edge
        }

        {
            HubInfo targetResult = h;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Target:83", 2d))
            {
                ModLog.Every("TrollReturn.Target:83", 2d, $"TrollReturn.Target: returns {targetResult} (line 83)");
            }

            return targetResult;
        }
    }

    internal static bool Check(Character c, MonsterAI ai)
    {
        if (c == null || ai == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Check:92", 2d))
                {
                    ModLog.Every("TrollReturn.Check:92", 2d,
                        $"TrollReturn.Check: returns false (line 92) - inputs (c={c}, ai={ai})");
                }

                return false;
            }
        }

        TrollReturn running = c.GetComponent<TrollReturn>();
        float d;
        HubInfo hub = Target(c, out d);
        if (running != null)
        {
            running._hub = hub;
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Check:101", 2d))
                {
                    ModLog.Every("TrollReturn.Check:101", 2d,
                        $"TrollReturn.Check: returns true (line 101) - inputs (c={c}, ai={ai})");
                }

                return true;
            }
        }

        // D-173 (Architecture V2, P7): HubReturnPipeline.Start decides (owner, then HubRules.ShouldStartReturn); the
        // cheap distance test first keeps the component reads off most trolls
        if (!HubRules.ShouldReturn(hub != null, d, false))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Check:107", 2d))
                {
                    ModLog.Every("TrollReturn.Check:107", 2d,
                        $"TrollReturn.Check: returns false (line 107) - inputs (c={c}, ai={ai})");
                }

                return false;
            }
        }

        TrollFarmer farmer = c.GetComponent<TrollFarmer>();
        ZNetView view = c.GetComponent<ZNetView>();
        OperationResponse<bool> start = Returns.Start(new HubReturnInput
        {
            TrollOwner = view != null && view.IsValid() && view.IsOwner(),
            HasHub = hub != null,
            Distance = d,
            FollowOrder = ai.GetFollowTarget() != null,
            Arriving = c.GetComponent<TrollArrival>() != null,
            OwnerWears = TrollHome.OwnerWears(c),
            Fighting = ai.GetTargetCreature() != null || c.GetComponent<TrollRage>() != null,
            Unloading = farmer != null && farmer.Unloading
        });
        if (!start.IsSuccess || !start.Value)
        {
            // 2026-11-05 (final gate run 3, hub-walk-back: a troll 1 km from its hub did not walk back and nothing said
            // why): the refusal names every input, once per 10 s per troll
            float next;
            int key = c.GetInstanceID();
            if (!WhyLogged.TryGetValue(key, out next) || Time.time >= next)
            {
                WhyLogged[key] = Time.time + 10f;
                Character prey = ai.GetTargetCreature();
                ModLog.Decision("TrollReturn.start", "no walk back", "troll " + TrollTaming.Tag(c) + ", " +
                                                                     d.ToString("F0") + " m from hub, owner here " +
                                                                     (view != null && view.IsValid() &&
                                                                      view.IsOwner()) + ", follow order " +
                                                                     (ai.GetFollowTarget() != null) + ", pipeline ok " +
                                                                     start.IsSuccess);
                if (!start.IsSuccess && view != null && view.IsValid() && view.IsOwner())
                {
                    FlightRecorder.Dump("TrollReturn: the start pipeline failed for " + TrollTaming.Tag(c) +
                                        " although this client owns it (" + d.ToString("F0") + " m from the hub)");
                }

                ModLog.Verbose("TrollReturn: " + TrollTaming.Tag(c) + " is " + d.ToString("F0") + " m from " +
                               hub.Name + " but does not walk back - owner here " +
                               (view != null && view.IsValid() && view.IsOwner()) + ", follow order " +
                               (ai.GetFollowTarget() != null) + ", arriving " +
                               (c.GetComponent<TrollArrival>() != null) + ", owner wears slippers " +
                               TrollHome.OwnerWears(c) + ", AI target " +
                               (prey != null ? prey.name : "none") + ", rage " + (c.GetComponent<TrollRage>() != null) +
                               ", unloading " + (farmer != null && farmer.Unloading) +
                               (start.IsSuccess ? "" : ", pipeline error"));
            }

            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Check:146", 2d))
                {
                    ModLog.Every("TrollReturn.Check:146", 2d,
                        $"TrollReturn.Check: returns false (line 146) - inputs (c={c}, ai={ai})");
                }

                return false;
            }
        }

        if (farmer != null)
        {
            Destroy(farmer);
        }

        TrollReturn r = c.gameObject.AddComponent<TrollReturn>();
        r._hub = hub;
        r._start = Time.time;
        ai.SetPatrolPoint();
        ModLog.Info("TrollReturn: " + TrollTaming.Tag(c) + " is " + d.ToString("F0") + " m from " + hub.Name +
                    " (more than " + HubRules.AutoReach.ToString("0") +
                    " m) and has no follow order - walks back to the " + HubRules.FarmLeash.ToString("0") +
                    " m farm zone");
        if (Player.m_localPlayer != null && TrollTaming.Owner(c) == Player.m_localPlayer.GetPlayerID())
        {
            Notify.Show(
                Loc.T("stevethetroll_hub_return", TrollTaming.ShownName(r), d.ToString("0"), hub.Name,
                    HubRules.FarmLeash.ToString("0")), Notify.Kind.Farm);
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Check:169", 2d))
            {
                ModLog.Every("TrollReturn.Check:169", 2d,
                    $"TrollReturn.Check: returns true (line 169) - inputs (c={c}, ai={ai})");
            }

            return true;
        }
    }

    internal bool Step(MonsterAI ai, float dt)
    {
        Character c = GetComponent<Character>();
        // T-217 R1: a ridden troll is not walked back to its hub (false = this step did not drive the troll)
        if (RiddenGate.Refuses(c, "TrollReturn.Step"))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Step:178", 2d))
                {
                    ModLog.Every("TrollReturn.Step:178", 2d,
                        $"TrollReturn.Step: returns false (line 178) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            }
        }

        if (c == null || c.IsDead())
        {
            Destroy(this);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Step:184", 2d))
                {
                    ModLog.Every("TrollReturn.Step:184", 2d,
                        $"TrollReturn.Step: returns false (line 184) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            }
        }

        var rec = TrollRecovery.Of(this); // D-167: a running rage / detour drives first
        if (rec.Busy && rec.Continue(dt))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Step:190", 2d))
                {
                    ModLog.Every("TrollReturn.Step:190", 2d,
                        $"TrollReturn.Step: returns true (line 190) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        float d = _hub != null ? HubGeometry.FromEdge(_hub.Pos, transform.position) : -1f;
        bool fighting = ai.GetTargetCreature() != null || GetComponent<TrollRage>() != null ||
                        GetComponent<TrollChase>() != null || GetComponent<TrollSlam>() != null;
        ZNetView view = GetComponent<ZNetView>();
        // D-173 (Architecture V2, P7): HubReturnPipeline.Step decides (owner, hub, then HubRules.ReturnNext)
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
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Step:211", 2d))
                {
                    ModLog.Every("TrollReturn.Step:211", 2d,
                        $"TrollReturn.Step: returns false (line 211) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            } // another client owns the troll: its AI runs there
        }

        if (!step.IsSuccess)
        {
            ModLog.Info("TrollReturn: " + TrollTaming.Tag(c) + " lost its hub - stops walking back");
            Destroy(this);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Step:218", 2d))
                {
                    ModLog.Every("TrollReturn.Step:218", 2d,
                        $"TrollReturn.Step: returns false (line 218) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            }
        }

        switch (step.Value)
        {
            case HubRules.ReturnStep.Cancel:
            {
                ModLog.Info("TrollReturn: " + TrollTaming.Tag(c) + " got a follow order - stops walking back");
                Destroy(this);
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Step:226", 2d))
                {
                    ModLog.Every("TrollReturn.Step:226", 2d,
                        $"TrollReturn.Step: returns false (line 226) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            }
            case HubRules.ReturnStep.Yield:
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Step:228", 2d))
                {
                    ModLog.Every("TrollReturn.Step:228", 2d,
                        $"TrollReturn.Step: returns false (line 228) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            }
            case HubRules.ReturnStep.Done:
            {
                Arrived(c, ai, d);
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Step:231", 2d))
                {
                    ModLog.Every("TrollReturn.Step:231", 2d,
                        $"TrollReturn.Step: returns true (line 231) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + 30f;
            ModLog.Every("TrollReturn.walk." + c.GetInstanceID(), 30d,
                TrollTaming.Tag(c) + " " + d.ToString("F0") + " m from " + _hub.Name +
                ", walking back for " + (Time.time - _start).ToString("F0") + " s");
        }

        // A hub 1 km away is far outside the loaded area (the game's path search fails for it): walk to a point a short
        // way ahead, a new one every step.
        Vector3 dir = _hub.Pos - transform.position;
        dir.y = 0f;
        Vector3 ahead = transform.position + dir.normalized * Mathf.Min(WaypointMetres, dir.magnitude);
        // D-167: the walk back had no stuck detection at all; a hub is never abandoned, so a failed cycle only starts
        // the next one (turning the other way first)
        long ka, kb;
        RecoveryKeys.KeyOfHub(_hub.Pos, out ka, out kb);
        if (rec.Tick(dt, _hub.Pos, ka, kb, false, true, null))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Step:251", 2d))
                {
                    ModLog.Every("TrollReturn.Step:251", 2d,
                        $"TrollReturn.Step: returns true (line 251) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        if (_ctx == null)
        {
            _ctx = new TrollContext(c);
        }

        ITrollMovement mv = _ctx.Capabilities.Movement;
        if (mv != null)
        {
            mv.MoveTo(dt, ahead, 0.5f, true);
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollReturn.Step:265", 2d))
            {
                ModLog.Every("TrollReturn.Step:265", 2d,
                    $"TrollReturn.Step: returns true (line 265) - inputs (ai={ai}, dt={dt})");
            }

            return true;
        }
    }

    private void Arrived(Character c, MonsterAI ai, float d)
    {
        ai.StopMoving();
        ai.SetPatrolPoint();
        {
            TrollRecovery rr = GetComponent<TrollRecovery>();
            if (rr != null)
            {
                rr.Reached();
            }
        }
        ModLog.Info("TrollReturn: " + TrollTaming.Tag(c) + " is back inside the farm zone of " + _hub.Name + " (" +
                    d.ToString("F0") + " m, " + (Time.time - _start).ToString("F0") + " s) - farms again");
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
