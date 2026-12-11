using System;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Recovery.Domain;

namespace SteveTheTroll.Features.Trolls.Recovery.Application;

/// <summary>
///     Architecture V2 (D-169), recovery slice: RecoveryInput -> validation (troll alive: else Ignored; this client
///     owns it: else Rejected) -> RecoveryMachine.Step -> OperationResponse of RecoveryDecision. Success with Command
///     None = nothing to do this frame. One pipeline per troll, built once (no allocation per frame). Game-free.
/// </summary>
internal sealed class RecoveryPipeline
{
    internal const string NotAlive = "the troll is dead or gone", NotOwner = "another client owns the troll";

    private readonly OperationPipeline<RecoveryInput, RecoveryDecision> _pipeline;

    internal RecoveryPipeline(Action<string> trace = null)
    {
        if (RuleLog.Due("RecoveryPipeline.RecoveryPipeline", 2d))
        {
            RuleLog.Every("RecoveryPipeline.RecoveryPipeline", 2d, $"RecoveryPipeline.RecoveryPipeline(trace={trace})");
        }

        _pipeline = new OperationPipeline<RecoveryInput, RecoveryDecision>("RecoveryPipeline", Decide)
            .Validate("alive", i => ValidationResult.IgnoreUnless(i.IsAlive, NotAlive))
            .Validate("owner", i => ValidationResult.RejectUnless(i.IsOwner, NotOwner));
        _pipeline.Trace = trace;
    }

    /// The ladder's state (read by the adapter for logs and leg planning; changed only through BeginCycle / Abort /
    /// Evaluate).
    internal RecoveryMachine Machine { get; } = new();

    internal RecoveryStage Stage => Machine.Stage;

    /// One frame. Expected outcome: Success with the decision (Command None most frames); Ignored for a dead troll,
    /// Rejected when another client owns it (the machine is untouched).
    internal OperationResponse<RecoveryDecision> Evaluate(RecoveryInput input)
    {
        if (RuleLog.Due("RecoveryPipeline.Evaluate", 2d))
        {
            RuleLog.Every("RecoveryPipeline.Evaluate", 2d, $"RecoveryPipeline.Evaluate(input={input})");
        }

        {
            OperationResponse<RecoveryDecision> run = _pipeline.Run(input);
            if (RuleLog.Due("RecoveryPipeline.Evaluate:38", 2d))
            {
                RuleLog.Every("RecoveryPipeline.Evaluate:38", 2d,
                    $"RecoveryPipeline.Evaluate: returns {run} (line 38)");
            }

            return run;
        }
    }

    /// A new cycle after `failedCycles` failures (even: right first). Expected outcome: Stage Travel.
    internal RecoveryStage BeginCycle(int failedCycles)
    {
        if (RuleLog.Due("RecoveryPipeline.BeginCycle", 2d))
        {
            RuleLog.Every("RecoveryPipeline.BeginCycle", 2d,
                $"RecoveryPipeline.BeginCycle(failedCycles={failedCycles})");
        }

        Machine.BeginCycle(failedCycles);
        // Stryker disable once Block : BeginCycle always ends in Stage Travel, which is default(RecoveryStage): the
        // block replaced by a default return gives the same value (equivalent mutant)
        {
            RecoveryStage stage = Machine.Stage;
            if (RuleLog.Due("RecoveryPipeline.BeginCycle:46", 2d))
            {
                RuleLog.Every("RecoveryPipeline.BeginCycle:46", 2d,
                    $"RecoveryPipeline.BeginCycle: returns {stage} (line 46)");
            }

            return stage;
        }
    }

    /// A running manoeuvre is cut short. Expected outcome: Stage Travel.
    internal RecoveryStage Abort()
    {
        if (RuleLog.Due("RecoveryPipeline.Abort", 2d))
        {
            RuleLog.Every("RecoveryPipeline.Abort", 2d,
                $"RecoveryPipeline.Abort: entered (tick {Environment.TickCount})");
        }

        Machine.Abort();
        // Stryker disable once Block : Abort always ends in Stage Travel, which is default(RecoveryStage): the block
        // replaced by a default return gives the same value (equivalent mutant)
        {
            RecoveryStage stage = Machine.Stage;
            if (RuleLog.Due("RecoveryPipeline.Abort:54", 2d))
            {
                RuleLog.Every("RecoveryPipeline.Abort:54", 2d,
                    $"RecoveryPipeline.Abort: returns {stage} (line 54)");
            }

            return stage;
        }
    }

    private OperationResponse<RecoveryDecision> Decide(RecoveryInput i)
    {
        if (RuleLog.Due("RecoveryPipeline.Decide", 2d))
        {
            RuleLog.Every("RecoveryPipeline.Decide", 2d, $"RecoveryPipeline.Decide(i={i})");
        }

        RecoveryCmd cmd = Machine.Step(i.Now, i.StuckSeconds, i.SustainedSeconds, i.Rageable, i.HeadOn, i.LegDone,
            i.CliffAhead, i.LedgeOk, i.LedgeDone);
        {
            var success = OperationResponse<RecoveryDecision>.Success(RecoveryDecision.Of(cmd, Machine));
            if (RuleLog.Due("RecoveryPipeline.Decide:62", 2d))
            {
                RuleLog.Every("RecoveryPipeline.Decide:62", 2d,
                    $"RecoveryPipeline.Decide: returns {success} (line 62)");
            }

            return success;
        }
    }
}
