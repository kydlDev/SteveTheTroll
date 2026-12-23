// TrollChase.Step.cs - One AI step of the chase (T-220, S3776: Step was one method of cognitive complexity ...

using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

// One AI step of the chase (T-220, S3776: Step was one method of cognitive complexity 87). Step itself stays in
// TrollCounter.cs next to the ridden gate; everything it does after the gate is here, one small method per decision.
internal sealed partial class TrollChase
{
    private const float LowLogSeconds = 2f;
    private const float ApproachShare = 0.8f;
    private const float ArrivedMetres = 0.5f;

    private bool StepNow(Humanoid me, MonsterAI ai, float dt)
    {
        bool drove = false;
        if (IsOver(me))
        {
            EndChase(me);
        }
        else if (_guard && TrollNoHit.InZone(transform.position))
        {
            EndInNoHitZone(me);
        }
        else
        {
            Chase(me, ai, dt);
            drove = true;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.StepNow:58", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.StepNow:58", RuleLog.StatusSeconds,
                $"TrollChase.StepNow: returns {drove} - inputs (ai={ai}, dt={dt})");
        }

        return drove;
    }

    private bool IsOver(Humanoid me)
    {
        bool over = me == null || me.IsDead() || Target == null || Target.IsDead() ||
                    Time.time - _start > ModSettings.CounterChaseSeconds.Value
                    || Vector3.Distance(transform.position, Target.transform.position) > ChaseRange;
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.IsOver:71", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.IsOver:71", RuleLog.StatusSeconds, $"TrollChase.IsOver: returns {over} - swings {Swings}");
        }

        return over;
    }

    private void EndChase(Humanoid me)
    {
        if (me != null)
        {
            ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " done (" +
                        (Target == null || Target.IsDead() ? "enemy dead" : "enemy gone / too long") + ", " +
                        Swings + " swing(s), " + _detours + " detour(s), " + (Time.time - _start).ToString("F1", CultureInfo.InvariantCulture) +
                        " s, last blocker '" + LastBlocker + "')");
            if (_guard)
            {
                TrollCounter.GuardDone(me);
            }
            else
            {
                TrollCounter.Done(me);
            }
        }

        Destroy(this);
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.EndChase", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.EndChase", RuleLog.StatusSeconds,
                $"TrollChase.EndChase: ended after {Swings} swing(s), guard {_guard}");
        }
    }

    // D-176: a troll never swings within NoHitRadius of the bed (TrollNoHit, user: no hit zone 15 m from bed). A guard
    // chase there can only stand next to the creature (guard-mob-kills: 998 refused swings in 30 s), so it ends and the
    // troll keeps the guard target as before; TrollGuard does not start one inside the zone.
    private void EndInNoHitZone(Humanoid me)
    {
        ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " is inside the bed no-hit zone - cannot swing at " +
                    Target.name + ", the guard chase ends (" + Swings + " swing(s))");
        TrollCounter.GuardDone(me);
        Destroy(this);
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.EndInNoHitZone", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.EndInNoHitZone", RuleLog.StatusSeconds, $"TrollChase.EndInNoHitZone: ended after {Swings} swing(s)");
        }
    }

    private void Chase(Humanoid me, MonsterAI ai, float dt)
    {
        if (TrollSkyAttack.Drive(me, ai, dt, Target))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollChase.Chase:sky", RuleLog.StatusSeconds,
                    $"TrollChase.Chase: returns - flying target {Target} (stone / club swing up)");
            }

            return;
        }

        Vector3 point = Target.transform.position;
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        float reach = TrollRage.ReachTo(me, Target);
        JudgeSwing(me);
        var view = new ChaseView(point, flat, reach, ChaseRules.ApproachDistance(reach, _drySwings));
        EndDetourIfDue(me, in view);
        bool pushing = _pushUntil > 0f && PushStep(me);
        if (!pushing)
        {
            Pursue(me, ai, dt, in view);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.Chase", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.Chase", RuleLog.StatusSeconds,
                $"TrollChase.Chase: pushing {pushing}, {view.Flat.magnitude:F1} m away, approach {view.Approach:F1}");
        }
    }

    private void EndDetourIfDue(Humanoid me, in ChaseView view)
    {
        if (_detourOpen && Time.time >= _detourUntil)
        {
            _detourOpen = false;
            _lastDetourFailed = !(view.Flat.magnitude < _detourFromDistance - ArrivedMetres);
            ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " detour " + _detours + " over - " + Target.name +
                        " was " + _detourFromDistance.ToString("F1", CultureInfo.InvariantCulture) + " m away, is " +
                        view.Flat.magnitude.ToString("F1", CultureInfo.InvariantCulture) + " m now (" +
                        (_lastDetourFailed ? "NOT closer - the other side is preferred next" : "closer") + ")");
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.EndDetourIfDue", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.EndDetourIfDue", RuleLog.StatusSeconds,
                $"TrollChase.EndDetourIfDue: detour open {_detourOpen}, failed {_lastDetourFailed}");
        }
    }

    /// Walk (or detour), face the creature, then swing - or say why not.
    private void Pursue(Humanoid me, MonsterAI ai, float dt, in ChaseView view)
    {
        bool detouring = Move(me, ai, dt, in view);
        if (!detouring)
        {
            Mv().LookAt(view.Point);
        }

        string why = WhyNot(me, ai, in view);
        if (why != null)
        {
            Note(me, why, view.Flat.magnitude, view.Reach);
        }
        else
        {
            SwingAtTarget(me, in view);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.Pursue", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.Pursue", RuleLog.StatusSeconds,
                $"TrollChase.Pursue: detouring {detouring}, why not '{why ?? "swing"}'");
        }
    }

    private bool Move(Humanoid me, MonsterAI ai, float dt, in ChaseView view)
    {
        bool detouring = Time.time < _detourUntil;
        if (view.Flat.magnitude > view.Approach)
        {
            detouring = Walk(me, dt, in view, detouring);
        }
        else
        {
            Settle(ai);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.Move:195", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.Move:195", RuleLog.StatusSeconds,
                $"TrollChase.Move: returns {detouring} - inputs (dt={dt})");
        }

        return detouring;
    }

    /// In reach: the stall timers restart and the troll stops walking.
    private void Settle(MonsterAI ai)
    {
        _stuckFor = 0f;
        _winStart = Time.time;
        _winPos = transform.position;
        ai.StopMoving();
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.Settle", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.Settle", RuleLog.StatusSeconds, $"TrollChase.Settle: window restarted at {_winPos}");
        }
    }

    /// Out of reach: judges the stall, starts a detour when stuck and walks. Returns whether the troll detours now.
    private bool Walk(Humanoid me, float dt, in ChaseView view, bool detouring)
    {
        _stuckFor = me.GetVelocity().magnitude < StuckSpeed ? _stuckFor + dt : 0f;
        bool windowStuck = JudgeWindow(me, detouring);
        bool now = detouring;
        if (!detouring && (_stuckFor >= StuckSeconds || windowStuck))
        {
            StartDetour(me, view.Flat, view.Point, StuckReason(windowStuck));
            now = true;
        }

        // D-176: the answer of the game's MoveTo is kept (it is false when it did not move the troll) and shows in the
        // stall log
        _lastMoveOk = now
            ? Mv().MoveTo(dt, _detourTo, ArrivedMetres, true)
            : Mv().MoveTo(dt, view.Point, view.Approach * ApproachShare, true);
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.Walk:233", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.Walk:233", RuleLog.StatusSeconds,
                $"TrollChase.Walk: returns {now} - moved {_lastMoveOk}, stuck {_stuckFor:F1} s");
        }

        return now;
    }

    // D-176 (fix10, guard-mob-kills: the window called a troll stalled 5.3 m from the creature while it was
    // swinging - "in attack True" - and started a detour mid-swing): a troll in an attack is not stalled;
    // neither timer runs while it swings
    private bool JudgeWindow(Humanoid me, bool detouring)
    {
        bool windowStuck = false;
        bool inAttack = me.InAttack();
        if (inAttack)
        {
            _stuckFor = 0f;
        }

        if (detouring || inAttack)
        {
            _winStart = Time.time;
            _winPos = transform.position;
        }
        else if (Time.time - _winStart >= WindowSeconds)
        {
            Vector3 moved = transform.position - _winPos;
            moved.y = 0f;
            _windowMoved = moved.magnitude;
            windowStuck = _windowMoved < WindowMetres;
            _winStart = Time.time;
            _winPos = transform.position;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.JudgeWindow:268", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.JudgeWindow:268", RuleLog.StatusSeconds,
                $"TrollChase.JudgeWindow: returns {windowStuck} - moved {_windowMoved:F1} m");
        }

        return windowStuck;
    }

    private string StuckReason(bool windowStuck)
    {
        string reason = windowStuck
            ? "moved only " + _windowMoved.ToString("F1", CultureInfo.InvariantCulture) + " m in " + WindowSeconds.ToString("F0", CultureInfo.InvariantCulture) + " s"
            : "speed under " + StuckSpeed.ToString("F1", CultureInfo.InvariantCulture) + " m/s for " + StuckSeconds.ToString("F1", CultureInfo.InvariantCulture) + " s";
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.StuckReason:281", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.StuckReason:281", RuleLog.StatusSeconds, $"TrollChase.StuckReason: returns {reason}");
        }

        return reason;
    }

    // D-176 (guard-mob-kills: the chase ran 60 s next to the mob with 0 swings): every reason the troll does not swing
    // is named, once every 2 s. Returns null when it may swing.
    private string WhyNot(Humanoid me, MonsterAI ai, in ChaseView view)
    {
        string why = null;
        if (me.InAttack())
        {
            why = "already in an attack";
        }
        else if (TrollNoHit.InZone(transform.position))
        {
            why = "inside the bed no-hit zone";
        }
        else if (Time.time < _next)
        {
            why = "swing gap";
        }
        else if (view.Flat.magnitude > view.Approach + SwingSlack)
        {
            why = _drySwings >= ChaseRules.DrySwingsBeforeClosing
                ? "closing in after swings that did not hurt it"
                : "out of reach";
        }
        else if (!ai.IsLookingAt(view.Point, LookAngle))
        {
            why = "not facing it";
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.WhyNot:317", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.WhyNot:317", RuleLog.StatusSeconds, $"TrollChase.WhyNot: returns {why ?? "may swing"}");
        }

        return why;
    }

    private void SwingAtTarget(Humanoid me, in ChaseView view)
    {
        // D-180 (fix12 attack-key-farming-creature: after a detour the troll stood 4 m ABOVE the frozen creature, 4.0 m
        // away, and its horizontal swings passed over it - 7 swings, no damage): a creature well below the troll gets
        // the downward swing first, as the farmer does for a low target
        float dy = view.Point.y - transform.position.y;
        // D-201 (g16b-2 guard-mob-kills-open: 1.2 - 1.5 m below, 5 horizontal swings, no hit): a slightly lower target
        // that a swing missed gets the other swing type (ChaseRules.UseDownwardSwing)
        bool low = ChaseRules.UseDownwardSwing(dy, _drySwings);
        ItemDrop.ItemData weapon =
            TrollWeapons.Pick(me, low ? Attack.AttackType.Vertical : Attack.AttackType.Horizontal, false) ??
            TrollWeapons.Pick(me, low ? Attack.AttackType.Horizontal : Attack.AttackType.Vertical, false);
        NoteSwing(me, weapon, low, dy);
        string refused = weapon == null ? "no melee item" : Equip(me, weapon);
        if (refused != null)
        {
            Note(me, refused, view.Flat.magnitude, view.Reach);
        }
        else
        {
            StartSwing(me, weapon, in view);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.SwingAtTarget", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.SwingAtTarget", RuleLog.StatusSeconds,
                $"TrollChase.SwingAtTarget: {LastSwing}, refused '{refused ?? "none"}'");
        }
    }

    // every swing says which type it is and why (the g16b-2 log did not show the swing type of a level swing, so a
    // "swings that do not hurt" case could not be told from a wrong type)
    private void NoteSwing(Humanoid me, ItemDrop.ItemData weapon, bool low, float dy)
    {
        LastSwing = (low ? "downward" : "level") + " swing, target " + (-dy).ToString("F1", CultureInfo.InvariantCulture) + " m below, " +
                    _drySwings + " dry swing(s) before";
        if ((low || _drySwings > 0) && Time.time >= _nextLowLog)
        {
            _nextLowLog = Time.time + LowLogSeconds;
            ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " - " + Target.name + " is " + (-dy).ToString("F1", CultureInfo.InvariantCulture) +
                        " m below, " + _drySwings + " dry swing(s): " + (low ? "downward" : "level") +
                        " swing (" + (weapon != null ? weapon.m_shared.m_name : "no weapon") + ")");
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.NoteSwing", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.NoteSwing", RuleLog.StatusSeconds, $"TrollChase.NoteSwing: {LastSwing}");
        }
    }

    /// Puts the weapon in the hand. Returns the reason it could not (null = equipped).
    private string Equip(Humanoid me, ItemDrop.ItemData weapon)
    {
        string failed = null;
        if (!me.IsItemEquiped(weapon) && !me.EquipItem(weapon, false) && !me.IsItemEquiped(weapon))
        {
            _next = Time.time + RetryGap;
            failed = "could not equip " + weapon.m_shared.m_name;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.Equip:384", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.Equip:384", RuleLog.StatusSeconds, $"TrollChase.Equip: returns {failed ?? "equipped"}");
        }

        return failed;
    }

    private void StartSwing(Humanoid me, ItemDrop.ItemData weapon, in ChaseView view)
    {
        bool started = me.StartAttack(Target, false);
        if (started)
        {
            Swings++;
            _healthAtSwing = Target.GetHealth();
            _next = Time.time + Gap;
        }
        else
        {
            _next = Time.time +
                    RetryGap; // D-176: a refused attack is tried again in a quarter of a second, not at every AI step
            Note(me, "StartAttack refused with " + weapon.m_shared.m_name, view.Flat.magnitude, view.Reach);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.StartSwing", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.StartSwing", RuleLog.StatusSeconds, $"TrollChase.StartSwing: started {started}, {Swings} swing(s)");
        }
    }

    /// What one step looks at: where the creature is, the flat vector to it, the troll's reach and the distance the
    /// chase walks up to.
    private readonly record struct ChaseView
    {
        internal readonly Vector3 Point;
        internal readonly Vector3 Flat;
        internal readonly float Reach;
        internal readonly float Approach;

        internal ChaseView(Vector3 point, Vector3 flat, float reach, float approach)
        {
            if (RuleLog.IsOn() && RuleLog.Due("ChaseView.ChaseView", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ChaseView.ChaseView", RuleLog.StatusSeconds,
                    $"ChaseView.ChaseView(point={point}, reach={reach}, approach={approach})");
            }

            Point = point;
            Flat = flat;
            Reach = reach;
            Approach = approach;
        }
    }
}
