using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     D-084 (user: "When trolls are getting attacked, they should do 3 hits overhead into the ground and then go back
///     to farming (no retreat, just walk forward towards 1st tree/vein they find and farm there) and ignore any hits on
///     themselves for next 15 seconds, just farm. If after those 15 seconds they are hit again, then they should go to
///     the enemy, do 3 hits (or until enemy is dead, if enemy is strong) and then go back to farming (and restart the
///     15 sec ignore timer)"). On the client that owns the troll:
///     - first hit after a calm spell: CounterSlams overhead slams towards the attacker (TrollSlam), then back to work;
///     - hits within CounterIgnoreSeconds after a response: ignored - the troll keeps farming (its game-AI target is
///     cleared every step);
///     - a hit after that window: TrollChase - to the attacker, swinging until it is dead (or gone / too far /
///     CounterChaseSeconds), then back. After every response the ignore window starts again. CalmSeconds without hits
///     -> the next response is the slams again. "Back to work": a farming troll searches again from where it stands
///     (the nearest tree / vein), a following / staying troll goes on. Player defence (TrollRage within 15 m,
///     TrollDefend within 50 m) is separate and wins over this.
/// </summary>
internal static class TrollCounter
{
    private const int CounterSlams = 3;
    private const float CalmSeconds = 60f;

    private static readonly Dictionary<int, State> States = new();

    private static State Of(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.Of", 2d))
        {
            ModLog.Every("TrollCounter.Of", 2d, $"TrollCounter.Of(troll={troll})");
        }

        State s;
        int id = troll.GetInstanceID();
        if (!States.TryGetValue(id, out s))
        {
            s = new State();
            States[id] = s;
            if (States.Count > 200)
            {
                States.Clear();
            }
        }

        {
            State ofResult = s;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.Of:66", 2d))
            {
                ModLog.Every("TrollCounter.Of:66", 2d, $"TrollCounter.Of: returns {ofResult} (line 66)");
            }

            return ofResult;
        }
    }

    /// The troll ignores hits now (keeps farming). Expected outcome: true inside the ignore window.
    internal static bool Ignoring(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.Ignoring", 2d))
        {
            ModLog.Every("TrollCounter.Ignoring", 2d, $"TrollCounter.Ignoring(troll={troll})");
        }

        State s;
        {
            bool ignoring = troll != null && States.TryGetValue(troll.GetInstanceID(), out s) &&
                            Time.time < s.IgnoreUntil;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.Ignoring:88", 2d))
            {
                ModLog.Every("TrollCounter.Ignoring:66", 2d,
                    $"TrollCounter.Ignoring: returns {ignoring} (line 88)");
            }

            return ignoring;
        }
    }

    /// A creature hit the troll (TamedTrollStats.HitLog, owner client). Expected outcome: what the troll does
    /// ("ignore", "slam", "chase", "busy").
    internal static string OnHit(Character troll, Character attacker)
    {
        if (troll == null || attacker == null || troll.IsDead())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.OnHit:106", 2d))
                {
                    ModLog.Every("TrollCounter.OnHit:74", 2d,
                        $"TrollCounter.OnHit: returns \"none\" (line 106) - inputs (troll={troll}, " +
                        $"attacker={attacker})");
                }

                return "none";
            }
        }

        ZNetView view = troll.GetComponent<ZNetView>();
        if (view == null || !view.IsValid() || !view.IsOwner())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.OnHit:121", 2d))
                {
                    ModLog.Every("TrollCounter.OnHit:80", 2d,
                        $"TrollCounter.OnHit: returns \"not owner\" (line 121) - inputs (troll={troll}, " +
                        $"attacker={attacker})");
                }

                return "not owner";
            }
        }

        bool busy = troll.GetComponent<TrollRage>() != null || troll.GetComponent<TrollSlam>() != null ||
                    troll.GetComponent<TrollChase>() != null;
        State s = Of(troll);
        float now = Time.time;
        CounterResponse
            answer = CounterRules.Respond(busy, now, s.IgnoreUntil, s.LastResponse, s.Slammed,
                CalmSeconds); // D-171: the decision is game-free
        if (answer == CounterResponse.Busy)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.OnHit:142", 2d))
                {
                    ModLog.Every("TrollCounter.OnHit:92", 2d,
                        $"TrollCounter.OnHit: returns \"busy\" (line 142) - inputs (troll={troll}, " +
                        $"attacker={attacker})");
                }

                return "busy";
            }
        }

        if (answer == CounterResponse.Ignore)
        {
            if (now - s.LastIgnoredLog > 5f)
            {
                s.LastIgnoredLog = now;
                ModLog.Verbose("TrollCounter: " + TrollOrders.Shown(troll) + " ignores the hit of " + attacker.name +
                               " - keeps working (" + (s.IgnoreUntil - now).ToString("F0") + " s left)");
            }

            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.OnHit:163", 2d))
                {
                    ModLog.Every("TrollCounter.OnHit:104", 2d,
                        $"TrollCounter.OnHit: returns \"ignore\" (line 163) - inputs (troll={troll}, " +
                        $"attacker={attacker})");
                }

                return "ignore";
            }
        }

        s.LastResponse = now;
        s.IgnoreUntil = float.MaxValue; // until the response is done (Done starts the window)
        if (answer == CounterResponse.Slam)
        {
            s.Slammed = true;
            if (TrollSlam.Begin(troll, null, attacker.transform.position, 1, CounterSlams, true) != null)
            {
                ModLog.Info("TrollCounter: " + TrollOrders.Shown(troll) + " hit by " + attacker.name + " - " +
                            CounterSlams + " ground slams, then back to work");
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.OnHit:184", 2d))
                    {
                        ModLog.Every("TrollCounter.OnHit:116", 2d,
                            $"TrollCounter.OnHit: returns \"slam\" (line 184) - inputs (troll={troll}, " +
                            $"attacker={attacker})");
                    }

                    return "slam";
                }
            }
        }

        TrollChase.Begin(troll, attacker);
        ModLog.Info("TrollCounter: " + TrollOrders.Shown(troll) + " hit again by " + attacker.name +
                    " after the quiet time - goes for it");
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.OnHit:199", 2d))
            {
                ModLog.Every("TrollCounter.OnHit:123", 2d,
                    $"TrollCounter.OnHit: returns \"chase\" (line 199) - inputs (troll={troll}, attacker={attacker})");
            }

            return "chase";
        }
    }

    /// A response (slams / chase) is over: the ignore window starts and the troll goes back to work. Expected outcome:
    /// the window end time.
    internal static float Done(Character troll)
    {
        if (troll == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.Done:216", 2d))
                {
                    ModLog.Every("TrollCounter.Done:131", 2d,
                        $"TrollCounter.Done: returns 0f (line 216) - inputs (troll={troll})");
                }

                return 0f;
            }
        }

        State s = Of(troll);
        s.IgnoreUntil = Time.time + ModSettings.CounterIgnoreSeconds.Value;
        TrollGuard.Forget(troll);
        MonsterAI ai = troll.GetComponent<MonsterAI>();
        if (ai != null)
        {
            TrollGuard.ClearTarget(ai);
        }

        TrollFarmer f = troll.GetComponent<TrollFarmer>();
        bool ordered = f != null && f.Retarget();

        string backTo = ordered ? "its ordered source" : "farming (nearest source from here)";
        if (f == null)
        {
            backTo = "what it did";
        }

        ModLog.Info("TrollCounter: " + TrollOrders.Shown(troll) + " back to " + backTo + ", ignores hits for " +
                    ModSettings.CounterIgnoreSeconds.Value.ToString("0") + " s");
        {
            float ignoreUntil = s.IgnoreUntil;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.Done:247", 2d))
            {
                ModLog.Every("TrollCounter.Done:247", 2d, $"TrollCounter.Done: returns {ignoreUntil} (line 247)");
            }

            return ignoreUntil;
        }
    }

    /// A guard chase (TrollGuard) is over: the forced target goes and the farmer looks for its nearest source again; no
    /// ignore window (a creature that still goes for the player is taken on again by the next guard scan). Expected
    /// outcome: true when the troll had a farmer to hand back to.
    internal static bool GuardDone(Character troll)
    {
        if (troll == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.GuardDone:265", 2d))
                {
                    ModLog.Every("TrollCounter.GuardDone:158", 2d,
                        $"TrollCounter.GuardDone: returns false (line 265) - inputs (troll={troll})");
                }

                return false;
            }
        }

        TrollGuard.Forget(troll);
        MonsterAI ai = troll.GetComponent<MonsterAI>();
        if (ai != null)
        {
            TrollGuard.ClearTarget(ai);
        }

        TrollFarmer f = troll.GetComponent<TrollFarmer>();
        bool ordered = f != null && f.Retarget();

        string backAfter = ordered ? "its ordered source" : "farming (nearest source from here)";
        if (f == null)
        {
            backAfter = "what it did";
        }

        ModLog.Info("TrollCounter: " + TrollOrders.Shown(troll) + " guard chase over - back to " + backAfter);
        {
            bool guardDone = f != null;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCounter.GuardDone:294", 2d))
            {
                ModLog.Every("TrollCounter.GuardDone:173", 2d,
                    $"TrollCounter.GuardDone: returns {guardDone} (line 294)");
            }

            return guardDone;
        }
    }

    private sealed class State
    {
        internal float IgnoreUntil, LastResponse = -999f, LastIgnoredLog = -999f;
        internal bool Slammed;
    }
}

/// <summary>
///     D-084: go to the creature and swing until it is dead (or gone, out of ChaseRange, or CounterChaseSeconds), then
///     TrollCounter.Done.
/// </summary>
internal sealed class TrollChase : MonoBehaviour
{
    private const float ChaseRange = 40f, Gap = 0.05f, LookAngle = 40f, RetryGap = 0.25f;

    // D-176 (guard-mob-kills in a forest, run 220216: the chase stood 12 - 15 m from the creature at 0.0 m/s for 14 s -
    // something solid in the straight line, and the chase only walks straight): no progress for StuckSeconds while out
    // of reach -> a sidestep to alternating sides for DetourSeconds, then straight again.
    private const float StuckSpeed = 0.4f, StuckSeconds = 0.8f, DetourSeconds = 1.5f, DetourSide = 6f;

    // D-176 (fix9, guard-mob-kills in a forest: real speed read 0.5 - 0.9 m/s between 0.0 samples, so the speed timer
    // never reached 0.8 s and the stall was noticed 7 - 11 s late): the stall is ALSO judged by position - less than
    // WindowMetres of net movement in WindowSeconds while out of reach is a stall, however the instantaneous speed
    // looks. The detour side is chosen by what is free (a body-wide cast to both candidate points) and a side whose
    // detour did not bring the troll closer is avoided next time (fix9: detour 1 to the right got closer, detour 2 to
    // the left ran into Rock_4 1.1 m away and did not).
    private const float WindowSeconds = 2f, WindowMetres = 1f, CastRadius = 0.8f, FailedSidePenalty = 4f;

    // D-179 (user "do 1-2 and 4 now"): 1 a small natural blocker (log, stump, bush, small tree) is broken with swings
    // instead of walked round; 2 the detour point comes from 9 feelers (TrollPath.Feelers) instead of a fixed 6 m
    // side-step - the two-side cast below stays as the fallback; 4 every stall is a bad spot (TrollPath). D-181 (fix13
    // attack-key-farming-creature: swings were allowed up to reach + 1 m; the troll stopped 5.6 m from a frozen
    // creature with a 4.9 m reach, swung every 0.05 s, was always in an attack, so it never stepped closer - 20 s of
    // missed swings): a swing only within reach + SwingSlack; beyond that it walks on (MoveTo arrives at 0.8 x reach)
    private const float PushSeconds = 4f, PushSwingGap = 0.6f, SwingSlack = 0.3f;

    /// One AI step. Expected outcome: true = the chase drove the troll (the game's AI is skipped).
    // D-175 (Architecture V2): the chase goes through the troll's movement capability (TrollContext), built once
    private TrollContext _ctx;

    private float _detourFromDistance;
    private Vector3 _detourTo;
    private int _detours;
    private int _drySwings; // swings in a row that did not hurt the target (ChaseRules)
    private bool _guard;
    private float _healthAtSwing = -1f; // the target's health when the current swing started (-1 = no swing to judge)
    private bool _lastMoveOk, _detourOpen;
    private bool _lastSideRight = true, _lastDetourFailed;
    private float _nextLowLog;

    private float _nextNote;
    private GameObject _push;
    private int _pushSwings;
    private float _pushUntil, _nextPushSwing;

    private float _start, _next;
    private float _stuckFor, _detourUntil;
    private bool _wasInAttack;
    private Vector3 _winPos;
    private float _winStart, _windowMoved;

    /// Swings the game accepted in this chase (diagnostics: stt.guardKill logs it).
    internal int Swings { get; private set; }

    /// The creature this chase goes for.
    internal Character Target { get; private set; }

    /// The last reason the troll did not swing ("" = none yet).
    internal string LastBlocker { get; private set; } = "";

    /// The swing the chase chose last and why ("" = none yet): type, how far below the target is, dry swings before it
    /// (D-201, shown in the combat snapshot).
    internal string LastSwing { get; private set; } = "";

    /// `guard` = started by TrollGuard (a creature that goes for the player), not by a hit on the troll: the end does
    /// not start TrollCounter's ignore window.
    internal static TrollChase Begin(Character troll, Character target, bool guard = false)
    {
        TrollChase c = troll.GetComponent<TrollChase>() ?? troll.gameObject.AddComponent<TrollChase>();
        if (c.Target != null && c.Target != target)
        {
            ModLog.Verbose("TrollChase: " + TrollOrders.Shown(troll) + " chase of " + c.Target.name + " (" +
                           (c.Target.IsDead() ? "dead" : "alive") + ", " + c.Swings + " swing(s), " +
                           (Time.time - c._start).ToString("F1") + " s) is replaced by a new one at " +
                           (target != null ? target.name : "?") + " before it logged its end");
        }

        c.Target = target;
        c._start = Time.time;
        c.Swings = 0;
        c._drySwings = 0;
        c._healthAtSwing = -1f;
        c._wasInAttack = false;
        c._guard = guard;
        c._detours = 0;
        c._stuckFor = 0f;
        c._detourUntil = 0f;
        c._winStart = Time.time;
        c._winPos = troll.transform.position;
        c._lastDetourFailed = false;
        c._detourOpen = false;
        ModLog.Info("TrollChase: " + TrollOrders.Shown(troll) + " starts (" +
                    (guard ? "guard / order" : "answers a hit") + ") at " + (target != null ? target.name : "?") +
                    ", " +
                    (target != null
                        ? Vector3.Distance(troll.transform.position, target.transform.position).ToString("F1")
                        : "?") + " m away, speed " + troll.GetVelocity().magnitude.ToString("F1") +
                    " m/s, in no-hit zone " +
                    TrollNoHit.InZone(troll.transform.position));
        {
            TrollChase begin = c;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Begin:414", 2d))
            {
                ModLog.Every("TrollChase.Begin:414", 2d, $"TrollChase.Begin: returns {begin} (line 414)");
            }

            return begin;
        }
    }

    private ITrollMovement Mv()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Mv", 2d))
        {
            ModLog.Every("TrollChase.Mv", 2d, $"TrollChase.Mv: entered (tick {Environment.TickCount})");
        }

        if (_ctx == null)
        {
            _ctx = new TrollContext(GetComponent<Character>());
        }

        {
            ITrollMovement mvResult = _ctx.Capabilities.Movement;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Mv:437", 2d))
            {
                ModLog.Every("TrollChase.Mv:437", 2d, $"TrollChase.Mv: returns {mvResult} (line 437)");
            }

            return mvResult;
        }
    }

    internal bool Step(MonsterAI ai, float dt)
    {
        Humanoid me = GetComponent<Humanoid>();
        // T-217 R1: no autonomous step under a rider (false = this step did not drive the troll)
        if (RiddenGate.Refuses(me, "TrollChase.Step"))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Step:454", 2d))
                {
                    ModLog.Every("TrollChase.Step:289", 2d,
                        $"TrollChase.Step: returns false (line 454) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            }
        }

        bool over = me == null || me.IsDead() || Target == null || Target.IsDead() ||
                    Time.time - _start > ModSettings.CounterChaseSeconds.Value
                    || Vector3.Distance(transform.position, Target.transform.position) > ChaseRange;
        if (over)
        {
            if (me != null)
            {
                ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " done (" +
                            (Target == null || Target.IsDead() ? "enemy dead" : "enemy gone / too long") + ", " +
                            Swings + " swing(s), " + _detours + " detour(s), " + (Time.time - _start).ToString("F1") +
                            " s, last blocker '" + LastBlocker + "')");
            }

            if (me != null && _guard)
            {
                TrollCounter.GuardDone(me);
            }
            else if (me != null)
            {
                TrollCounter.Done(me);
            }

            Destroy(this);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Step:488", 2d))
                {
                    ModLog.Every("TrollChase.Step:314", 2d,
                        $"TrollChase.Step: returns false (line 488) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            }
        }

        // D-176: a troll never swings within NoHitRadius of the bed (TrollNoHit, user: no hit zone 15 m from bed). A
        // guard chase there can only stand next to the creature (guard-mob-kills: 998 refused swings in 30 s), so it
        // ends and the troll keeps the guard target as before; TrollGuard does not start one inside the zone.
        if (_guard && TrollNoHit.InZone(transform.position))
        {
            ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " is inside the bed no-hit zone - cannot swing at " +
                        Target.name + ", the guard chase ends (" + Swings + " swing(s))");
            TrollCounter.GuardDone(me);
            Destroy(this);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Step:508", 2d))
                {
                    ModLog.Every("TrollChase.Step:324", 2d,
                        $"TrollChase.Step: returns false (line 508) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            }
        }

        Vector3 point = Target.transform.position;
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        float reach = TrollRage.ReachTo(me, Target);
        JudgeSwing(me);
        float approach = ChaseRules.ApproachDistance(reach, _drySwings);
        if (_detourOpen && Time.time >= _detourUntil)
        {
            _detourOpen = false;
            _lastDetourFailed = !(flat.magnitude < _detourFromDistance - 0.5f);
            ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " detour " + _detours + " over - " + Target.name +
                        " was " + _detourFromDistance.ToString("F1") + " m away, is " + flat.magnitude.ToString("F1") +
                        " m now (" + (_lastDetourFailed ? "NOT closer - the other side is preferred next" : "closer") +
                        ")");
        }

        if (_pushUntil > 0f && PushStep(me))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Step:537", 2d))
                {
                    ModLog.Every("TrollChase.Step:343", 2d,
                        $"TrollChase.Step: returns true (line 537) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        bool detouring = Time.time < _detourUntil;
        if (flat.magnitude > approach)
        {
            _stuckFor = me.GetVelocity().magnitude < StuckSpeed ? _stuckFor + dt : 0f;
            bool windowStuck = false;
            // D-176 (fix10, guard-mob-kills: the window called a troll stalled 5.3 m from the creature while it was
            // swinging - "in attack True" - and started a detour mid-swing): a troll in an attack is not stalled;
            // neither timer runs while it swings
            if (me.InAttack())
            {
                _stuckFor = 0f;
            }

            if (detouring || me.InAttack())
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

            if (!detouring && (_stuckFor >= StuckSeconds || windowStuck))
            {
                StartDetour(me, flat, point,
                    windowStuck
                        ? "moved only " + _windowMoved.ToString("F1") + " m in " + WindowSeconds.ToString("F0") + " s"
                        : "speed under " + StuckSpeed.ToString("F1") + " m/s for " + StuckSeconds.ToString("F1") +
                          " s");
                detouring = true;
            }

            // D-176: the answer of the game's MoveTo is kept (it is false when it did not move the troll) and shows in
            // the stall log
            _lastMoveOk = detouring
                ? Mv().MoveTo(dt, _detourTo, 0.5f, true)
                : Mv().MoveTo(dt, point, approach * 0.8f, true);
        }
        else
        {
            _stuckFor = 0f;
            _winStart = Time.time;
            _winPos = transform.position;
            ai.StopMoving();
        }

        if (!detouring)
        {
            Mv().LookAt(point);
        }

        // D-176 (guard-mob-kills: the chase ran 60 s next to the mob with 0 swings): every reason the troll does not
        // swing is named, once every 2 s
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
        else if (flat.magnitude > approach + SwingSlack)
        {
            why = _drySwings >= ChaseRules.DrySwingsBeforeClosing
                ? "closing in after swings that did not hurt it"
                : "out of reach";
        }
        else if (!ai.IsLookingAt(point, LookAngle))
        {
            why = "not facing it";
        }

        if (why != null)
        {
            Note(me, why, flat.magnitude, reach);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Step:634", 2d))
                {
                    ModLog.Every("TrollChase.Step:401", 2d,
                        $"TrollChase.Step: returns true (line 634) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        // D-180 (fix12 attack-key-farming-creature: after a detour the troll stood 4 m ABOVE the frozen creature, 4.0 m
        // away, and its horizontal swings passed over it - 7 swings, no damage): a creature well below the troll gets
        // the downward swing first, as the farmer does for a low target
        float dy = point.y - transform.position.y;
        // D-201 (g16b-2 guard-mob-kills-open: 1.2 - 1.5 m below, 5 horizontal swings, no hit): a slightly lower target
        // that a swing missed gets the other swing type (ChaseRules.UseDownwardSwing)
        bool low = ChaseRules.UseDownwardSwing(dy, _drySwings);
        ItemDrop.ItemData weapon =
            TrollWeapons.Pick(me, low ? Attack.AttackType.Vertical : Attack.AttackType.Horizontal, false) ??
            TrollWeapons.Pick(me, low ? Attack.AttackType.Horizontal : Attack.AttackType.Vertical, false);
        // every swing says which type it is and why (the g16b-2 log did not show the swing type of a level swing, so a
        // "swings that do not hurt" case could not be told from a wrong type)
        LastSwing = (low ? "downward" : "level") + " swing, target " + (-dy).ToString("F1") + " m below, " +
                    _drySwings + " dry swing(s) before";
        if ((low || _drySwings > 0) && Time.time >= _nextLowLog)
        {
            _nextLowLog = Time.time + 2f;
            ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " - " + Target.name + " is " + (-dy).ToString("F1") +
                        " m below, " + _drySwings + " dry swing(s): " + (low ? "downward" : "level") +
                        " swing (" + (weapon != null ? weapon.m_shared.m_name : "no weapon") + ")");
        }

        if (weapon == null)
        {
            Note(me, "no melee item", flat.magnitude, reach);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Step:670", 2d))
                {
                    ModLog.Every("TrollChase.Step:423", 2d,
                        $"TrollChase.Step: returns true (line 670) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        if (!me.IsItemEquiped(weapon) && !me.EquipItem(weapon, false) && !me.IsItemEquiped(weapon))
        {
            _next = Time.time + RetryGap;
            Note(me, "could not equip " + weapon.m_shared.m_name, flat.magnitude, reach);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Step:685", 2d))
                {
                    ModLog.Every("TrollChase.Step:430", 2d,
                        $"TrollChase.Step: returns true (line 685) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        if (me.StartAttack(Target, false))
        {
            Swings++;
            _healthAtSwing = Target.GetHealth();
            _next = Time.time + Gap;
        }
        else
        {
            _next = Time.time +
                    RetryGap; // D-176: a refused attack is tried again in a quarter of a second, not at every AI step
            Note(me, "StartAttack refused with " + weapon.m_shared.m_name, flat.magnitude, reach);
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Step:709", 2d))
            {
                ModLog.Every("TrollChase.Step:445", 2d,
                    $"TrollChase.Step: returns true (line 709) - inputs (ai={ai}, dt={dt})");
            }

            return true;
        }
    }

    /// No progress towards the creature: names what is in the way and walks to a point beside the line (the side
    /// changes each time). Expected outcome: none. D-179 (1): one step of breaking the small blocker in the way - face
    /// it and swing until it is gone or PushSeconds are over. Expected outcome: true while it runs.
    private bool PushStep(Humanoid me)
    {
        if (_push == null || Time.time >= _pushUntil)
        {
            ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " push-through over - the blocker " +
                        (_push == null ? "is gone" : "still stands") + " after " + _pushSwings + " swing(s)");
            _push = null;
            _pushUntil = 0f;
            _winStart = Time.time;
            _winPos = transform.position;
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.PushStep:733", 2d))
                {
                    ModLog.Every("TrollChase.PushStep:459", 2d,
                        $"TrollChase.PushStep: returns false (line 733) - inputs (me={me})");
                }

                return false;
            }
        }

        Vector3 at = _push.transform.position;
        Mv().LookAt(at);
        ITrollCombat combat = _ctx.Capabilities.Combat;
        if (!combat.InAttack && Time.time >= _nextPushSwing && Mv().IsLookingAt(at, LookAngle))
        {
            Collider c = _push.GetComponentInChildren<Collider>();
            bool low = c != null && c.bounds.max.y < transform.position.y + 1f;
            if (combat.SwingAt(_push, low))
            {
                _pushSwings++;
                _nextPushSwing = Time.time + PushSwingGap;
            }
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.PushStep:758", 2d))
            {
                ModLog.Every("TrollChase.PushStep:476", 2d,
                    $"TrollChase.PushStep: returns true (line 758) - inputs (me={me})");
            }

            return true;
        }
    }

    private void StartDetour(Humanoid me, Vector3 flat, Vector3 point, string trigger)
    {
        TrollPath.RecordBadSpot(transform.position, TrollOrders.Shown(me) + " chasing " + Target.name);
        string what;
        GameObject small = TrollPath.SmallBlocker(me, point, Target.gameObject, out what);
        if (small != null)
        {
            PushThrough(me, small, flat, trigger, what);
        }
        else
        {
            SideStep(me, flat, point, trigger, what);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.StartDetour:0", 2d))
        {
            ModLog.Every("TrollChase.StartDetour:0", 2d,
                $"TrollChase.StartDetour: pushed {small != null} - inputs (me={me}, flat={flat}, point={point}, " +
                $"trigger={trigger})");
        }
    }

    // A small blocker: the troll pushes through it instead of walking around.
    private void PushThrough(Humanoid me, GameObject small, Vector3 flat, string trigger, string what)
    {
        _push = small;
        _pushUntil = Time.time + PushSeconds;
        _pushSwings = 0;
        _nextPushSwing = 0f;
        _stuckFor = 0f;
        ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " makes no progress towards " + Target.name + " (" +
                    trigger + ", " + flat.magnitude.ToString("F1") + " m) - " + what + ": pushes through");
        if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.PushThrough:0", 2d))
        {
            ModLog.Every("TrollChase.PushThrough:0", 2d,
                $"TrollChase.PushThrough: pushes {small} - inputs (me={me}, flat={flat}, trigger={trigger})");
        }
    }

    // No small blocker: the troll walks around it, by the feelers or to the freer side.
    private void SideStep(Humanoid me, Vector3 flat, Vector3 point, string trigger, string what)
    {
        Vector3 feelerPoint;
        string feelerLog;
        bool feel = TrollPath.Feelers(me, point, Target.gameObject, DetourSide, out feelerPoint, out feelerLog);
        Vector3 dir = flat.normalized;
        var right = Vector3.Cross(Vector3.up, dir);
        Vector3 chest0 = transform.position + Vector3.up;
        float freeRight = FreeRun(chest0, right * DetourSide + dir * 2f),
            freeLeft = FreeRun(chest0, -right * DetourSide + dir * 2f);
        bool goRight = PickSide(freeRight, freeLeft);
        _lastSideRight = goRight;
        Vector3 side = right * (goRight ? 1f : -1f);
        Vector3 to = feel ? feelerPoint : transform.position + side * DetourSide + dir * 2f;
        to.y = ZoneSystem.instance != null ? ZoneSystem.instance.GetGroundHeight(to) : to.y;
        _detourTo = to;
        _detourUntil = Time.time + DetourSeconds;
        _stuckFor = 0f;
        _detours++;
        _detourOpen = true;
        _detourFromDistance = flat.magnitude;
        string blocker = BlockerText(transform.position + Vector3.up, dir);
        string detourWhere = feel ? " by the feelers" : " to the " + (goRight ? "right" : "left");
        Character body = me;
        ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " makes no progress towards " + Target.name + " (" +
                    trigger + "; " + flat.magnitude.ToString("F1") + " m; troll at " +
                    transform.position.ToString("F0") +
                    ", target at " + point.ToString("F0") + ") - " + blocker +
                    " - the game's MoveTo reports arrived: " + _lastMoveOk + ", real speed " +
                    body.GetVelocity().magnitude.ToString("F1") +
                    " m/s, in attack " + me.InAttack() + ", staggered " + body.IsStaggering() + ", " +
                    TrollHold.Describe(body) + ", " + TrollMoveDiag.Describe(body, point) + " - blocker probe: " +
                    what + " - " + feelerLog + " - detour " + _detours +
                    detourWhere +
                    " (free run right " + freeRight.ToString("F1") + " m, left " + freeLeft.ToString("F1") + " m" +
                    (_lastDetourFailed ? ", the side of the last failed detour is penalised" : "") + "), walking to " +
                    to.ToString("F0"));
        if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.SideStep:0", 2d))
        {
            ModLog.Every("TrollChase.SideStep:0", 2d,
                $"TrollChase.SideStep: right {goRight} - inputs (me={me}, flat={flat}, point={point}, what={what})");
        }
    }

    // Which side the detour takes: the freer one, the side of the last failed detour penalised, a tie flips the side.
    private bool PickSide(float freeRight, float freeLeft)
    {
        float scoreRight = freeRight - (_lastDetourFailed && _lastSideRight ? FailedSidePenalty : 0f),
            scoreLeft = freeLeft - (_lastDetourFailed && !_lastSideRight ? FailedSidePenalty : 0f);
        bool goRight = Mathf.Abs(scoreRight - scoreLeft) < 0.25f ? !_lastSideRight : scoreRight > scoreLeft;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.PickSide:858", 2d))
        {
            ModLog.Every("TrollChase.PickSide:0", 2d,
                $"TrollChase.PickSide: returns {goRight} (line 858) - inputs (freeRight={freeRight}, freeLeft={freeLeft})");
        }

        return goRight;
    }

    // What stands in the straight line: a 4 m ray first, then a 15 m body-wide cast.
    private static string BlockerText(Vector3 chest, Vector3 dir)
    {
        RaycastHit hit;
        string blocker = "nothing in the straight line (4 m ray, 15 m body-wide cast)";
        if (Physics.Raycast(chest, dir, out hit, 4f))
        {
            blocker = hit.collider.name + " of " + hit.collider.transform.root.name + " at " +
                      hit.distance.ToString("F1") + " m";
        }
        else if (Physics.SphereCast(chest, 0.7f, dir, out hit, 15f))
        {
            blocker = "nothing within 4 m, a body-wide cast finds " + hit.collider.name + " of " +
                      hit.collider.transform.root.name + " at " + hit.distance.ToString("F1") + " m";
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.BlockerText:883", 2d))
        {
            ModLog.Every("TrollChase.BlockerText:0", 2d,
                $"TrollChase.BlockerText: returns {blocker} (line 883) - inputs (chest={chest}, dir={dir})");
        }

        return blocker;
    }

    /// How far a body-wide cast from `from` along `offset` runs before it hits something (the whole length when nothing
    /// is in the way). Expected outcome: metres.
    private static float FreeRun(Vector3 from, Vector3 offset)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.FreeRun", 2d))
        {
            ModLog.Every("TrollChase.FreeRun", 2d, $"TrollChase.FreeRun(from={from}, offset={offset})");
        }

        float length = offset.magnitude;
        RaycastHit hit;
        {
            float freeRun = Physics.SphereCast(from, CastRadius, offset / length, out hit, length)
                ? hit.distance
                : length;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.FreeRun:906", 2d))
            {
                ModLog.Every("TrollChase.FreeRun:906", 2d, $"TrollChase.FreeRun: returns {freeRun} (line 906)");
            }

            return freeRun;
        }
    }

    /// 2026-11-05 (ChaseRules): a swing that just ended is judged by the target's health - a hit resets the dry count,
    /// a miss adds to it; at the threshold the troll closes in.
    private void JudgeSwing(Humanoid me)
    {
        bool inAttack = me.InAttack();
        if (_wasInAttack && !inAttack && _healthAtSwing >= 0f && Target != null)
        {
            if (ChaseRules.IsDry(_healthAtSwing, Target.GetHealth()))
            {
                _drySwings++;
                if (_drySwings == ChaseRules.DrySwingsBeforeClosing)
                {
                    ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " - " + _drySwings +
                                " swing(s) did not hurt " + Target.name + " - steps closer (to " +
                                (ChaseRules.CloseFactor * 100f).ToString("0") + " % of its reach)");
                }
            }
            else
            {
                _drySwings = 0;
            }

            _healthAtSwing = -1f;
        }

        _wasInAttack = inAttack;
    }

    private void Note(Humanoid me, string why, float distance, float reach)
    {
        LastBlocker = why;
        if (Time.time < _nextNote)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollChase.Note:951", 2d))
                {
                    ModLog.Every("TrollChase.Note:571", 2d,
                        $"TrollChase.Note: returns (line 951) - inputs (me={me}, why={why}, distance={distance}, " +
                        $"reach={reach})");
                }

                return;
            }
        }

        _nextNote = Time.time + 2f;
        ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " does not swing at " +
                    (Target != null ? Target.name : "?") + " - " + why + " (" + distance.ToString("F1") +
                    " m, reach " + reach.ToString("F1") + " m, height difference " +
                    (Target != null ? (Target.transform.position.y - transform.position.y).ToString("F1") : "?") +
                    " m, speed " + me.GetVelocity().magnitude.ToString("F1") + " m/s, " + Swings + " swing(s), " +
                    _detours + " detour(s) so far)");
    }
}
