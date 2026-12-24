// TrollRecovery.Ledge.cs - Item 5 (user 2026-11-06): the LEDGE WALK of TrollRecovery - the troll walks the ...

using System;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Recovery.Infrastructure;

/// <summary>
///     Item 5 (user 2026-11-06): the LEDGE WALK of TrollRecovery - the troll walks the straight line to its goal itself
///     with its feet on the terrain under it, so it goes down or up a cliff that the game's navmesh has no way over.
///     Part of the one shared recovery, so every walk that uses it (a tree, a rock, a far place, the way home) gets it.
///     The rules (what is a cliff, when it may start, when it ends) are LedgeRules; this part reads the terrain and
///     moves the troll.
/// </summary>
internal sealed partial class TrollRecovery
{
    private const float TinyMetres = 0.01f;
    private const double FactsLogSeconds = 2d;

    private static readonly RaycastHit[] LedgeHits = new RaycastHit[8];

    private bool _forcedLedge;
    private bool _forcedStarted;
    private string _lastBlocker = "";
    private bool _ledgeActive;
    private float _ledgeBegan;
    private bool _ledgeFar;
    private Vector3 _ledgeGoal;
    private Vector3 _ledgeLast;
    private float _ledgeStalled;
    private Vector3 _ledgeStart;

    /// Counters of every ledge walk of this session (the cliff tests read them): started, and how each one ended.
    internal static int LedgeStarted { get; set; }

    internal static int LedgeArrived { get; set; }
    internal static int LedgeStalledEnds { get; set; }
    internal static int LedgeTimeouts { get; set; }

    /// 2026-11-06 (user: full trolls close to him did not walk home down a steep mountain path): where THIS ledge walk
    /// goes - the goal itself, or for a goal beyond LedgeRules.MaxFlatMetres a point LedgeRules.FarWalkMetres ahead on
    /// the line (the game's path takes over from there).
    private Vector3 LedgeGoal => _ledgeFar ? _ledgeGoal : _goal;

    /// The counters as one line. Expected outcome: "started n, arrived n, stalled n, timed out n".
    internal static string LedgeStats()
    {
        if (RuleLog.Due("TrollRecovery.LedgeStats", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LedgeStats", RuleLog.StatusSeconds,
                $"TrollRecovery.LedgeStats: entered (tick {Environment.TickCount})");
        }

        string ledgeStats = "started " + LedgeStarted + ", arrived " + LedgeArrived + ", stalled " +
                            LedgeStalledEnds + ", timed out " + LedgeTimeouts;
        if (RuleLog.Due("TrollRecovery.LedgeStats:58", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LedgeStats:58", RuleLog.StatusSeconds,
                $"TrollRecovery.LedgeStats: returns {ledgeStats}");
        }

        return ledgeStats;
    }

    /// Test hook support: the next walk of this troll goes over the ledge walk at once (no waiting for the troll to be
    /// stuck), so the walk itself can be tested on any cliff.
    internal void TestForceLedge()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRecovery.TestForceLedge: entered (tick {Environment.TickCount})");
        }

        _forcedLedge = true;
        _forcedStarted = false;
    }

    // The forced ledge walk of TestForceLedge: it replaces the whole ladder until it ends. Expected outcome: true = it
    // drove the troll this frame.
    private bool ForcedLedge(float dt, Vector3 goal, GameObject goalObject)
    {
        if (RuleLog.Due("TrollRecovery.ForcedLedge", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.ForcedLedge", RuleLog.StatusSeconds,
                $"TrollRecovery.ForcedLedge(dt={dt}, goal={goal}, goalObject={goalObject})");
        }

        _goal = goal;
        _goalObject = goalObject;
        _lastTick = Time.time;
        _d = Flat(goal);
        ITrollMovement mv = _ctx.Capabilities.Movement;
        if (mv == null)
        {
            if (RuleLog.Due("TrollRecovery.ForcedLedge:100", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollRecovery.ForcedLedge:100", RuleLog.StatusSeconds,
                    $"TrollRecovery.ForcedLedge: returns false - inputs (dt={dt}, goal={goal}, " +
                    $"goalObject={goalObject})");
            }

            return false;
        }

        if (!_forcedStarted)
        {
            _forcedStarted = true;
            OnStartLedge();
        }

        if (LedgeDone(dt))
        {
            OnEndLedge();
            _forcedLedge = false;
            _forcedStarted = false;
            if (RuleLog.Due("TrollRecovery.ForcedLedge:123", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollRecovery.ForcedLedge:123", RuleLog.StatusSeconds,
                    $"TrollRecovery.ForcedLedge: returns false - inputs (dt={dt}, goal={goal}, " +
                    $"goalObject={goalObject})");
            }

            return false;
        }

        bool ledgeStep = LedgeStep(dt, mv);
        if (RuleLog.Due("TrollRecovery.ForcedLedge:135", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.ForcedLedge:135", RuleLog.StatusSeconds,
                $"TrollRecovery.ForcedLedge: returns {ledgeStep}");
        }

        return ledgeStep;
    }

    /// What the terrain ahead of a stuck troll looks like: `cliff` = it rises / falls by LedgeRules.CliffRise within
    /// CliffProbeMetres on the line to the goal, `ok` = a ledge walk to the goal may start (zones loaded, goal within
    /// the metres and height limits). Expected outcome: both false when the ground is unknown.
    private void LedgeFacts(out bool cliff, out bool ok)
    {
        cliff = false;
        ok = false;
        ZoneSystem zs = ZoneSystem.instance;
        Vector3 p = transform.position;
        Vector3 to = _goal - p;
        to.y = 0f;
        float flat = to.magnitude;
        bool judged = zs != null && flat >= 0.5f && zs.IsZoneLoaded(ZoneSystem.GetZone(p));
        if (judged)
        {
            JudgeLedge(zs, p, to / flat, flat, out cliff, out ok);
        }
        else
        {
            SayNotJudged(zs, p, flat);
        }

        if (RuleLog.Due("TrollRecovery.LedgeFacts:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LedgeFacts:0", RuleLog.StatusSeconds,
                $"TrollRecovery.LedgeFacts: judged {judged}, cliff {cliff}, ok {ok} (tick {Environment.TickCount})");
        }
    }

    // The ledge was not judged (no zone system, goal on the spot, or the troll's zone is not loaded): says why.
    private void SayNotJudged(ZoneSystem zs, Vector3 p, float flat)
    {
        string key = "TrollRecovery.ledgefacts." + TrollTaming.Tag(this);
        if (RuleLog.Due(key, FactsLogSeconds))
        {
            RuleLog.Every(key, FactsLogSeconds, TrollTaming.Tag(this) + " ledge facts: not judged - " + (zs == null
                                                    ? "no zone system"
                                                    : "zone here loaded " + zs.IsZoneLoaded(ZoneSystem.GetZone(p)) +
                                                      ", zone of the goal loaded " +
                                                      zs.IsZoneLoaded(ZoneSystem.GetZone(_goal))) +
                                                ", " +
                                                flat.ToString("F1", CultureInfo.InvariantCulture) +
                                                " m flat to the goal");
        }

        if (RuleLog.Due("TrollRecovery.SayNotJudged:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.SayNotJudged:0", RuleLog.StatusSeconds,
                $"TrollRecovery.SayNotJudged: done - flat {flat} - inputs (p={p})");
        }
    }

    // Probes the ground ahead for a cliff and decides whether a ledge walk to the goal is possible.
    private void JudgeLedge(ZoneSystem zs, Vector3 p, Vector3 dir, float flat, out bool cliff, out bool ok)
    {
        float h0 = zs.GetGroundHeight(p);
        float worst;
        float steepestMetre;
        ProbeAhead(zs, p, dir, h0, out worst, out steepestMetre);
        cliff = LedgeRules.IsCliff(worst);
        // 2026-11-06 (lab run 171219, cliff-walk-mountain-down: "zone of the goal loaded False", the ledge was never
        // judged and the troll stood at the cliff for 100 s while the hub was 72 m away in an unloaded zone): the troll
        // only needs ITS OWN zone to see the cliff; the goal is a known position (a hub / chest / source ZDO), so its
        // own height is used when the ground there is not loaded
        bool goalLoaded = zs.IsZoneLoaded(ZoneSystem.GetZone(_goal));
        float toGoalHeight = (goalLoaded ? zs.GetGroundHeight(_goal) : _goal.y) - h0;
        ok = LedgeRules.IsFar(flat) || LedgeRules.Possible(flat, toGoalHeight);
        string factsKey = "TrollRecovery.ledgefacts." + TrollTaming.Tag(this);
        if (ModLog.IsDue(factsKey, FactsLogSeconds))
        {
            // 2026-11-06 (user: "check the log, how steep was the cliff"): the slope in degrees, the steepest single
            // metre, and WHICH rule allowed / refused the walk
            string why = Verdict(cliff, ok, flat, toGoalHeight);

            if (RuleLog.IsOn())
            {
                ModLog.Every(factsKey, FactsLogSeconds, TrollTaming.Tag(this) + " ledge facts: SLOPE " +
                                                        (Mathf.Atan2(Mathf.Abs(worst), LedgeRules.CliffProbeMetres) *
                                                         Mathf.Rad2Deg)
                                                        .ToString("F0", CultureInfo.InvariantCulture) + " deg over "
                                                        + (int)LedgeRules.CliffProbeMetres +
                                                        " m, steepest metre "
                                                        + steepestMetre.ToString("F1", CultureInfo.InvariantCulture) +
                                                        " m (" +
                                                        (Mathf.Atan2(Mathf.Abs(steepestMetre), 1f) * Mathf.Rad2Deg)
                                                        .ToString("F0", CultureInfo.InvariantCulture) +
                                                        " deg), verdict: " + why + "; the ground " +
                                                        "changes " + worst.ToString("F1", CultureInfo.InvariantCulture)
                                                        + " m within " +
                                                        (int)LedgeRules.CliffProbeMetres + " m ahead (cliff from " +
                                                        LedgeRules.CliffRise.ToString("F1",
                                                            CultureInfo.InvariantCulture)
                                                        + " m) = cliff " + cliff + ", goal " +
                                                        flat.ToString("F1", CultureInfo.InvariantCulture) +
                                                        " m flat and "
                                                        + toGoalHeight.ToString("F1", CultureInfo.InvariantCulture) +
                                                        " m higher (goal height from " +
                                                        (goalLoaded
                                                            ? "the loaded ground"
                                                            : "its known position, zone not loaded") +
                                                        ", ledge walk possible within "
                                                        + LedgeRules.MaxFlatMetres.ToString("F0",
                                                            CultureInfo.InvariantCulture) +
                                                        " m / " + LedgeRules.MaxHeightDifference.ToString("F0",
                                                            CultureInfo.InvariantCulture) + " m) = " + ok);
            }
        }

        if (RuleLog.Due("TrollRecovery.JudgeLedge:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.JudgeLedge:0", RuleLog.StatusSeconds,
                $"TrollRecovery.JudgeLedge: done - cliff {cliff}, ok {ok} - inputs (p={p}, dir={dir}, flat={flat})");
        }
    }

    // The biggest height change from the start and the steepest single metre along the probe line ahead (it stops at
    // the first zone that is not loaded).
    private static void ProbeAhead(ZoneSystem zs, Vector3 p, Vector3 dir, float h0, out float worst,
        out float steepestMetre)
    {
        worst = 0f;
        steepestMetre = 0f;
        float prevH = h0;
        for (int i = 1; i <= (int)LedgeRules.CliffProbeMetres; i++)
        {
            Vector3 q = p + dir * i;
            if (!zs.IsZoneLoaded(ZoneSystem.GetZone(q)))
            {
                break;
            }

            float hq = zs.GetGroundHeight(q);
            if (Mathf.Abs(hq - prevH) > Mathf.Abs(steepestMetre))
            {
                steepestMetre = hq - prevH;
            }

            prevH = hq;
            float change = hq - h0;
            if (Mathf.Abs(change) > Mathf.Abs(worst))
            {
                worst = change;
            }
        }

        if (RuleLog.Due("TrollRecovery.ProbeAhead:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.ProbeAhead:0", RuleLog.StatusSeconds,
                $"TrollRecovery.ProbeAhead: done - worst {worst}, steepest {steepestMetre} - inputs (p={p}, " +
                $"dir={dir})");
        }
    }

    // Which rule allowed or refused the walk, in words.
    private static string Verdict(bool cliff, bool ok, float flat, float toGoalHeight)
    {
        string why = "cliff but the goal is out of reach (" + flat.ToString("F0", CultureInfo.InvariantCulture)
                                                            + " m flat, " +
                                                            toGoalHeight.ToString("F0", CultureInfo.InvariantCulture) +
                                                            " m height difference, limits " +
                                                            LedgeRules.MaxFlatMetres.ToString("F0",
                                                                CultureInfo.InvariantCulture) + " m / " +
                                                            LedgeRules.MaxHeightDifference.ToString("F0",
                                                                CultureInfo.InvariantCulture) + " m)";
        if (!cliff)
        {
            why = "NOT a cliff: the ground changes less than "
                  + LedgeRules.CliffRise.ToString("F1", CultureInfo.InvariantCulture) +
                  " m within " + (int)LedgeRules.CliffProbeMetres + " m";
        }
        else if (ok)
        {
            why = LedgeRules.IsFar(flat)
                ? "cliff, goal beyond " + LedgeRules.MaxFlatMetres.ToString("F0", CultureInfo.InvariantCulture)
                                        + " m so the walk goes " +
                                        LedgeRules.FarWalkMetres.ToString("F0", CultureInfo.InvariantCulture) +
                                        " m ahead only"
                : "cliff, goal within reach";
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("TrollRecovery.Verdict:293", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.Verdict:293", RuleLog.StatusSeconds,
                $"TrollRecovery.Verdict: returns {why} - inputs (cliff={cliff}, ok={ok})");
        }

        return why;
    }

    private bool LedgeDone(float dt)
    {
        if (RuleLog.Due("TrollRecovery.LedgeDone", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LedgeDone", RuleLog.StatusSeconds, $"TrollRecovery.LedgeDone(dt={dt})");
        }

        Vector3 pos = transform.position;
        float moved = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(_ledgeLast.x, 0f, _ledgeLast.z));
        _ledgeStalled = moved < LedgeRules.StallMetres * dt ? _ledgeStalled + dt : 0f;
        _ledgeLast = pos;
        bool ledgeDone = LedgeRules.Done(Flat(LedgeGoal), Time.time - _ledgeBegan, _ledgeStalled);
        if (RuleLog.Due("TrollRecovery.LedgeDone:315", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LedgeDone:315", RuleLog.StatusSeconds,
                $"TrollRecovery.LedgeDone: returns {ledgeDone}");
        }

        return ledgeDone;
    }

    private void OnStartLedge()
    {
        _ledgeStart = transform.position;
        _ledgeLast = _ledgeStart;
        _ledgeBegan = Time.time;
        _ledgeStalled = 0f;
        _ledgeActive = true;
        Vector3 toGoal = _goal - _ledgeStart;
        toGoal.y = 0f;
        _ledgeFar = LedgeRules.IsFar(toGoal.magnitude);
        _ledgeGoal = _ledgeFar ? _ledgeStart + toGoal.normalized * LedgeRules.FarWalkMetres : _goal;
        LedgeStarted++;
        ModLog.Decision("TrollRecovery.ledge", "start",
            TrollTaming.Tag(this) + " at " + _ledgeStart.ToString("F0", CultureInfo.InvariantCulture) + ", goal "
            + _goal.ToString("F0", CultureInfo.InvariantCulture) + ", " +
            _d.ToString("F1", CultureInfo.InvariantCulture) + " m to go, stuck " +
            _meter.StuckSeconds.ToString("F1", CultureInfo.InvariantCulture) + " s, detours done " + M.DetoursDone);
        ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " cannot reach its goal "
                    + _d.ToString("F1", CultureInfo.InvariantCulture) +
                    " m away on the game's path - walks it over the ground itself (ledge walk, down / up a cliff)");
    }

    /// T-214 (run 143626: the hub was within 25 m, the troll was "home" and unloaded, so the walk was never ticked
    /// again and its end was never counted): the caller says the troll REACHED its destination while a ledge walk was
    /// running - that walk ends as "arrived". Expected outcome: true when a running ledge walk was ended.
    private bool EndLedgeReached()
    {
        if (!_ledgeActive)
        {
            if (RuleLog.Due("TrollRecovery.EndLedgeReached:353", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollRecovery.EndLedgeReached:353", RuleLog.StatusSeconds,
                    $"TrollRecovery.EndLedgeReached: returns false (tick {Environment.TickCount})");
            }

            return false;
        }

        _ledgeActive = false;
        _forcedLedge = false;
        _forcedStarted = false;
        float elapsed = Time.time - _ledgeBegan;
        LedgeArrived++;
        ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " ledge walk over after " +
                    Flat2(_ledgeStart).ToString("F1", CultureInfo.InvariantCulture) + " m and "
                    + elapsed.ToString("F1", CultureInfo.InvariantCulture) +
                    " s - the walk reached its destination ("
                    + Flat(_goal).ToString("F1", CultureInfo.InvariantCulture) +
                    " m from the goal point), height change "
                    + (transform.position.y - _ledgeStart.y).ToString("F1", CultureInfo.InvariantCulture) +
                    " m - RESULT arrived (" + LedgeStats() + ")");
        if (RuleLog.Due("TrollRecovery.EndLedgeReached:374", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.EndLedgeReached:374", RuleLog.StatusSeconds,
                $"TrollRecovery.EndLedgeReached: returns true (tick {Environment.TickCount})");
        }

        return true;
    }

    private void OnEndLedge()
    {
        _ledgeActive = false;
        float left = Flat(LedgeGoal);
        float elapsed = Time.time - _ledgeBegan;
        string outcome = LedgeRules.Outcome(left, elapsed, _ledgeStalled);
        if (outcome == "arrived")
        {
            LedgeArrived++;
        }
        else if (outcome == "timeout")
        {
            LedgeTimeouts++;
        }
        else
        {
            LedgeStalledEnds++;
        }

        ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " ledge walk over after " +
                    Flat2(_ledgeStart).ToString("F1", CultureInfo.InvariantCulture) + " m and "
                    + elapsed.ToString("F1", CultureInfo.InvariantCulture) +
                    " s - " + left.ToString("F1", CultureInfo.InvariantCulture) + " m from its goal, height change " +
                    (transform.position.y - _ledgeStart.y).ToString("F1", CultureInfo.InvariantCulture) + " m - RESULT "
                    + outcome + " (" +
                    LedgeStats() + ")");
        _meter.Reset(_d);
    }

    /// One frame of the ledge walk: a short step along the line to the goal, the feet on the terrain there. Expected
    /// outcome: true = it drove the troll (always while the walk runs).
    private bool LedgeStep(float dt, ITrollMovement mv)
    {
        // T-217 R2: this step writes transform.position and Rigidbody.position itself - a zero move direction does not
        // stop it, so it must never run under a rider (manual test 20261110-015153, 01:54:08: 6.5 m in 2 s with the
        // rider's move direction at zero)
        bool refused = RiddenGate.Refuses(GetComponent<Character>(), "TrollRecovery.LedgeStep");
        if (!refused)
        {
            LedgeWalk(dt, mv);
        }

        bool result = !refused;
        if (RuleLog.Due("TrollRecovery.LedgeStep:424", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LedgeStep:424", RuleLog.StatusSeconds,
                $"TrollRecovery.LedgeStep: returns {result} - inputs (dt={dt}, mv={mv})");
        }

        return result;
    }

    // One step of the forced ledge walk towards LedgeGoal.
    private void LedgeWalk(float dt, ITrollMovement mv)
    {
        ZoneSystem zs = ZoneSystem.instance;
        Vector3 pos = transform.position;
        Vector3 flat = LedgeGoal - pos;
        flat.y = 0f;
        float d = flat.magnitude;
        float step = LedgeRules.StepMetres(dt, d);
        string moveKey = "TrollRecovery.ledgemove." + TrollTaming.Tag(this);
        if (RuleLog.IsOn() && ModLog.IsDue(moveKey, FactsLogSeconds))
        {
            // Diagnosis of the forced ledge walks that sometimes move the troll 0 m: is dt zero, is the step zero, or
            // does something else move the troll back?
            ModLog.Every(moveKey, FactsLogSeconds, TrollTaming.Tag(this) + " ledge walk: dt "
                                                                         + dt.ToString("F4",
                                                                             CultureInfo.InvariantCulture) +
                                                                         " s, step " +
                                                                         step.ToString("F3",
                                                                             CultureInfo.InvariantCulture) + " m, "
                                                                         + d.ToString("F1",
                                                                             CultureInfo.InvariantCulture) + " m to " +
                                                                         LedgeGoal.ToString("F1",
                                                                             CultureInfo.InvariantCulture) +
                                                                         ", at " + pos.ToString("F1",
                                                                             CultureInfo.InvariantCulture) +
                                                                         ", game move dir " +
                                                                         GetComponent<Character>().GetMoveDir()
                                                                             .ToString("F1",
                                                                                 CultureInfo.InvariantCulture) +
                                                                         ", time scale " +
                                                                         Time.timeScale.ToString("F2",
                                                                             CultureInfo.InvariantCulture));
        }

        if (zs != null && step > 0f && d >= TinyMetres)
        {
            LedgeMove(zs, pos, flat / d * step, mv);
        }

        if (RuleLog.Due("TrollRecovery.LedgeWalk:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LedgeWalk:0", RuleLog.StatusSeconds,
                $"TrollRecovery.LedgeWalk: done - step {step}, {d} m to go - inputs (dt={dt}, mv={mv})");
        }
    }
}
