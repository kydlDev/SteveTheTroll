// TrollRecovery.Split1.cs - Size split of TrollRecovery (PROJECT_RULES 7): the members of TrollRecovery.cs that ...

using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Recovery.Infrastructure;

// Size split of TrollRecovery (PROJECT_RULES 7): the members of TrollRecovery.cs that did not fit the 500-line limit,
// unchanged.
internal sealed partial class TrollRecovery
{
    private void EnterContext(long ka, long kb, float d, string enterReason)
    {
        _troll = _ctx.EnsureId(); // the one explicit id write (owner only), as TrollRegistry.IdOf did here before D-169
        _ka = ka;
        _kb = kb;
        _hasCtx = true;
        _abandon = false;
        // 2026-11-09 (agent24-y3, spot-return-unreachable): the ladder started over after every ledge walk and no cycle
        // ever failed; this says WHY a walk (re)enters the context
        ModLog.Verbose("TrollRecovery: " + TrollTaming.Tag(this) + " enters the walk context - " + enterReason +
                       " (stage was " + M.Stage + ", ledge used " + M.LedgeUsed + ", detours done " + M.DetoursDone +
                       ", cycle failures " + Book.Failed(_troll, ka, kb) + ")");
        _pipeline.BeginCycle(Book.Failed(_troll, ka, kb));
        _meter.NewAttempt(d);
        string goalKind = "a resource";
        if (ka == RecoveryKeys.HubKind)
        {
            goalKind = "the hub";
        }
        else if (ka == RecoveryKeys.PlaceKind)
        {
            goalKind = "a far place";
        }
        else
        {
            // nothing else to do for this case
        }

        ModLog.Verbose("TrollRecovery: " + TrollTaming.Tag(this) + " walks to " +
                       goalKind + " " + ka + "/" + kb + ", " +
                       d.ToString("F1", CultureInfo.InvariantCulture) + " m, failed cycles so far "
                       + Book.Failed(_troll, ka, kb) + ", " + (_canAbandon ? "may be abandoned" : "never abandoned"));
    }


    private float Flat(Vector3 goal)
    {
        if (RuleLog.Due("TrollRecovery.Flat", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.Flat", RuleLog.StatusSeconds, $"TrollRecovery.Flat(goal={goal})");
        }

        Vector3 f = goal - transform.position;
        f.y = 0f;
        float flatResult = f.magnitude;
        if (RuleLog.Due("TrollRecovery.Flat:509", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.Flat:509", RuleLog.StatusSeconds, $"TrollRecovery.Flat: returns {flatResult}");
        }

        return flatResult;
    }


    // ---- the executor's actions (D-169: bound once in Awake; _d = the distance of the frame being executed) ----

    private void OnStartRage()
    {
        TrollPath.RecordBadSpot(transform.position, TrollTaming.Tag(this) + " recovery rage"); // D-179 (4)
        _rageEnd = Time.time + StuckRules.RageSeconds;
        ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " is blocked "
            + _meter.StuckSeconds.ToString("F1", CultureInfo.InvariantCulture) +
                    " s by " + _obstacleName + " (" + _kind + ") " + _d.ToString("F1", CultureInfo.InvariantCulture) +
                    " m from its goal - rage for " + StuckRules.RageSeconds.ToString("0", CultureInfo.InvariantCulture)
                        + " s");
    }


    private void OnEndRage()
    {
        ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " rage over - " +
                    (_rageTarget == null ? "the obstruction is gone" : _obstacleName + " is still there") + ", " +
                    _d.ToString("F1", CultureInfo.InvariantCulture) + " m from its goal");
        _rageTarget = null;
        _meter.Reset(_d);
    }


    private void OnStartLeg(RecoveryDecision decision)
    {
        if (RuleLog.Due("TrollRecovery.OnStartLeg", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.OnStartLeg", RuleLog.StatusSeconds,
                $"TrollRecovery.OnStartLeg(decision={decision})");
        }

        StartLeg(decision);
    }


    private void OnEndLeg()
    {
        ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " detour " + M.DetoursDone + " done after " +
                    Flat2(_legStart).ToString("F1", CultureInfo.InvariantCulture)
                        + " m - recalculates the route to its goal ("
                        + _d.ToString("F1", CultureInfo.InvariantCulture) +
                    " m)");
        _meter.Reset(_d);
    }


    private void OnCycleFailed()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRecovery.OnCycleFailed: entered (tick {Environment.TickCount})");
        }

        CycleFailed(_d);
    }


    private void OnCycleReset()
    {
        ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " made progress for " +
                    StuckRules.SustainedReset.ToString("0", CultureInfo.InvariantCulture)
                        + " s - failure counter of this goal reset (was " +
                    Book.Failed(_troll, _ka, _kb) + ")");
        Book.Recovered(_troll, _ka, _kb);
        _pipeline.BeginCycle(0);
    }


    private float Flat2(Vector3 from)
    {
        if (RuleLog.Due("TrollRecovery.Flat2", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.Flat2", RuleLog.StatusSeconds, $"TrollRecovery.Flat2(from={from})");
        }

        Vector3 f = transform.position - from;
        f.y = 0f;
        float flat2 = f.magnitude;
        if (RuleLog.Due("TrollRecovery.Flat2:586", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.Flat2:586", RuleLog.StatusSeconds, $"TrollRecovery.Flat2: returns {flat2}");
        }

        return flat2;
    }


    /// D-176 (diagnostics): everything about a troll that is not getting anywhere, in one line - where it is and where
    /// it goes, how fast it really moves, the stage, the last obstruction the probe found, detours done, whether it is
    /// in an attack / staggered, and whether TrollHold is stopping it. Expected outcome: the text.
    private string Snapshot(float d)
    {
        if (RuleLog.Due("TrollRecovery.Snapshot", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.Snapshot", RuleLog.StatusSeconds, $"TrollRecovery.Snapshot(d={d})");
        }

        Character body = GetComponent<Character>();
        Vector3 p = transform.position;
        return "at " + p.ToString("F0", CultureInfo.InvariantCulture) + ", goal "
            + _goal.ToString("F0", CultureInfo.InvariantCulture) + ", "
            + d.ToString("F1", CultureInfo.InvariantCulture) +
               " m to go, real speed " +
               (body != null ? body.GetVelocity().magnitude.ToString("F1", CultureInfo.InvariantCulture) : "?")
                   + " m/s, stage " + M.Stage +
               ", detours " + M.DetoursDone + ", raged " + M.Raged +
               ", last obstruction " + _obstacleName + " (" + _kind + "), in attack " +
               (body is Humanoid h && h.InAttack()) + ", staggered " + (body != null && body.IsStaggering()) +
               ", " + TrollHold.Describe(body) + ", " + TrollMoveDiag.Describe(body, _goal);
    }


    private void CycleFailed(float d)
    {
        string tag = TrollTaming.Tag(this);
        TrollPath.RecordBadSpot(transform.position, tag + " recovery cycle failed"); // D-179 (4)
        bool blacklisted = Book.CycleFailed(_troll, _ka, _kb, Time.time, _canAbandon);
        int failed = Book.Failed(_troll, _ka, _kb);
        _pipeline.BeginCycle(blacklisted ? 0 : failed);
        _meter.Reset(d);
        if (blacklisted)
        {
            _abandon = true;
            ModLog.Warn("TrollRecovery: " + tag + " could not reach its resource " + _ka + "/" + _kb + " in " +
                        StuckRules.MaxFailedCycles + " complete recovery cycles - abandons it for " +
                        StuckRules.BlacklistSeconds.ToString("0", CultureInfo.InvariantCulture)
                            + " s (other resources stay available)");
        }
        else
        {
            ModLog.Info("TrollRecovery: " + tag + " cycle state - " + Snapshot(d));
            string turning = M.RightFirst ? "right" : "left";
            string nextCycle = _canAbandon
                ? "one more cycle, turning " + turning + " first"
                : "a hub is never abandoned, tries again turning " + turning + " first";
            ModLog.Info("TrollRecovery: " + tag + " complete recovery cycle failed (" + failed + " so far, " +
                        d.ToString("F1", CultureInfo.InvariantCulture) + " m from its goal) - " + nextCycle);
        }
    }
}
