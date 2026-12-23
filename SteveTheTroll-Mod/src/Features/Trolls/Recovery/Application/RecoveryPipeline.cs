// RecoveryPipeline.cs - Architecture V2 (D-169), recovery slice: RecoveryInput -> validation (troll alive: ...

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
    internal const string NotAlive = "the troll is dead or gone";
    internal const string NotOwner = "another client owns the troll";

    private readonly OperationPipeline<RecoveryInput, RecoveryDecision> _pipeline;

    internal RecoveryPipeline(Action<string> trace = null)
    {
        if (RuleLog.Due("RecoveryPipeline.RecoveryPipeline", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryPipeline.RecoveryPipeline", RuleLog.StatusSeconds,
                $"RecoveryPipeline.RecoveryPipeline(trace={trace})");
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
        if (RuleLog.Due("RecoveryPipeline.Evaluate", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryPipeline.Evaluate", RuleLog.StatusSeconds,
                $"RecoveryPipeline.Evaluate(input={input})");
        }

        OperationResponse<RecoveryDecision> run = _pipeline.Run(input);
        if (RuleLog.Due("RecoveryPipeline.Evaluate:38", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryPipeline.Evaluate:38", RuleLog.StatusSeconds,
                $"RecoveryPipeline.Evaluate: returns {run}");
        }

        return run;
    }

    /// A new cycle after `failedCycles` failures (even: right first). Expected outcome: Stage Travel.
    internal RecoveryStage BeginCycle(int failedCycles)
    {
        if (RuleLog.Due("RecoveryPipeline.BeginCycle", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryPipeline.BeginCycle", RuleLog.StatusSeconds,
                $"RecoveryPipeline.BeginCycle(failedCycles={failedCycles})");
        }

        Machine.BeginCycle(failedCycles);
        // Stryker disable once Block : BeginCycle always ends in Stage Travel, which is default(RecoveryStage): the
        // block replaced by a default return gives the same value (equivalent mutant)
        RecoveryStage stage = Machine.Stage;
        if (RuleLog.Due("RecoveryPipeline.BeginCycle:46", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryPipeline.BeginCycle:46", RuleLog.StatusSeconds,
                $"RecoveryPipeline.BeginCycle: returns {stage}");
        }

        return stage;
    }

    /// A running manoeuvre is cut short. Expected outcome: Stage Travel.
    internal RecoveryStage Abort()
    {
        if (RuleLog.Due("RecoveryPipeline.Abort", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryPipeline.Abort", RuleLog.StatusSeconds,
                $"RecoveryPipeline.Abort: entered (tick {Environment.TickCount})");
        }

        Machine.Abort();
        // Stryker disable once Block : Abort always ends in Stage Travel, which is default(RecoveryStage): the block
        // replaced by a default return gives the same value (equivalent mutant)
        RecoveryStage stage = Machine.Stage;
        if (RuleLog.Due("RecoveryPipeline.Abort:54", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryPipeline.Abort:54", RuleLog.StatusSeconds,
                $"RecoveryPipeline.Abort: returns {stage}");
        }

        return stage;
    }

    private OperationResponse<RecoveryDecision> Decide(RecoveryInput i)
    {
        if (RuleLog.Due("RecoveryPipeline.Decide", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryPipeline.Decide", RuleLog.StatusSeconds, $"RecoveryPipeline.Decide(i={i})");
        }

        RecoveryCmd cmd = Machine.Step(i);
        var success = OperationResponse<RecoveryDecision>.Success(RecoveryDecision.Of(cmd, Machine));
        if (RuleLog.Due("RecoveryPipeline.Decide:62", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryPipeline.Decide:62", RuleLog.StatusSeconds,
                $"RecoveryPipeline.Decide: returns {success}");
        }

        return success;
    }
}
