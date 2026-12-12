using System;
using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Application;
using SteveTheTroll.Features.Trolls.Recovery.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Execution;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Recovery.Infrastructure;

/// <summary>
///     D-167 (user spec "Troll Movement - Stuck Detection and Recovery System"): ONE stuck detection and recovery per
///     troll, shared by the farming walk (TrollFarmer) and the walk to the hub (TrollReturn, TrollFarmer.GoHome). The
///     caller hands over the goal, the identity of what it walks to and whether that may be abandoned (a farm target
///     yes, a hub never); this component measures real progress (ProgressMeter), and when the troll is blocked for 3 s
///     it runs the ladder of RecoveryMachine: rage against a destructible obstruction, a detour of 90 degrees and up to
///     10 m, a second L-shaped detour, then the cycle has failed; two failed cycles for the same troll + resource
///     blacklist that resource for that troll for 120 s (RecoveryBook, static: it outlives this component and the
///     farmer). The decisions are game-free (StuckRules, RecoveryMachine, RecoveryBook; unit-tested); this class reads
///     the game (what blocks, which ground is valid) and acts. It lives as long as the troll. Architecture V2 (D-169):
///     the adapter of the recovery slice - reads the facts into a RecoveryInput, RecoveryPipeline decides (alive /
///     owner checks, then the machine), RecoveryExecutor performs the decision (ownership checked again at the
///     execution boundary), movement and swings go through the troll's capabilities (TrollContext).
/// </summary>
internal sealed partial class TrollRecovery : MonoBehaviour
{
    private const float ProbeRadius = 0.6f,
        ProbeDistance = 3f,
        ChestHeight = 1f,
        StaleSeconds = 2f,
        LogSeconds = 3f,
        SwingGap = 0.3f,
        RageReach = 2.8f,
        PruneSeconds = 60f;

    // D-175 (run 175732: still "height change 13.4 m at 1 m" in 6 of 10 directions next to trees - the highest hit was
    // a tree crown / something overhead): the ground a troll can step on is the highest hit at most WalkUp metres above
    // `refY` (the height of the previous step); anything higher is overhead and the chest-height line test decides
    // whether it blocks. Only when nothing is that low the lowest hit counts.
    private const float WalkUp = 2.5f;

    /// Per troll + resource failure counters and blacklists.
    internal static readonly RecoveryBook Book = new();

    private static readonly HashSet<int>
        LoggedPieces = new(); // D-172: the Destructible-piece line once per piece, not every probe

    private static int _mask { get; set; }
    private static int _blockMask { get; set; }
    private static float _nextPrune { get; set; }

    // D-174 (run 170316: "R70 0 m (height change 18.2 m at 1 m)" with nothing in the way - ZoneSystem.GetSolidHeight
    // hits the troll's OWN colliders and backpack chests above a point within its body): the ground under `p` is the
    // highest solid hit that is not part of this troll; no hit -> the game's solid height, else p.y.
    private static readonly RaycastHit[] DownHits = new RaycastHit[16];

    private static int _groundMask { get; set; }

    private static readonly List<float> CandMetres = new();
    private static readonly List<Vector3> CandDirs = new();
    private static readonly List<string> CandNames = new();

    private readonly ProgressMeter _meter = new();
    private TrollContext _ctx;
    private float _d; // distance to the goal in the frame being executed (m)
    private RecoveryExecutor _executor;
    private Vector3 _goal, _intended;
    private GameObject _goalObject, _rageTarget;
    private bool _hasCtx, _canAbandon, _abandon;
    private long _ka, _kb;
    private Obstruction _kind;
    private ResponseStatus _lastStatus = ResponseStatus.Success;
    private float _lastTick, _nextLog, _nextSwing, _rageEnd;

    private float _legPlanned, _legBegan, _legStalled;

    // the running leg
    private Vector3 _legStart, _legTarget, _legLast;

    private float _nextSnapshot;

    private string _obstacleName = "";
    private Character _other;
    private RecoveryPipeline _pipeline;
    private string _troll = "";

    private RecoveryMachine M => _pipeline.Machine;

    /// 2026-11-09 (agent24-y5, spot-return-unreachable: TrollFrozenWatch rebuilt the troll after 30 s against a wall
    /// and the new TrollRecovery started the ladder over - no cycle ever failed): the troll is in the middle of a
    /// recovery cycle (a rung done or running) and the ladder was stepped within StaleSeconds - it is working on being
    /// blocked, it is not frozen. Expected outcome: false for a troll whose AI step does not run.
    internal bool Recovering =>
        _hasCtx && _canAbandon && M.Dirty &&
        Time.time - _lastTick <
        // only a walk the ladder can END (spot, farm target): a hub is never abandoned, there the frozen watch stays
        // the last resort
        StaleSeconds;

    /// A manoeuvre (rage / detour leg) is running right now: the caller must hand the frame to Continue.
    internal bool Busy => M.Stage != RecoveryStage.Travel && Time.time - _lastTick < StaleSeconds;

    internal RecoveryStage Stage => M.Stage;

    private void Awake()
    {
        _ctx = new TrollContext(GetComponent<Character>());
        _pipeline = new RecoveryPipeline();
        // the executor owns the delegates: bound once here (method groups), never per frame
        _executor = new RecoveryExecutor(_ctx, new RecoveryActions
        {
            StartRage = OnStartRage, EndRage = OnEndRage, StartLeg = OnStartLeg, EndLeg = OnEndLeg,
            CycleFailed = OnCycleFailed, CycleReset = OnCycleReset, StartLedge = OnStartLedge, EndLedge = OnEndLedge
        });
        ModLog.Verbose("TrollRecovery: " + TrollTaming.Tag(this) +
                       " set up (Architecture V2: pipeline + executor, capabilities complete " +
                       _ctx.Capabilities.Complete + ")");
    }

    internal static TrollRecovery Of(Component c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Of", 2d))
        {
            ModLog.Every("TrollRecovery.Of", 2d, $"TrollRecovery.Of(c={c})");
        }

        TrollRecovery r = c.GetComponent<TrollRecovery>();
        {
            TrollRecovery ofResult = r != null ? r : c.gameObject.AddComponent<TrollRecovery>();
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Of:143", 2d))
            {
                ModLog.Every("TrollRecovery.Of:143", 2d, $"TrollRecovery.Of: returns {ofResult} (line 143)");
            }

            return ofResult;
        }
    }

    /// The last Tick ended a cycle with the resource blacklisted: the caller gives it up (read once). Expected outcome:
    /// true once per blacklisting.
    internal bool TakeAbandon()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRecovery.TakeAbandon: entered (tick {Environment.TickCount})");
        }

        bool a = _abandon;
        _abandon = false;
        {
            bool takeAbandon = a;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.TakeAbandon:166", 2d))
            {
                ModLog.Every("TrollRecovery.TakeAbandon:131", 2d,
                    $"TrollRecovery.TakeAbandon: returns {takeAbandon} (line 166)");
            }

            return takeAbandon;
        }
    }

    /// The troll reached what it walked to: its failure counter starts again (spec). Expected outcome: 0 failed cycles.
    internal int Reached()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Reached", 2d))
        {
            ModLog.Every("TrollRecovery.Reached", 2d, $"TrollRecovery.Reached: entered (tick {Environment.TickCount})");
        }

        EndLedgeReached();
        if (!_hasCtx || (!M.Dirty && Book.Failed(_troll, _ka, _kb) == 0))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Reached:188", 2d))
                {
                    ModLog.Every("TrollRecovery.Reached:188", 2d,
                        $"TrollRecovery.Reached: returns 0 (line 188) (tick {Environment.TickCount})");
                }

                return 0;
            }
        }

        Book.Recovered(_troll, _ka, _kb);
        _pipeline.BeginCycle(0);
        {
            int reachedResult = Book.Failed(_troll, _ka, _kb);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Reached:202", 2d))
            {
                ModLog.Every("TrollRecovery.Reached:193", 2d,
                    $"TrollRecovery.Reached: returns {reachedResult} (line 202)");
            }

            return reachedResult;
        }
    }

    /// The walk is over (the caller destroyed its target / switched jobs): forget the context so the next walk starts
    /// clean. A running manoeuvre is cut short.
    internal void Forget()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Forget", 2d))
        {
            ModLog.Every("TrollRecovery.Forget", 2d, $"TrollRecovery.Forget: entered (tick {Environment.TickCount})");
        }

        _hasCtx = false;
        _pipeline.Abort();
    }

    /// One frame of a walk. `goal` = where the troll walks (flat distance = progress), (ka, kb) = what it walks to
    /// (KeyOf*), `canAbandon` = a farm target (true) / a hub (false), `expectMovement` = false for an intentional
    /// pause, `goalObject` = the resource itself (never an obstruction). Expected outcome: true = a manoeuvre drove the
    /// troll this frame (the caller issues no movement of its own); false = the caller walks as usual.
    internal bool Tick(float dt, Vector3 goal, long ka, long kb, bool canAbandon, bool expectMovement,
        GameObject goalObject)
    {
        bool result = false;
        // T-217 R1 / R2: no manoeuvre (leg, rage, ledge walk with its direct root writes) under a rider; false = the
        // caller walks as usual, and its walk is refused by its own gate
        if (!RiddenGate.Refuses(GetComponent<Character>(), "TrollRecovery.Tick"))
        {
            ITrollCombat combat = _ctx.Capabilities.Combat;
            bool alive = combat != null && !combat.IsDead;
            if (_forcedLedge && alive && !canAbandon) // forced only on hub walks (a farm walk changes its goal every few seconds)
            {
                result = ForcedLedge(dt, goal, goalObject);
            }
            else
            {
                if (alive)
                {
                    Remember(goal, goalObject, canAbandon, Time.time);
                }

                result = RunTick(dt, ka, kb, expectMovement, combat);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Tick:253", 2d))
        {
            ModLog.Every("TrollRecovery.Tick:253", 2d, $"TrollRecovery.Tick: returns {result} (line 253) - inputs (dt={dt}, goal={goal}, canAbandon={canAbandon})");
        }

        return result;
    }

    // A manoeuvre that has not been stepped for a while is cut short; then the walk's goal is remembered.
    private void Remember(Vector3 goal, GameObject goalObject, bool canAbandon, float now)
    {
        if (M.Stage != RecoveryStage.Travel && now - _lastTick > StaleSeconds)
        {
            ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " manoeuvre cut short (" +
                        (now - _lastTick).ToString("F1") + " s without a step) - walks on");
            _pipeline.Abort();
            _meter.Reset(Flat(goal));
        }

        _lastTick = now;
        _goal = goal;
        _goalObject = goalObject;
        _canAbandon = canAbandon;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Remember:0", 2d))
        {
            ModLog.Every("TrollRecovery.Remember:0", 2d, $"TrollRecovery.Remember: done - inputs (goal={goal}, canAbandon={canAbandon}, now={now})");
        }
    }

    // D-169: decide (pipeline: alive / owner checks, then the machine), then perform (executor: ownership checked
    // again at the boundary).
    private bool RunTick(float dt, long ka, long kb, bool expectMovement, ITrollCombat combat)
    {
        float now = Time.time;
        float d;
        RecoveryInput input = Observe(dt, ka, kb, expectMovement, combat, out d);
        OperationResponse<RecoveryDecision> response = _pipeline.Evaluate(input);
        bool result = response.IsSuccess ? Perform(response, d, dt, combat, now) : Refused(response);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.RunTick:291", 2d))
        {
            ModLog.Every("TrollRecovery.RunTick:291", 2d, $"TrollRecovery.RunTick: returns {result} (line 291) - inputs (dt={dt}, ka={ka}, kb={kb})");
        }

        return result;
    }

    // What the pipeline gets to decide on: the stage's own facts (leg / ledge done, probe of the obstacle, the meter).
    private RecoveryInput Observe(float dt, long ka, long kb, bool expectMovement, ITrollCombat combat, out float d)
    {
        float now = Time.time;
        bool alive = combat != null && !combat.IsDead;
        var input = new RecoveryInput { Now = now, IsAlive = alive, IsOwner = _ctx.IsOwner };
        d = 0f;
        if (alive)
        {
            d = Flat(_goal);
            SyncContext(ka, kb, d, now);
            ReadStage(dt, d, expectMovement, combat, ref input);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Observe:313", 2d))
        {
            ModLog.Every("TrollRecovery.Observe:313", 2d, $"TrollRecovery.Observe: returns {input} (line 313) - inputs (dt={dt}, ka={ka}, kb={kb}, d={d})");
        }

        return input;
    }

    private void SyncContext(long ka, long kb, float d, float now)
    {
        if (!_hasCtx || ka != _ka || kb != _kb)
        {
            string why = !_hasCtx
                ? "no context yet (first walk, or Forget)"
                : "goal key changed " + _ka + "/" + _kb + " -> " + ka + "/" + kb;
            EnterContext(ka, kb, d, why);
        }

        if (now >= _nextPrune)
        {
            _nextPrune = now + PruneSeconds;
            Book.Prune(now);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.SyncContext:0", 2d))
        {
            ModLog.Every("TrollRecovery.SyncContext:0", 2d, $"TrollRecovery.SyncContext: done - inputs (ka={ka}, kb={kb}, d={d}, now={now})");
        }
    }

    // The facts of the running stage: leg / ledge done, the stuck meter and, when stuck, the probe of the obstacle.
    private void ReadStage(float dt, float d, bool expectMovement, ITrollCombat combat, ref RecoveryInput input)
    {
        if (M.Stage == RecoveryStage.Leg)
        {
            input.LegDone = LegDone(dt);
        }

        if (M.Stage == RecoveryStage.Ledge)
        {
            input.LedgeDone = LedgeDone(dt);
        }

        bool travel = M.Stage == RecoveryStage.Travel;
        if (travel)
        {
            _meter.Update(d, dt, expectMovement && !combat.InAttack && !combat.IsStaggering);
        }

        if (travel && _meter.StuckSeconds >= StuckRules.StuckTrigger)
        {
            bool rageable, headOn, cliffAhead, ledgeOk;
            Probe(out rageable, out headOn);
            LedgeFacts(out cliffAhead, out ledgeOk); // item 5
            input.Rageable = rageable;
            input.HeadOn = headOn;
            input.CliffAhead = cliffAhead;
            input.LedgeOk = ledgeOk;
        }

        input.StuckSeconds = _meter.StuckSeconds;
        input.SustainedSeconds = _meter.SustainedSeconds;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.ReadStage:0", 2d))
        {
            ModLog.Every("TrollRecovery.ReadStage:0", 2d, $"TrollRecovery.ReadStage: done - inputs (dt={dt}, d={d}, stage={M.Stage})");
        }
    }

    // The pipeline refused (not alive / not the owner): nothing is driven, a running manoeuvre is cut short.
    private bool Refused(OperationResponse<RecoveryDecision> response)
    {
        if (response.Status != _lastStatus)
        {
            ModLog.Verbose("TrollRecovery: " + TrollTaming.Tag(this) + " recovery " + response.Status + " (" +
                           response.Reason + ") - nothing driven, a running manoeuvre is cut short");
        }

        _lastStatus = response.Status;
        _pipeline.Abort();
        bool result = M.Stage != RecoveryStage.Travel; // Abort leaves Travel, so false: the caller does what it does
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Refused:393", 2d))
        {
            ModLog.Every("TrollRecovery.Refused:393", 2d, $"TrollRecovery.Refused: returns {result} (line 393) - inputs (status={response.Status})");
        }

        return result;
    }

    // Performs the decision, logs how the stuck walk stands, and drives the running stage.
    private bool Perform(OperationResponse<RecoveryDecision> response, float d, float dt, ITrollCombat combat, float now)
    {
        _lastStatus = response.Status;
        if (!response.Value.IsNone)
        {
            _d = d;
            OperationResponse<RecoveryCmd> done = _executor.Execute(response.Value);
            ModLog.Verbose("TrollRecovery: " + TrollTaming.Tag(this) + " decided " + response.Value + " -> " + done);
        }

        LogProgress(d, now);
        bool result = M.Stage != RecoveryStage.Travel && Drive(dt, combat);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Perform:414", 2d))
        {
            ModLog.Every("TrollRecovery.Perform:414", 2d, $"TrollRecovery.Perform: returns {result} (line 414) - inputs (d={d}, dt={dt}, now={now})");
        }

        return result;
    }

    private void LogProgress(float d, float now)
    {
        if (now >= _nextSnapshot && M.Stage == RecoveryStage.Travel && _meter.SustainedSeconds < 1f &&
            _meter.StuckSeconds > 0.5f)
        {
            _nextSnapshot = now + 5f;
            ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " not getting anywhere - " + Snapshot(d));
        }

        if (now >= _nextLog && (M.Stage != RecoveryStage.Travel || _meter.StuckSeconds > 1f))
        {
            _nextLog = now + LogSeconds;
            ModLog.Verbose("TrollRecovery: " + TrollTaming.Tag(this) + " " + M.Stage + " goal " + d.ToString("F1") +
                           " m, stuck " + _meter.StuckSeconds.ToString("F1") + " s, progress " +
                           _meter.SustainedSeconds.ToString("F1")
                           + " s, cycle failures " + Book.Failed(_troll, _ka, _kb) + ", raged " + M.Raged +
                           ", detours " + M.DetoursDone);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.LogProgress:0", 2d))
        {
            ModLog.Every("TrollRecovery.LogProgress:0", 2d, $"TrollRecovery.LogProgress: done - inputs (d={d}, now={now})");
        }
    }

    /// Hands the frame to a running manoeuvre (the caller checks Busy first). Expected outcome: true = it drove the
    /// troll.
    internal bool Continue(float dt)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Continue", 2d))
        {
            ModLog.Every("TrollRecovery.Continue", 2d, $"TrollRecovery.Continue(dt={dt})");
        }

        {
            bool result = _hasCtx && Tick(dt, _goal, _ka, _kb, _canAbandon, false, _goalObject);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Continue:459", 2d))
            {
                ModLog.Every("TrollRecovery.Continue:337", 2d,
                    $"TrollRecovery.Continue: returns {result} (line 459)");
            }

            return result;
        }
    }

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
        if (ka == -2L)
        {
            goalKind = "the hub";
        }
        else if (ka == -3L)
        {
            goalKind = "a far place";
        }

        ModLog.Verbose("TrollRecovery: " + TrollTaming.Tag(this) + " walks to " +
                       goalKind + " " + ka + "/" + kb + ", " +
                       d.ToString("F1") + " m, failed cycles so far "
                       + Book.Failed(_troll, ka, kb) + ", " + (_canAbandon ? "may be abandoned" : "never abandoned"));
    }

    private float Flat(Vector3 goal)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Flat", 2d))
        {
            ModLog.Every("TrollRecovery.Flat", 2d, $"TrollRecovery.Flat(goal={goal})");
        }

        Vector3 f = goal - transform.position;
        f.y = 0f;
        {
            float flatResult = f.magnitude;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Flat:509", 2d))
            {
                ModLog.Every("TrollRecovery.Flat:509", 2d, $"TrollRecovery.Flat: returns {flatResult} (line 509)");
            }

            return flatResult;
        }
    }

    // ---- the executor's actions (D-169: bound once in Awake; _d = the distance of the frame being executed) ----

    private void OnStartRage()
    {
        TrollPath.RecordBadSpot(transform.position, TrollTaming.Tag(this) + " recovery rage"); // D-179 (4)
        _rageEnd = Time.time + StuckRules.RageSeconds;
        ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " is blocked " + _meter.StuckSeconds.ToString("F1") +
                    " s by " + _obstacleName + " (" + _kind + ") " + _d.ToString("F1") +
                    " m from its goal - rage for " + StuckRules.RageSeconds.ToString("0") + " s");
    }

    private void OnEndRage()
    {
        ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " rage over - " +
                    (_rageTarget == null ? "the obstruction is gone" : _obstacleName + " is still there") + ", " +
                    _d.ToString("F1") + " m from its goal");
        _rageTarget = null;
        _meter.Reset(_d);
    }

    private void OnStartLeg(RecoveryDecision decision)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.OnStartLeg", 2d))
        {
            ModLog.Every("TrollRecovery.OnStartLeg", 2d, $"TrollRecovery.OnStartLeg(decision={decision})");
        }

        StartLeg(decision);
    }

    private void OnEndLeg()
    {
        ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " detour " + M.DetoursDone + " done after " +
                    Flat2(_legStart).ToString("F1") + " m - recalculates the route to its goal (" + _d.ToString("F1") +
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
                    StuckRules.SustainedReset.ToString("0") + " s - failure counter of this goal reset (was " +
                    Book.Failed(_troll, _ka, _kb) + ")");
        Book.Recovered(_troll, _ka, _kb);
        _pipeline.BeginCycle(0);
    }

    private float Flat2(Vector3 from)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Flat2", 2d))
        {
            ModLog.Every("TrollRecovery.Flat2", 2d, $"TrollRecovery.Flat2(from={from})");
        }

        Vector3 f = transform.position - from;
        f.y = 0f;
        {
            float flat2 = f.magnitude;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Flat2:586", 2d))
            {
                ModLog.Every("TrollRecovery.Flat2:586", 2d, $"TrollRecovery.Flat2: returns {flat2} (line 586)");
            }

            return flat2;
        }
    }

    /// D-176 (diagnostics): everything about a troll that is not getting anywhere, in one line - where it is and where
    /// it goes, how fast it really moves, the stage, the last obstruction the probe found, detours done, whether it is
    /// in an attack / staggered, and whether TrollHold is stopping it. Expected outcome: the text.
    private string Snapshot(float d)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Snapshot", 2d))
        {
            ModLog.Every("TrollRecovery.Snapshot", 2d, $"TrollRecovery.Snapshot(d={d})");
        }

        Character body = GetComponent<Character>();
        Vector3 p = transform.position;
        return "at " + p.ToString("F0") + ", goal " + _goal.ToString("F0") + ", " + d.ToString("F1") +
               " m to go, real speed " +
               (body != null ? body.GetVelocity().magnitude.ToString("F1") : "?") + " m/s, stage " + M.Stage +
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
                        StuckRules.BlacklistSeconds.ToString("0") + " s (other resources stay available)");
        }
        else
        {
            ModLog.Info("TrollRecovery: " + tag + " cycle state - " + Snapshot(d));
            string turning = M.RightFirst ? "right" : "left";
            string nextCycle = _canAbandon
                ? "one more cycle, turning " + turning + " first"
                : "a hub is never abandoned, tries again turning " + turning + " first";
            ModLog.Info("TrollRecovery: " + tag + " complete recovery cycle failed (" + failed + " so far, " +
                        d.ToString("F1") + " m from its goal) - " + nextCycle);
        }
    }

    // ---- what blocks the way ----
}
