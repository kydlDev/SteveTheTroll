// TrollRecovery.cs - D-167 (user spec "Troll Movement - Stuck Detection and Recovery System"): ONE stuck ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Infrastructure;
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
    private const float SnapshotSeconds = 5f;
    private const float StuckWorthALog = 0.5f;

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

    // D-174 (run 170316: "R70 0 m (height change 18.2 m at 1 m)" with nothing in the way - ZoneSystem.GetSolidHeight
    // hits the troll's OWN colliders and backpack chests above a point within its body): the ground under `p` is the
    // highest solid hit that is not part of this troll; no hit -> the game's solid height, else p.y.
    private static readonly RaycastHit[] DownHits = new RaycastHit[16];

    private static readonly List<float> CandMetres = new();
    private static readonly List<Vector3> CandDirs = new();
    private static readonly List<string> CandNames = new();

    private readonly ProgressMeter _meter = new();
    private TrollContext _ctx;
    private float _d; // distance to the goal in the frame being executed (m)
    private RecoveryExecutor _executor;
    private Vector3 _goal;
    private Vector3 _intended;
    private GameObject _goalObject;
    private GameObject _rageTarget;
    private bool _hasCtx;
    private bool _canAbandon;
    private bool _abandon;
    private long _ka;
    private long _kb;
    private Obstruction _kind;
    private ResponseStatus _lastStatus = ResponseStatus.Success;
    private float _lastTick;
    private float _nextLog;
    private float _nextSwing;
    private float _rageEnd;

    private float _legPlanned;
    private float _legBegan;
    private float _legStalled;

    // the running leg
    private Vector3 _legStart;
    private Vector3 _legTarget;
    private Vector3 _legLast;

    private float _nextSnapshot;

    private string _obstacleName = "";
    private Character _other;
    private RecoveryPipeline _pipeline;
    private string _troll = "";

    private static int _mask { get; set; }
    private static int _blockMask { get; set; }
    private static float _nextPrune { get; set; }

    private static int _groundMask { get; set; }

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
            StartRage = OnStartRage,
            EndRage = OnEndRage,
            StartLeg = OnStartLeg,
            EndLeg = OnEndLeg,
            CycleFailed = OnCycleFailed,
            CycleReset = OnCycleReset,
            StartLedge = OnStartLedge,
            EndLedge = OnEndLedge
        });
        ModLog.Verbose("TrollRecovery: " + TrollTaming.Tag(this) +
                       " set up (Architecture V2: pipeline + executor, capabilities complete " +
                       _ctx.Capabilities.Complete + ")");
    }

    internal static TrollRecovery Of(Component c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Of", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Of", RuleLog.StatusSeconds, $"TrollRecovery.Of(c={c})");
        }

        TrollRecovery r = c.GetComponent<TrollRecovery>();
        TrollRecovery ofResult = r != null ? r : c.gameObject.AddComponent<TrollRecovery>();
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Of:143", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Of:143", RuleLog.StatusSeconds, $"TrollRecovery.Of: returns {ofResult}");
        }

        return ofResult;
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
        bool takeAbandon = a;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.TakeAbandon:166", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.TakeAbandon:131", RuleLog.StatusSeconds,
                $"TrollRecovery.TakeAbandon: returns {takeAbandon}");
        }

        return takeAbandon;
    }

    /// The troll reached what it walked to: its failure counter starts again (spec). Expected outcome: 0 failed cycles.
    internal int Reached()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Reached", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Reached", RuleLog.StatusSeconds, $"TrollRecovery.Reached: entered (tick {Environment.TickCount})");
        }

        EndLedgeReached();
        if (!_hasCtx || (!M.Dirty && Book.Failed(_troll, _ka, _kb) == 0))
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Reached:188", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollRecovery.Reached:188", RuleLog.StatusSeconds,
                    $"TrollRecovery.Reached: returns 0 (tick {Environment.TickCount})");
            }

            return 0;
        }

        Book.Recovered(_troll, _ka, _kb);
        _pipeline.BeginCycle(0);
        int reachedResult = Book.Failed(_troll, _ka, _kb);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Reached:202", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Reached:193", RuleLog.StatusSeconds,
                $"TrollRecovery.Reached: returns {reachedResult}");
        }

        return reachedResult;
    }

    /// The walk is over (the caller destroyed its target / switched jobs): forget the context so the next walk starts
    /// clean. A running manoeuvre is cut short.
    internal void Forget()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Forget", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Forget", RuleLog.StatusSeconds, $"TrollRecovery.Forget: entered (tick {Environment.TickCount})");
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
            if (_forcedLedge && alive &&
                !canAbandon) // forced only on hub walks (a farm walk changes its goal every few seconds)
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Tick:253", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Tick:253", RuleLog.StatusSeconds,
                $"TrollRecovery.Tick: returns {result} - inputs (dt={dt}, goal={goal}, " +
                $"canAbandon={canAbandon})");
        }

        return result;
    }

    // A manoeuvre that has not been stepped for a while is cut short; then the walk's goal is remembered.
    private void Remember(Vector3 goal, GameObject goalObject, bool canAbandon, float now)
    {
        if (M.Stage != RecoveryStage.Travel && now - _lastTick > StaleSeconds)
        {
            ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " manoeuvre cut short (" +
                        (now - _lastTick).ToString("F1", CultureInfo.InvariantCulture) + " s without a step) - walks on");
            _pipeline.Abort();
            _meter.Reset(Flat(goal));
        }

        _lastTick = now;
        _goal = goal;
        _goalObject = goalObject;
        _canAbandon = canAbandon;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Remember:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Remember:0", RuleLog.StatusSeconds,
                $"TrollRecovery.Remember: done - inputs (goal={goal}, canAbandon={canAbandon}, now={now})");
        }
    }

    // D-169: decide (pipeline: alive / owner checks, then the machine), then perform (executor: ownership checked again
    // at the boundary).
    private bool RunTick(float dt, long ka, long kb, bool expectMovement, ITrollCombat combat)
    {
        float now = Time.time;
        float d;
        RecoveryInput input = Observe(dt, ka, kb, expectMovement, combat, out d);
        OperationResponse<RecoveryDecision> response = _pipeline.Evaluate(input);
        bool result = response.IsSuccess ? Perform(response, d, dt, combat, now) : Refused(response);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.RunTick:291", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.RunTick:291", RuleLog.StatusSeconds,
                $"TrollRecovery.RunTick: returns {result} - inputs (dt={dt}, ka={ka}, kb={kb})");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Observe:313", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Observe:313", RuleLog.StatusSeconds,
                $"TrollRecovery.Observe: returns {input} - inputs (dt={dt}, ka={ka}, kb={kb}, d={d})");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.SyncContext:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.SyncContext:0", RuleLog.StatusSeconds,
                $"TrollRecovery.SyncContext: done - inputs (ka={ka}, kb={kb}, d={d}, now={now})");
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
            bool rageable;
            bool headOn;
            bool cliffAhead;
            bool ledgeOk;
            Probe(out rageable, out headOn);
            LedgeFacts(out cliffAhead, out ledgeOk); // item 5
            input.Rageable = rageable;
            input.HeadOn = headOn;
            input.CliffAhead = cliffAhead;
            input.LedgeOk = ledgeOk;
        }

        input.StuckSeconds = _meter.StuckSeconds;
        input.SustainedSeconds = _meter.SustainedSeconds;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.ReadStage:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.ReadStage:0", RuleLog.StatusSeconds,
                $"TrollRecovery.ReadStage: done - inputs (dt={dt}, d={d}, stage={M.Stage})");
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Refused:393", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Refused:393", RuleLog.StatusSeconds,
                $"TrollRecovery.Refused: returns {result} - inputs (status={response.Status})");
        }

        return result;
    }

    // Performs the decision, logs how the stuck walk stands, and drives the running stage.
    private bool Perform(OperationResponse<RecoveryDecision> response, float d, float dt, ITrollCombat combat,
        float now)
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Perform:414", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Perform:414", RuleLog.StatusSeconds,
                $"TrollRecovery.Perform: returns {result} - inputs (d={d}, dt={dt}, now={now})");
        }

        return result;
    }

    private void LogProgress(float d, float now)
    {
        if (now >= _nextSnapshot && M.Stage == RecoveryStage.Travel && _meter.SustainedSeconds < 1f &&
            _meter.StuckSeconds > StuckWorthALog)
        {
            _nextSnapshot = now + SnapshotSeconds;
            ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " not getting anywhere - " + Snapshot(d));
        }

        if (now >= _nextLog && (M.Stage != RecoveryStage.Travel || _meter.StuckSeconds > 1f))
        {
            _nextLog = now + LogSeconds;
            ModLog.Verbose("TrollRecovery: " + TrollTaming.Tag(this) + " " + M.Stage + " goal " + d.ToString("F1", CultureInfo.InvariantCulture) +
                           " m, stuck " + _meter.StuckSeconds.ToString("F1", CultureInfo.InvariantCulture) + " s, progress " +
                           _meter.SustainedSeconds.ToString("F1", CultureInfo.InvariantCulture)
                           + " s, cycle failures " + Book.Failed(_troll, _ka, _kb) + ", raged " + M.Raged +
                           ", detours " + M.DetoursDone);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.LogProgress:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.LogProgress:0", RuleLog.StatusSeconds,
                $"TrollRecovery.LogProgress: done - inputs (d={d}, now={now})");
        }
    }

    /// Hands the frame to a running manoeuvre (the caller checks Busy first). Expected outcome: true = it drove the
    /// troll.
    internal bool Continue(float dt)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Continue", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Continue", RuleLog.StatusSeconds, $"TrollRecovery.Continue(dt={dt})");
        }

        bool result = _hasCtx && Tick(dt, _goal, _ka, _kb, _canAbandon, false, _goalObject);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Continue:459", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRecovery.Continue:337", RuleLog.StatusSeconds,
                $"TrollRecovery.Continue: returns {result}");
        }

        return result;
    }

    // ---- what blocks the way ----
}
