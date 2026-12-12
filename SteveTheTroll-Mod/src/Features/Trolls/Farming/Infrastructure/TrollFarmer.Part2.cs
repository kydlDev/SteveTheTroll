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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnNoWeapon:48", 2d))
            {
                ModLog.Every("TrollFarmer.OnNoWeapon:38", 2d,
                    $"TrollFarmer.OnNoWeapon: returns {onNoWeapon} (line 48)");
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

        bool result;
        if (GoingHome)
        {
            result = GoingHome;
        }
        else if (Target == null || _hit == null)
        {
            result = Target != null || (Travelling && Travel(dt));
        }
        else
        {
            result = WorkOn(dt);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:81", 2d))
        {
            ModLog.Every("TrollFarmer.Work:81", 2d, $"TrollFarmer.Work: returns {result} (line 81)");
        }

        return result;
    }

    /// Where the troll aims, how far that is and how far it may be to swing.
    private struct WorkView
    {
        internal Vector3 Point, Flat;
        internal float D, Reach;
    }

    /// A source with a hit point is picked: approach it (step / walk) or swing at it. Same answer as Work.
    private bool WorkOn(float dt)
    {
        FarmReservations.Hold(Target, Me);
        WorkView v = ViewOfTarget();
        LogApproach(in v);
        if (v.D > v.Reach && Time.time >= _stepUntil)
        {
            _approach.Update(v.D, dt);
        }

        ApproachAction how = ApproachRules.Decide(Time.time < _stepUntil, v.D, v.Reach, _approach.StuckSeconds);
        bool result;
        if (how == ApproachAction.Stepping)
        {
            // a step forward after a dry try (D-051)
            Movement.MoveTo(dt, _stepTo, 0.3f, false);
            result = how == ApproachAction.Stepping;
        }
        else if (how == ApproachAction.Walk)
        {
            result = WalkTo(dt, in v);
        }
        else
        {
            result = SwingFrom(in v, how);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.WorkOn:124", 2d))
        {
            ModLog.Every("TrollFarmer.WorkOn:124", 2d, $"TrollFarmer.WorkOn: returns {result} (line 124) - {how}, {v.D:F1} m");
        }

        return result;
    }

    private WorkView ViewOfTarget()
    {
        Vector3 point = FarmAim.Point(Target, ref _hit, transform.position);
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        bool tree = Target.GetComponent<TreeBase>() != null;
        float reach = tree
            ? ModSettings.FarmReach.Value
            : Mathf.Min(Mathf.Max(1.5f, _weapon.m_shared.m_aiAttackRange), ModSettings.FarmReach.Value + 1f);
        WorkView view = new WorkView { Point = point, Flat = flat, D = flat.magnitude, Reach = reach };
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ViewOfTarget:142", 2d))
        {
            ModLog.Every("TrollFarmer.ViewOfTarget:142", 2d, $"TrollFarmer.ViewOfTarget: returns {view.D:F1} m, reach {view.Reach:F1} (line 142)");
        }

        return view;
    }

    private void LogApproach(in WorkView v)
    {
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogSeconds;
            ModLog.Verbose("TrollFarmer: " + TrollTaming.Tag(this) + " -> " + Target.name + " (" +
                           TrollFarming.KindOf(Target) + ", " + CurrentItem + ") " + v.D.ToString("F1") + " m, reach " +
                           v.Reach.ToString("F1")
                           + " m, height diff " + (v.Point.y - transform.position.y).ToString("F1") + " m, " + _ladder +
                           ", attacks " + Attacks + ", stuck " + _approach.StuckSeconds.ToString("F1") + " s");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.LogApproach", 2d))
        {
            ModLog.Every("TrollFarmer.LogApproach", 2d, $"TrollFarmer.LogApproach: {v.D:F1} m of reach {v.Reach:F1}, next log in {_nextLog - Time.time:F1} s");
        }
    }

    /// Out of reach: TrollRecovery judges the walk, a friend in the way is walked round, else straight on. Returns the
    /// answer of Work (true unless the troll gave up on the source).
    private bool WalkTo(float dt, in WorkView v)
    {
        // D-167 (user spec): stuck detection, rage, detours and the 120 s blacklist per troll + resource are
        // TrollRecovery (replaces the 8 s give-up of D-063)
        long ka, kb;
        RecoveryKeys.KeyOf(Target, out ka, out kb);
        TrollRecovery rec = TrollRecovery.Of(this);
        bool result = true;
        // D-232: a detour around a friend is an intentional sidestep, not 'stuck'
        if (!rec.Tick(dt, v.Point, ka, kb, true, !_friend.Active, Target))
        {
            if (rec.TakeAbandon())
            {
                GiveUp("cannot reach it (" + v.D.ToString("F1") + " m, two complete recovery cycles failed)");
                result = Target == null;
            }
            else
            {
                WalkOrAround(dt, in v);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.WalkTo:192", 2d))
        {
            ModLog.Every("TrollFarmer.WalkTo:192", 2d, $"TrollFarmer.WalkTo: returns {result} (line 192) - {v.D:F1} m");
        }

        return result;
    }

    private void WalkOrAround(float dt, in WorkView v)
    {
        Vector3 around;
        if (_friend.Check(gameObject, v.Point, Target.name, out around))
        {
            Movement.MoveTo(dt, around, 0.6f, false); // D-151: around it, not into it
        }
        else
        {
            Movement.MoveTo(dt, v.Point, v.Reach * 0.7f, false);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.WalkOrAround", 2d))
        {
            ModLog.Every("TrollFarmer.WalkOrAround", 2d, $"TrollFarmer.WalkOrAround: around a friend {_friend.Active}, {v.D:F1} m");
        }
    }

    /// In reach: face it and swing - or name what holds the swing back. Same answer as Work.
    private bool SwingFrom(in WorkView v, ApproachAction how)
    {
        // D-062 (TEST-026): right at it and not getting closer for 0.5 s -> swings from here
        _approach.Reset();
        TrollRecovery rec = GetComponent<TrollRecovery>();
        if (rec != null)
        {
            rec.Reached(); // D-167: at the resource: its failure counter starts again
        }

        Movement.Stop();
        Movement.LookAt(v.Point);
        bool result;
        if (SwingHeldBack(in v))
        {
            result = how == ApproachAction.AtTarget;
        }
        else
        {
            _stepTo = transform.position + v.Flat.normalized * StepMetres;
            _aimDy = v.Point.y - transform.position.y;
            OperationResponse<bool> swing = _executor.Execute(_ladder.Next(Revision()));
            result = swing.IsSuccess ? swing.Value : swing.IsSuccess;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SwingFrom:244", 2d))
        {
            ModLog.Every("TrollFarmer.SwingFrom:244", 2d, $"TrollFarmer.SwingFrom: returns {result} (line 244) - {how}");
        }

        return result;
    }

    /// Something holds the swing back (in an attack, the gap, not facing it); says which, with its value.
    private bool SwingHeldBack(in WorkView v)
    {
        bool inAttack = _ctx.Capabilities.Combat.InAttack,
            waiting = Time.time < _nextAttack,
            looking = Movement.IsLookingAt(v.Point, LookAngle);
        bool held = inAttack || waiting || !looking;
        if (held)
        {
            // 2026-11-06 (run 144859: a troll stood 2.6 m from a stump for 30 s without one swing and no line said
            // why): every reason that holds the swing back, with its value
            ModLog.Every("TrollFarmer.swingGate." + GetInstanceID(), 3.0,
                "TrollFarmer: " + TrollTaming.Tag(this) + " is at " + Target.name + " (" + v.D.ToString("F1") +
                " m, reach " + v.Reach.ToString("F1") + " m) but does not swing: InAttack " + inAttack +
                ", attack gap left " + Mathf.Max(0f, _nextAttack - Time.time).ToString("F2") + " s, looking at it " +
                looking + " (limit " + LookAngle.ToString("F0") + " deg), " + Attacks + " attack(s) so far, " +
                _ladder);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SwingHeldBack:271", 2d))
        {
            ModLog.Every("TrollFarmer.SwingHeldBack:271", 2d, $"TrollFarmer.SwingHeldBack: returns {held} (line 271) - InAttack {inAttack}");
        }

        return held;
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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnSwing:307", 2d))
            {
                ModLog.Every("TrollFarmer.OnSwing:307", 2d, $"TrollFarmer.OnSwing: returns {onSwing} (line 307)");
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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnStepForward:324", 2d))
            {
                ModLog.Every("TrollFarmer.OnStepForward:182", 2d,
                    $"TrollFarmer.OnStepForward: returns {onStepForward} (line 324)");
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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnGiveUpDry:345", 2d))
            {
                ModLog.Every("TrollFarmer.OnGiveUpDry:190", 2d,
                    $"TrollFarmer.OnGiveUpDry: returns {onGiveUpDry} (line 345)");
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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Revision:366", 2d))
            {
                ModLog.Every("TrollFarmer.Revision:198", 2d,
                    $"TrollFarmer.Revision: returns {revision} (line 366)");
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
        bool bad = g != null &&
                   (!IdleRules.Reachable(g.transform.position.y - transform.position.y) // D-149: not across cliffs
                    || FarmReservations.HeldByOther(g, Me) // D-151: another troll already works on it
                    || RecoveryKeys.IsBlacklisted(GetComponent<Character>(), g) // D-167: two failed recovery cycles: 120 s
                    || (_bad.TryGetValue(g, out until) && Time.time < until));
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsBad:416", 2d))
        {
            ModLog.Every("TrollFarmer.IsBad:416", 2d, $"TrollFarmer.IsBad: returns {bad} (line 416)");
        }

        return bad;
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
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Full:444", 2d))
                {
                    ModLog.Every("TrollFarmer.Full:444", 2d, $"TrollFarmer.Full: returns {isFull} (line 444)");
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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Full:481", 2d))
            {
                ModLog.Every("TrollFarmer.Full:481", 2d, $"TrollFarmer.Full: returns {fullResult} (line 481)");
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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Shown:510", 2d))
            {
                ModLog.Every("TrollFarmer.Shown:510", 2d, $"TrollFarmer.Shown: returns {shownName} (line 510)");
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
