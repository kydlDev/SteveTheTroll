// TrollFarmer.Part2.cs - Part 2 of TrollFarmer (split out so the class stays under the size limit)

using System.Globalization;
using System;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>Part 2 of TrollFarmer (split out so the class stays under the size limit).</summary>
internal sealed partial class TrollFarmer
{
    private readonly ApproachMeter _approach = new();
    private readonly FarmFriendDetour _friend = new();
    private readonly SwingLadder _ladder = new();

    private const double SwingLogSeconds = 3.0;
    private const float ReachShare = 0.7f;
    private const float AroundMetres = 0.6f;
    private const float SideStepMetres = 0.3f;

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

        bool onNoWeapon = keep;
        if (RuleLog.Due("TrollFarmer.OnNoWeapon:48", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.OnNoWeapon:48", RuleLog.StatusSeconds,
                $"TrollFarmer.OnNoWeapon: returns {onNoWeapon}");
        }

        return onNoWeapon;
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

        if (RuleLog.Due("TrollFarmer.Work:81", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.Work:81", RuleLog.StatusSeconds, $"TrollFarmer.Work: returns {result}");
        }

        return result;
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
            Movement.MoveTo(dt, _stepTo, SideStepMetres, false);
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

        if (RuleLog.Due("TrollFarmer.WorkOn:124", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.WorkOn:124", RuleLog.StatusSeconds,
                $"TrollFarmer.WorkOn: returns {result} - {how}, {v.D:F1} m");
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
        var view = new WorkView { Point = point, Flat = flat, D = flat.magnitude, Reach = reach };
        if (RuleLog.Due("TrollFarmer.ViewOfTarget:142", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.ViewOfTarget:142", RuleLog.StatusSeconds,
                $"TrollFarmer.ViewOfTarget: returns {view.D:F1} m, reach {view.Reach:F1}");
        }

        return view;
    }

    private void LogApproach(in WorkView v)
    {
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogSeconds;
            ModLog.Verbose("TrollFarmer: " + TrollTaming.Tag(this) + " -> " + Target.name + " (" +
                           FarmTiers.KindOf(Target) + ", " + CurrentItem + ") "
                               + v.D.ToString("F1", CultureInfo.InvariantCulture) + " m, reach " +
                           v.Reach.ToString("F1", CultureInfo.InvariantCulture)
                           + " m, height diff " + (v.Point.y - transform.position.y).ToString("F1",
                               CultureInfo.InvariantCulture) + " m, " + _ladder +
                           ", attacks " + Attacks + ", stuck "
                               + _approach.StuckSeconds.ToString("F1", CultureInfo.InvariantCulture) + " s");
        }

        if (RuleLog.Due("TrollFarmer.LogApproach", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.LogApproach", RuleLog.StatusSeconds,
                $"TrollFarmer.LogApproach: {v.D:F1} m of reach {v.Reach:F1}, next log in {_nextLog - Time.time:F1} s");
        }
    }

    /// Out of reach: TrollRecovery judges the walk, a friend in the way is walked round, else straight on. Returns the
    /// answer of Work (true unless the troll gave up on the source).
    private bool WalkTo(float dt, in WorkView v)
    {
        // D-167 (user spec): stuck detection, rage, detours and the 120 s blacklist per troll + resource are
        // TrollRecovery (replaces the 8 s give-up of D-063)
        long ka;
        long kb;
        RecoveryKeys.KeyOf(Target, out ka, out kb);
        var rec = TrollRecovery.Of(this);
        bool result = true;
        // D-232: a detour around a friend is an intentional sidestep, not 'stuck'
        if (!rec.Tick(dt, v.Point, ka, kb, true, !_friend.Active, Target))
        {
            if (rec.TakeAbandon())
            {
                GiveUp("cannot reach it (" + v.D.ToString("F1", CultureInfo.InvariantCulture)
                    + " m, two complete recovery cycles failed)");
                result = Target == null;
            }
            else
            {
                WalkOrAround(dt, in v);
            }
        }

        if (RuleLog.Due("TrollFarmer.WalkTo:192", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.WalkTo:192", RuleLog.StatusSeconds,
                $"TrollFarmer.WalkTo: returns {result} - {v.D:F1} m");
        }

        return result;
    }

    private void WalkOrAround(float dt, in WorkView v)
    {
        Vector3 around;
        if (_friend.Check(gameObject, v.Point, Target.name, out around))
        {
            Movement.MoveTo(dt, around, AroundMetres, false); // D-151: around it, not into it
        }
        else
        {
            Movement.MoveTo(dt, v.Point, v.Reach * ReachShare, false);
        }

        if (RuleLog.Due("TrollFarmer.WalkOrAround", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.WalkOrAround", RuleLog.StatusSeconds,
                $"TrollFarmer.WalkOrAround: around a friend {_friend.Active}, {v.D:F1} m");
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

        if (RuleLog.Due("TrollFarmer.SwingFrom:244", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.SwingFrom:244", RuleLog.StatusSeconds,
                $"TrollFarmer.SwingFrom: returns {result} - {how}");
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
        if (RuleLog.IsOn() && held)
        {
            // 2026-11-06 (run 144859: a troll stood 2.6 m from a stump for 30 s without one swing and no line said
            // why): every reason that holds the swing back, with its value
            ModLog.Every("TrollFarmer.swingGate." + GetInstanceID(), SwingLogSeconds,
                "TrollFarmer: " + TrollTaming.Tag(this) + " is at " + Target.name + " ("
                    + v.D.ToString("F1", CultureInfo.InvariantCulture) +
                " m, reach " + v.Reach.ToString("F1", CultureInfo.InvariantCulture)
                    + " m) but does not swing: InAttack " + inAttack +
                ", attack gap left " + Mathf.Max(0f, _nextAttack - Time.time).ToString("F2",
                    CultureInfo.InvariantCulture) + " s, looking at it " +
                looking + " (limit " + LookAngle.ToString("F0", CultureInfo.InvariantCulture) + " deg), " + Attacks
                    + " attack(s) so far, " +
                _ladder);
        }

        if (RuleLog.Due("TrollFarmer.SwingHeldBack:271", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.SwingHeldBack:271", RuleLog.StatusSeconds,
                $"TrollFarmer.SwingHeldBack: returns {held} - InAttack {inAttack}");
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

        bool onSwing = Target != null;
        if (RuleLog.Due("TrollFarmer.OnSwing:307", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.OnSwing:307", RuleLog.StatusSeconds, $"TrollFarmer.OnSwing: returns {onSwing}");
        }

        return onSwing;
    }

    private bool OnStepForward()
    {
        _stepUntil = Time.time + StepSeconds;
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " no damage on " + Target.name + " - steps " +
                    StepMetres + " m forward, " + _ladder);
        bool onStepForward = _stepUntil > Time.time;
        if (RuleLog.Due("TrollFarmer.OnStepForward:324", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.OnStepForward:324", RuleLog.StatusSeconds,
                $"TrollFarmer.OnStepForward: returns {onStepForward}");
        }

        return onStepForward;
    }

    private bool OnGiveUpDry()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnGiveUpDry: entered (tick {Environment.TickCount})");
        }

        GiveUp(SwingLadder.Tries + " tries of " + SwingLadder.SwingsPerTry + " swings without damage (height diff " +
               _aimDy.ToString("F1", CultureInfo.InvariantCulture) + " m)");
        bool onGiveUpDry = Target == null;
        if (RuleLog.Due("TrollFarmer.OnGiveUpDry:345", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.OnGiveUpDry:345", RuleLog.StatusSeconds,
                $"TrollFarmer.OnGiveUpDry: returns {onGiveUpDry}");
        }

        return onGiveUpDry;
    }

    private uint Revision()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.Revision: entered (tick {Environment.TickCount})");
        }

        ZNetView v = Target != null ? Target.GetComponent<ZNetView>() : null;
        ZDO z = v != null && v.IsValid() ? v.GetZDO() : null;
        uint revision = z != null ? z.DataRevision : 0u;
        if (RuleLog.Due("TrollFarmer.Revision:366", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.Revision:366", RuleLog.StatusSeconds,
                $"TrollFarmer.Revision: returns {revision}");
        }

        return revision;
    }

    private void ResetTries()
    {
        if (RuleLog.Due("TrollFarmer.ResetTries", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.ResetTries", RuleLog.StatusSeconds,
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
        if (RuleLog.Due("TrollFarmer.IsBad", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.IsBad", RuleLog.StatusSeconds, $"TrollFarmer.IsBad(g={g})");
        }

        bool bad = g != null && (OutOfReach(g) || (_bad.TryGetValue(g, out float until) && Time.time < until));
        if (RuleLog.Due("TrollFarmer.IsBad:416", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.IsBad:416", RuleLog.StatusSeconds, $"TrollFarmer.IsBad: returns {bad}");
        }

        return bad;
    }

    // Across a cliff (D-149), another troll works on it (D-151) or two recovery cycles failed there (D-167: 120 s).
    private bool OutOfReach(GameObject g)
    {
        bool high = !IdleRules.Reachable(g.transform.position.y - transform.position.y);
        bool taken = FarmReservations.HeldByOther(g, Me);
        return RuleLog.Decision("TrollFarmer.OutOfReach",
            high || taken || RecoveryKeys.IsBlacklisted(GetComponent<Character>(), g));
    }

    private void Release()
    {
        if (RuleLog.Due("TrollFarmer.Release", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.Release", RuleLog.StatusSeconds,
                $"TrollFarmer.Release: entered (tick {Environment.TickCount})");
        }

        FarmReservations.Release(Target, Me);
    }

    /// Where the troll aims, how far that is and how far it may be to swing.
    private record struct WorkView
    {
        internal Vector3 Point;
        internal Vector3 Flat;
        internal float D;
        internal float Reach;
    }
}
