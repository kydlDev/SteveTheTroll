// TrollCounter.cs - D-084 (user: "When trolls are getting attacked, they should do 3 hits overhead into ...

using System.Collections.Generic;
using System.Globalization;
using System;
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

    private const float IgnoredLogSeconds = 5f;
    private const int MostRemembered = 200;

    private const int CounterSlams = 3;
    private const float CalmSeconds = 60f;

    private static readonly Dictionary<int, State> States = new();

    private static State Of(Character troll)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollCounter.Of", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCounter.Of", RuleLog.StatusSeconds, $"TrollCounter.Of(troll={troll})");
        }

        State s;
        int id = troll.GetInstanceID();
        if (!States.TryGetValue(id, out s))
        {
            s = new State();
            States[id] = s;
            if (States.Count > MostRemembered)
            {
                States.Clear();
            }
        }

        State ofResult = s;
        if (RuleLog.IsOn() && RuleLog.Due("TrollCounter.Of:66", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCounter.Of:66", RuleLog.StatusSeconds, $"TrollCounter.Of: returns {ofResult}");
        }

        return ofResult;
    }

    /// The troll ignores hits now (keeps farming). Expected outcome: true inside the ignore window.
    internal static bool Ignoring(Character troll)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollCounter.Ignoring", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCounter.Ignoring", RuleLog.StatusSeconds, $"TrollCounter.Ignoring(troll={troll})");
        }

        State s;
        bool ignoring = troll != null && States.TryGetValue(troll.GetInstanceID(), out s) &&
                        Time.time < s.IgnoreUntil;
        if (RuleLog.IsOn() && RuleLog.Due("TrollCounter.Ignoring:88", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCounter.Ignoring:88", RuleLog.StatusSeconds,
                $"TrollCounter.Ignoring: returns {ignoring}");
        }

        return ignoring;
    }

    /// A creature hit the troll (TamedTrollStats.HitLog, owner client). Expected outcome: what the troll does
    /// ("ignore", "slam", "chase", "busy").
    internal static string OnHit(Character troll, Character attacker)
    {
        string result = "none";
        if (troll != null && attacker != null && !troll.IsDead())
        {
            ZNetView view = troll.GetComponent<ZNetView>();
            result = view == null || !view.IsValid() || !view.IsOwner() ? "not owner" : RespondTo(troll, attacker);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollCounter.OnHit:109", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCounter.OnHit:109", RuleLog.StatusSeconds,
                $"TrollCounter.OnHit: returns \"{result}\" - inputs (troll={troll}, attacker={attacker})");
        }

        return result;
    }

    // The owned troll was hit: busy, ignore (keeps working), ground slams or chase - D-171: the decision is game-free
    // (CounterRules).
    private static string RespondTo(Character troll, Character attacker)
    {
        bool busy = troll.GetComponent<TrollRage>() != null || troll.GetComponent<TrollSlam>() != null ||
                    troll.GetComponent<TrollChase>() != null;
        State s = Of(troll);
        float now = Time.time;
        CounterResponse answer = CounterRules.Respond(busy, now, s.IgnoreUntil, s.LastResponse, s.Slammed, CalmSeconds);
        string result;
        if (answer == CounterResponse.Busy)
        {
            result = "busy";
        }
        else if (answer == CounterResponse.Ignore)
        {
            if (now - s.LastIgnoredLog > IgnoredLogSeconds)
            {
                s.LastIgnoredLog = now;
                ModLog.Verbose("TrollCounter: " + TrollOrders.Shown(troll) + " ignores the hit of " + attacker.name +
                               " - keeps working (" + (s.IgnoreUntil - now).ToString("F0", CultureInfo.InvariantCulture) + " s left)");
            }

            result = "ignore";
        }
        else
        {
            result = Retaliate(troll, attacker, s, answer, now);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollCounter.RespondTo:148", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCounter.RespondTo:148", RuleLog.StatusSeconds,
                $"TrollCounter.RespondTo: returns \"{result}\" - inputs (troll={troll}, " +
                $"attacker={attacker})");
        }

        return result;
    }

    // The troll answers the hit: ground slams when it is the first time, else it goes for the attacker.
    private static string Retaliate(Character troll, Character attacker, State s, CounterResponse answer, float now)
    {
        s.LastResponse = now;
        s.IgnoreUntil = float.MaxValue; // until the response is done (Done starts the window)
        string result = "chase";
        if (answer == CounterResponse.Slam)
        {
            s.Slammed = true;
            if (TrollSlam.Begin(troll, null, attacker.transform.position, 1, CounterSlams, true) != null)
            {
                ModLog.Info("TrollCounter: " + TrollOrders.Shown(troll) + " hit by " + attacker.name + " - " +
                            CounterSlams + " ground slams, then back to work");
                result = "slam";
            }
        }

        if (result == "chase")
        {
            TrollChase.Begin(troll, attacker);
            ModLog.Info("TrollCounter: " + TrollOrders.Shown(troll) + " hit again by " + attacker.name +
                        " after the quiet time - goes for it");
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollCounter.Retaliate:181", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCounter.Retaliate:181", RuleLog.StatusSeconds,
                $"TrollCounter.Retaliate: returns \"{result}\" - inputs (troll={troll}, " +
                $"attacker={attacker})");
        }

        return result;
    }

    /// A response (slams / chase) is over: the ignore window starts and the troll goes back to work. Expected outcome:
    /// the window end time.
    internal static float Done(Character troll)
    {
        if (troll == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollCounter.Done:197", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollCounter.Done:197", RuleLog.StatusSeconds,
                    $"TrollCounter.Done: returns 0f - inputs (troll={troll})");
            }

            return 0f;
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
                    ModSettings.CounterIgnoreSeconds.Value.ToString("0", CultureInfo.InvariantCulture) + " s");
        float ignoreUntil = s.IgnoreUntil;
        if (RuleLog.IsOn() && RuleLog.Due("TrollCounter.Done:228", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCounter.Done:228", RuleLog.StatusSeconds, $"TrollCounter.Done: returns {ignoreUntil}");
        }

        return ignoreUntil;
    }

    /// A guard chase (TrollGuard) is over: the forced target goes and the farmer looks for its nearest source again; no
    /// ignore window (a creature that still goes for the player is taken on again by the next guard scan). Expected
    /// outcome: true when the troll had a farmer to hand back to.
    internal static bool GuardDone(Character troll)
    {
        if (troll == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollCounter.GuardDone:246", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollCounter.GuardDone:246", RuleLog.StatusSeconds,
                    $"TrollCounter.GuardDone: returns false - inputs (troll={troll})");
            }

            return false;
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
        bool guardDone = f != null;
        if (RuleLog.IsOn() && RuleLog.Due("TrollCounter.GuardDone:275", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCounter.GuardDone:275", RuleLog.StatusSeconds,
                $"TrollCounter.GuardDone: returns {guardDone}");
        }

        return guardDone;
    }

    private sealed class State
    {
        internal float IgnoreUntil;
        internal float LastResponse = -999f;
        internal float LastIgnoredLog = -999f;
        internal bool Slammed;
    }
}

/// <summary>
///     D-084: go to the creature and swing until it is dead (or gone, out of ChaseRange, or CounterChaseSeconds), then
///     TrollCounter.Done.
/// </summary>
internal sealed partial class TrollChase : MonoBehaviour
{
    private const float NoteSeconds = 2f;
    private const float Percent = 100f;
    private const float SphereMetres = 15f;
    private const float BodyRadius = 0.7f;
    private const float RayMetres = 4f;

    private const float ChaseRange = 40f;
    private const float Gap = 0.05f;
    private const float LookAngle = 40f;
    private const float RetryGap = 0.25f;

    // D-176 (guard-mob-kills in a forest, run 220216: the chase stood 12 - 15 m from the creature at 0.0 m/s for 14 s -
    // something solid in the straight line, and the chase only walks straight): no progress for StuckSeconds while out
    // of reach -> a sidestep to alternating sides for DetourSeconds, then straight again.
    private const float StuckSpeed = 0.4f;
    private const float StuckSeconds = 0.8f;
    private const float DetourSeconds = 1.5f;
    private const float DetourSide = 6f;

    // D-176 (fix9, guard-mob-kills in a forest: real speed read 0.5 - 0.9 m/s between 0.0 samples, so the speed timer
    // never reached 0.8 s and the stall was noticed 7 - 11 s late): the stall is ALSO judged by position - less than
    // WindowMetres of net movement in WindowSeconds while out of reach is a stall, however the instantaneous speed
    // looks. The detour side is chosen by what is free (a body-wide cast to both candidate points) and a side whose
    // detour did not bring the troll closer is avoided next time (fix9: detour 1 to the right got closer, detour 2 to
    // the left ran into Rock_4 1.1 m away and did not).
    private const float WindowSeconds = 2f;
    private const float WindowMetres = 1f;
    private const float CastRadius = 0.8f;
    private const float FailedSidePenalty = 4f;

    // D-179 (user "do 1-2 and 4 now"): 1 a small natural blocker (log, stump, bush, small tree) is broken with swings
    // instead of walked round; 2 the detour point comes from 9 feelers (TrollPath.Feelers) instead of a fixed 6 m
    // side-step - the two-side cast below stays as the fallback; 4 every stall is a bad spot (TrollPath). D-181 (fix13
    // attack-key-farming-creature: swings were allowed up to reach + 1 m; the troll stopped 5.6 m from a frozen
    // creature with a 4.9 m reach, swung every 0.05 s, was always in an attack, so it never stepped closer - 20 s of
    // missed swings): a swing only within reach + SwingSlack; beyond that it walks on (MoveTo arrives at 0.8 x reach)
    private const float PushSeconds = 4f;
    private const float PushSwingGap = 0.6f;
    private const float SwingSlack = 0.3f;

    /// One AI step. Expected outcome: true = the chase drove the troll (the game's AI is skipped).
    // D-175 (Architecture V2): the chase goes through the troll's movement capability (TrollContext), built once
    private TrollContext _ctx;

    private float _detourFromDistance;
    private Vector3 _detourTo;
    private int _detours;
    private int _drySwings; // swings in a row that did not hurt the target (ChaseRules)
    private bool _guard;
    private float _healthAtSwing = -1f; // the target's health when the current swing started (-1 = no swing to judge)
    private bool _lastMoveOk;
    private bool _detourOpen;
    private bool _lastSideRight = true;
    private bool _lastDetourFailed;
    private float _nextLowLog;

    private float _nextNote;
    private GameObject _push;
    private int _pushSwings;
    private float _pushUntil;
    private float _nextPushSwing;

    private float _start;
    private float _next;
    private float _stuckFor;
    private float _detourUntil;
    private bool _wasInAttack;
    private Vector3 _winPos;
    private float _winStart;
    private float _windowMoved;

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
                           (Time.time - c._start).ToString("F1", CultureInfo.InvariantCulture) + " s) is replaced by a new one at " +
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
                        ? Vector3.Distance(troll.transform.position, target.transform.position).ToString("F1", CultureInfo.InvariantCulture)
                        : "?") + " m away, speed " + troll.GetVelocity().magnitude.ToString("F1", CultureInfo.InvariantCulture) +
                    " m/s, in no-hit zone " +
                    TrollNoHit.InZone(troll.transform.position));
        TrollChase begin = c;
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.Begin:395", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.Begin:395", RuleLog.StatusSeconds, $"TrollChase.Begin: returns {begin}");
        }

        return begin;
    }

    private ITrollMovement Mv()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.Mv", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.Mv", RuleLog.StatusSeconds, $"TrollChase.Mv: entered (tick {Environment.TickCount})");
        }

        if (_ctx == null)
        {
            _ctx = new TrollContext(GetComponent<Character>());
        }

        ITrollMovement mvResult = _ctx.Capabilities.Movement;
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.Mv:418", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.Mv:418", RuleLog.StatusSeconds, $"TrollChase.Mv: returns {mvResult}");
        }

        return mvResult;
    }

    internal bool Step(MonsterAI ai, float dt)
    {
        Humanoid me = GetComponent<Humanoid>();
        bool drove = false;
        // T-217 R1: no autonomous step under a rider (false = this step did not drive the troll)
        if (!RiddenGate.Refuses(me, "TrollChase.Step"))
        {
            drove = StepNow(me, ai, dt);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.Step:437", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.Step:437", RuleLog.StatusSeconds,
                $"TrollChase.Step: returns {drove} - inputs (ai={ai}, dt={dt})");
        }

        return drove;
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
            if (RuleLog.IsOn() && RuleLog.Due("TrollChase.PushStep:460", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollChase.PushStep:460", RuleLog.StatusSeconds,
                    $"TrollChase.PushStep: returns false - inputs (me={me})");
            }

            return false;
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.PushStep:485", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.PushStep:485", RuleLog.StatusSeconds,
                $"TrollChase.PushStep: returns true - inputs (me={me})");
        }

        return true;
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.StartDetour:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.StartDetour:0", RuleLog.StatusSeconds,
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
                    trigger + ", " + flat.magnitude.ToString("F1", CultureInfo.InvariantCulture) + " m) - " + what + ": pushes through");
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.PushThrough:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.PushThrough:0", RuleLog.StatusSeconds,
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
        string sideName = goRight ? "right" : "left";
        string detourWhere = feel ? " by the feelers" : " to the " + sideName;
        Character body = me;
        ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " makes no progress towards " + Target.name + " (" +
                    trigger + "; " + flat.magnitude.ToString("F1", CultureInfo.InvariantCulture) + " m; troll at " +
                    transform.position.ToString("F0", CultureInfo.InvariantCulture) +
                    ", target at " + point.ToString("F0", CultureInfo.InvariantCulture) + ") - " + blocker +
                    " - the game's MoveTo reports arrived: " + _lastMoveOk + ", real speed " +
                    body.GetVelocity().magnitude.ToString("F1", CultureInfo.InvariantCulture) +
                    " m/s, in attack " + me.InAttack() + ", staggered " + body.IsStaggering() + ", " +
                    TrollHold.Describe(body) + ", " + TrollMoveDiag.Describe(body, point) + " - blocker probe: " +
                    what + " - " + feelerLog + " - detour " + _detours +
                    detourWhere +
                    " (free run right " + freeRight.ToString("F1", CultureInfo.InvariantCulture) + " m, left " + freeLeft.ToString("F1", CultureInfo.InvariantCulture) + " m" +
                    (_lastDetourFailed ? ", the side of the last failed detour is penalised" : "") + "), walking to " +
                    to.ToString("F0", CultureInfo.InvariantCulture));
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.SideStep:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.SideStep:0", RuleLog.StatusSeconds,
                $"TrollChase.SideStep: right {goRight} - inputs (me={me}, flat={flat}, point={point}, what={what})");
        }
    }

    // Which side the detour takes: the freer one, the side of the last failed detour penalised, a tie flips the side.
    private bool PickSide(float freeRight, float freeLeft)
    {
        float scoreRight = freeRight - (_lastDetourFailed && _lastSideRight ? FailedSidePenalty : 0f),
            scoreLeft = freeLeft - (_lastDetourFailed && !_lastSideRight ? FailedSidePenalty : 0f);
        bool goRight = Mathf.Abs(scoreRight - scoreLeft) < 0.25f ? !_lastSideRight : scoreRight > scoreLeft;
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.PickSide:586", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.PickSide:586", RuleLog.StatusSeconds,
                $"TrollChase.PickSide: returns {goRight} - inputs (freeRight={freeRight}, " +
                $"freeLeft={freeLeft})");
        }

        return goRight;
    }

    // What stands in the straight line: a 4 m ray first, then a 15 m body-wide cast.
    private static string BlockerText(Vector3 chest, Vector3 dir)
    {
        RaycastHit hit;
        string blocker = "nothing in the straight line (4 m ray, 15 m body-wide cast)";
        if (Physics.Raycast(chest, dir, out hit, RayMetres))
        {
            blocker = hit.collider.name + " of " + hit.collider.transform.root.name + " at " +
                      hit.distance.ToString("F1", CultureInfo.InvariantCulture) + " m";
        }
        else if (Physics.SphereCast(chest, BodyRadius, dir, out hit, SphereMetres))
        {
            blocker = "nothing within 4 m, a body-wide cast finds " + hit.collider.name + " of " +
                      hit.collider.transform.root.name + " at " + hit.distance.ToString("F1", CultureInfo.InvariantCulture) + " m";
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.BlockerText:611", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.BlockerText:611", RuleLog.StatusSeconds,
                $"TrollChase.BlockerText: returns {blocker} - inputs (chest={chest}, dir={dir})");
        }

        return blocker;
    }

    /// How far a body-wide cast from `from` along `offset` runs before it hits something (the whole length when nothing
    /// is in the way). Expected outcome: metres.
    private static float FreeRun(Vector3 from, Vector3 offset)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.FreeRun", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.FreeRun", RuleLog.StatusSeconds, $"TrollChase.FreeRun(from={from}, offset={offset})");
        }

        float length = offset.magnitude;
        RaycastHit hit;
        float freeRun = Physics.SphereCast(from, CastRadius, offset / length, out hit, length)
            ? hit.distance
            : length;
        if (RuleLog.IsOn() && RuleLog.Due("TrollChase.FreeRun:634", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollChase.FreeRun:634", RuleLog.StatusSeconds, $"TrollChase.FreeRun: returns {freeRun}");
        }

        return freeRun;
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
                                (ChaseRules.CloseFactor * Percent).ToString("0", CultureInfo.InvariantCulture) + " % of its reach)");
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
            if (RuleLog.IsOn() && RuleLog.Due("TrollChase.Note:679", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollChase.Note:679", RuleLog.StatusSeconds,
                    $"TrollChase.Note: returns - inputs (me={me}, why={why}, distance={distance}, " +
                    $"reach={reach})");
            }

            return;
        }

        _nextNote = Time.time + NoteSeconds;
        ModLog.Info("TrollChase: " + TrollOrders.Shown(me) + " does not swing at " +
                    (Target != null ? Target.name : "?") + " - " + why + " (" + distance.ToString("F1", CultureInfo.InvariantCulture) +
                    " m, reach " + reach.ToString("F1", CultureInfo.InvariantCulture) + " m, height difference " +
                    (Target != null ? (Target.transform.position.y - transform.position.y).ToString("F1", CultureInfo.InvariantCulture) : "?") +
                    " m, speed " + me.GetVelocity().magnitude.ToString("F1", CultureInfo.InvariantCulture) + " m/s, " + Swings + " swing(s), " +
                    _detours + " detour(s) so far)");
    }
}
