using System;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>Part 2 of TrollFarmer (split out so the class stays under the size limit).</summary>
internal sealed partial class TrollFarmer
{
    // ---- the swing ladder's actions ----

    /// 2026-11-09 (agent24-y4: an injected spot was replaced by the first swing at a NEW source, even when injected and
    /// filled in one call): true while the troll works on a source whose place it already remembered - nothing but a
    /// NEW source can replace the spot now, and a full pack is seen before the next source is chosen. Used by the test
    /// hooks. Expected outcome: false between sources.
    internal bool SpotSettled => Target != null && Target == _rememberedFor;

    private bool OnNoWeapon()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnNoWeapon: entered (tick {Environment.TickCount})");
        }

        bool keep = _tool.Wait(_me);
        if (!keep)
        {
            Destroy(this);
        }

        {
            bool onNoWeapon = keep;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnNoWeapon:38", 2d))
            {
                ModLog.Every("TrollFarmer.OnNoWeapon:38", 2d,
                    $"TrollFarmer.OnNoWeapon: returns {onNoWeapon} (line 38)");
            }

            return onNoWeapon;
        }
    }

    // Search / travel / walk / swing (the work part of the old Step).
    private bool Work()
    {
        _tool.Found();
        float dt = _dt;
        if ((Target == null || _hit == null) && Time.time >= _nextSearch)
        {
            Search();
        }

        if (GoingHome)
        {
            {
                bool goingHome = GoingHome;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:53", 2d))
                {
                    ModLog.Every("TrollFarmer.Work:53", 2d, $"TrollFarmer.Work: returns {goingHome} (line 53)");
                }

                return goingHome;
            }
        }

        if (Target == null || _hit == null)
        {
            {
                bool workResult = Target != null || (Travelling && Travel(dt));
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:58", 2d))
                {
                    ModLog.Every("TrollFarmer.Work:58", 2d, $"TrollFarmer.Work: returns {workResult} (line 58)");
                }

                return workResult;
            }
        }

        FarmReservations.Hold(Target, Me);
        Vector3 point = FarmAim.Point(Target, ref _hit, transform.position);
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        float d = flat.magnitude;
        bool tree = Target.GetComponent<TreeBase>() != null;
        float reach = tree
            ? ModSettings.FarmReach.Value
            : Mathf.Min(Mathf.Max(1.5f, _weapon.m_shared.m_aiAttackRange), ModSettings.FarmReach.Value + 1f);
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogSeconds;
            ModLog.Verbose("TrollFarmer: " + TrollTaming.Tag(this) + " -> " + Target.name + " (" +
                           TrollFarming.KindOf(Target) + ", " + CurrentItem + ") " + d.ToString("F1") + " m, reach " +
                           reach.ToString("F1")
                           + " m, height diff " + (point.y - transform.position.y).ToString("F1") + " m, " + _ladder +
                           ", attacks " + Attacks + ", stuck " + _approach.StuckSeconds.ToString("F1") + " s");
        }

        if (d > reach && Time.time >= _stepUntil)
        {
            _approach.Update(d, dt);
        }

        ApproachAction how = ApproachRules.Decide(Time.time < _stepUntil, d, reach, _approach.StuckSeconds);
        if (how == ApproachAction.Stepping)
        {
            Movement.MoveTo(dt, _stepTo, 0.3f, false);
            {
                bool workValue = how == ApproachAction.Stepping;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:89", 2d))
                {
                    ModLog.Every("TrollFarmer.Work:89", 2d, $"TrollFarmer.Work: returns {workValue} (line 89)");
                }

                return workValue;
            }
        } // a step forward after a dry try (D-051)

        TrollRecovery rec = GetComponent<TrollRecovery>();
        if (how == ApproachAction.Walk)
        {
            // D-167 (user spec): stuck detection, rage, detours and the 120 s blacklist per troll + resource are
            // TrollRecovery (replaces the 8 s give-up of D-063)
            long ka, kb;
            RecoveryKeys.KeyOf(Target, out ka, out kb);
            rec = TrollRecovery.Of(this);
            if (rec.Tick(dt, point, ka, kb, true, !_friend.Active,
                    Target)) // D-232: a detour around a friend is an intentional sidestep, not 'stuck'
            {
                {
                    bool work2 = how == ApproachAction.Walk;
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:101", 2d))
                    {
                        ModLog.Every("TrollFarmer.Work:101", 2d,
                            $"TrollFarmer.Work: returns {work2} (line 101)");
                    }

                    return work2;
                }
            }

            if (rec.TakeAbandon())
            {
                GiveUp("cannot reach it (" + d.ToString("F1") + " m, two complete recovery cycles failed)");
                {
                    bool work3 = Target == null;
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:107", 2d))
                    {
                        ModLog.Every("TrollFarmer.Work:107", 2d,
                            $"TrollFarmer.Work: returns {work3} (line 107)");
                    }

                    return work3;
                }
            }

            Vector3 around;
            if (_friend.Check(gameObject, point, Target.name, out around))
            {
                Movement.MoveTo(dt, around, 0.6f, false);
                {
                    bool work4 = how == ApproachAction.Walk;
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:114", 2d))
                    {
                        ModLog.Every("TrollFarmer.Work:114", 2d,
                            $"TrollFarmer.Work: returns {work4} (line 114)");
                    }

                    return work4;
                }
            } // D-151: around it, not into it

            Movement.MoveTo(dt, point, reach * 0.7f, false);
            {
                bool work5 = how == ApproachAction.Walk;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:118", 2d))
                {
                    ModLog.Every("TrollFarmer.Work:118", 2d, $"TrollFarmer.Work: returns {work5} (line 118)");
                }

                return work5;
            }
        }

        // D-062 (TEST-026): right at it and not getting closer for 0.5 s -> swings from here
        _approach.Reset();
        if (rec != null)
        {
            rec.Reached(); // D-167: at the resource: its failure counter starts again
        }

        Movement.Stop();
        Movement.LookAt(point);
        bool inAttack = _ctx.Capabilities.Combat.InAttack,
            waiting = Time.time < _nextAttack,
            looking = Movement.IsLookingAt(point, LookAngle);
        if (inAttack || waiting || !looking)
        {
            // 2026-11-06 (run 144859: a troll stood 2.6 m from a stump for 30 s without one swing and no line said
            // why): every reason that holds the swing back, with its value
            ModLog.Every("TrollFarmer.swingGate." + GetInstanceID(), 3.0,
                "TrollFarmer: " + TrollTaming.Tag(this) + " is at " + Target.name + " (" + d.ToString("F1") +
                " m, reach " + reach.ToString("F1") + " m) but does not swing: InAttack " + inAttack +
                ", attack gap left " + Mathf.Max(0f, _nextAttack - Time.time).ToString("F2") + " s, looking at it " +
                looking + " (limit " + LookAngle.ToString("F0") + " deg), " + Attacks + " attack(s) so far, " +
                _ladder);
            {
                bool work6 = how == ApproachAction.AtTarget;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:137", 2d))
                {
                    ModLog.Every("TrollFarmer.Work:137", 2d, $"TrollFarmer.Work: returns {work6} (line 137)");
                }

                return work6;
            }
        }

        _stepTo = transform.position + flat.normalized * StepMetres;
        _aimDy = point.y - transform.position.y;
        OperationResponse<bool> swing = _executor.Execute(_ladder.Next(Revision()));
        {
            bool work7 = swing.IsSuccess ? swing.Value : swing.IsSuccess;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:143", 2d))
            {
                ModLog.Every("TrollFarmer.Work:143", 2d, $"TrollFarmer.Work: returns {work7} (line 143)");
            }

            return work7;
        }
    }

    private bool OnSwing()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnSwing: entered (tick {Environment.TickCount})");
        }

        if (!_me.IsItemEquiped(_weapon))
        {
            _me.EquipItem(_weapon, false);
        }

        if (_me.StartAttack(null, false))
        {
            Attacks++;
            if (Target != null && Target != _rememberedFor)
            {
                _rememberedFor = Target; // the place it really worked on (D-163), written once per source
                Spots.Remember(Target.transform.position);
                FarmHomeTrip.Note(GetComponent<Character>(), TripGrammar.SpotRemembered, Target.name);
            }

            _ladder.Swung();
            _nextAttack = Time.time + MinAttackGap; // D-048: keep swinging
        }

        {
            bool onSwing = Target != null;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnSwing:174", 2d))
            {
                ModLog.Every("TrollFarmer.OnSwing:174", 2d, $"TrollFarmer.OnSwing: returns {onSwing} (line 174)");
            }

            return onSwing;
        }
    }

    private bool OnStepForward()
    {
        _stepUntil = Time.time + StepSeconds;
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " no damage on " + Target.name + " - steps " +
                    StepMetres + " m forward, " + _ladder);
        {
            bool onStepForward = _stepUntil > Time.time;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnStepForward:182", 2d))
            {
                ModLog.Every("TrollFarmer.OnStepForward:182", 2d,
                    $"TrollFarmer.OnStepForward: returns {onStepForward} (line 182)");
            }

            return onStepForward;
        }
    }

    private bool OnGiveUpDry()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnGiveUpDry: entered (tick {Environment.TickCount})");
        }

        GiveUp(SwingLadder.Tries + " tries of " + SwingLadder.SwingsPerTry + " swings without damage (height diff " +
               _aimDy.ToString("F1") + " m)");
        {
            bool onGiveUpDry = Target == null;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnGiveUpDry:190", 2d))
            {
                ModLog.Every("TrollFarmer.OnGiveUpDry:190", 2d,
                    $"TrollFarmer.OnGiveUpDry: returns {onGiveUpDry} (line 190)");
            }

            return onGiveUpDry;
        }
    }

    private uint Revision()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.Revision: entered (tick {Environment.TickCount})");
        }

        ZNetView v = Target != null ? Target.GetComponent<ZNetView>() : null;
        ZDO z = v != null && v.IsValid() ? v.GetZDO() : null;
        {
            uint revision = z != null ? z.DataRevision : 0u;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Revision:198", 2d))
            {
                ModLog.Every("TrollFarmer.Revision:198", 2d,
                    $"TrollFarmer.Revision: returns {revision} (line 198)");
            }

            return revision;
        }
    }

    private void ResetTries()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ResetTries", 2d))
        {
            ModLog.Every("TrollFarmer.ResetTries", 2d,
                $"TrollFarmer.ResetTries: entered (tick {Environment.TickCount})");
        }

        _ladder.Reset();
        _approach.Reset();
        _stepUntil = 0f;
    }

    private void GiveUp(string why)
    {
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " gives up " + (Target != null ? Target.name : "?") +
                    ": " + why + " - tries another source");
        if (Target != null)
        {
            _bad[Target] = Time.time + BadSeconds;
        }

        Release();
        Target = null;
        _hit = null;
        ResetTries();
    }

    private bool IsBad(GameObject g)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsBad", 2d))
        {
            ModLog.Every("TrollFarmer.IsBad", 2d, $"TrollFarmer.IsBad(g={g})");
        }

        float until;
        if (g != null && !IdleRules.Reachable(g.transform.position.y - transform.position.y))
        {
            {
                bool isBad = g != null;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsBad:230", 2d))
                {
                    ModLog.Every("TrollFarmer.IsBad:230", 2d, $"TrollFarmer.IsBad: returns {isBad} (line 230)");
                }

                return isBad;
            } // D-149: not across cliffs
        }

        if (g != null && FarmReservations.HeldByOther(g, Me))
        {
            {
                bool isBadResult = g != null;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsBad:235", 2d))
                {
                    ModLog.Every("TrollFarmer.IsBad:235", 2d, $"TrollFarmer.IsBad: returns {isBadResult} (line 235)");
                }

                return isBadResult;
            } // D-151: another troll already works on it
        }

        if (g != null && RecoveryKeys.IsBlacklisted(GetComponent<Character>(), g))
        {
            {
                bool isBadValue = g != null;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsBad:240", 2d))
                {
                    ModLog.Every("TrollFarmer.IsBad:240", 2d, $"TrollFarmer.IsBad: returns {isBadValue} (line 240)");
                }

                return isBadValue;
            } // D-167: two failed recovery cycles for this troll + resource: 120 s
        }

        {
            bool isBad2 = g != null && _bad.TryGetValue(g, out until) && Time.time < until;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsBad:243", 2d))
            {
                ModLog.Every("TrollFarmer.IsBad:243", 2d, $"TrollFarmer.IsBad: returns {isBad2} (line 243)");
            }

            return isBad2;
        }
    }

    private void Release()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Release", 2d))
        {
            ModLog.Every("TrollFarmer.Release", 2d, $"TrollFarmer.Release: entered (tick {Environment.TickCount})");
        }

        FarmReservations.Release(Target, Me);
    }

    // D-062: a full backpack ends farming - the troll walks to the owner's bed (T-008e). Expected outcome: true = it is
    // full.
    private bool Full()
    {
        _nextFullCheck = Time.time + FullCheckSeconds;
        ZNetView view = GetComponent<ZNetView>();
        if (view == null || !view.IsValid() || !BackpackStore.IsFull(view.GetZDO()))
        {
            {
                bool isFull = IsFull;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Full:450", 2d))
                {
                    ModLog.Every("TrollFarmer.Full:450", 2d, $"TrollFarmer.Full: returns {isFull} (line 450)");
                }

                return isFull;
            }
        }

        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " backpack is full - goes to " +
                    HubRegistry.DestinationName(GetComponent<Character>()));
        if (Travelling && _toSpot)
        {
            FarmHomeTrip.Note(GetComponent<Character>(), TripGrammar.SpotCancelled, "backpack full");
        }

        if (!IsFull)
        {
            FarmHomeTrip.Note(GetComponent<Character>(), TripGrammar.Full);
        }

        GoingHome = true;
        Auto = true;
        IsFull = true;
        Target = null;
        _hit = null;
        CurrentItem = "";
        Travelling = false;
        if (IsMine())
        {
            Notify.Show(
                Loc.T("stevethetroll_backpack_full", Shown(), HubRegistry.DestinationName(GetComponent<Character>())),
                Notify.Kind.Farm);
        }

        {
            bool fullResult = IsFull;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Full:479", 2d))
            {
                ModLog.Every("TrollFarmer.Full:479", 2d, $"TrollFarmer.Full: returns {fullResult} (line 479)");
            }

            return fullResult;
        }
    }

    internal bool IsMine()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsMine", 2d))
        {
            ModLog.Every("TrollFarmer.IsMine", 2d, $"TrollFarmer.IsMine: entered (tick {Environment.TickCount})");
        }

        return TrollTaming.Owner(GetComponent<Character>()) ==
               (Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : -1L);
    }

    internal string Shown()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Shown", 2d))
        {
            ModLog.Every("TrollFarmer.Shown", 2d, $"TrollFarmer.Shown: entered (tick {Environment.TickCount})");
        }

        {
            string shownName = TrollTaming.ShownName(this);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Shown:492", 2d))
            {
                ModLog.Every("TrollFarmer.Shown:492", 2d, $"TrollFarmer.Shown: returns {shownName} (line 492)");
            }

            return shownName;
        }
    }

    /// The farmer removes itself (the game's AI runs again).
    internal void Remove()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Remove", 2d))
        {
            ModLog.Every("TrollFarmer.Remove", 2d, $"TrollFarmer.Remove: entered (tick {Environment.TickCount})");
        }

        Destroy(this);
    }
}
