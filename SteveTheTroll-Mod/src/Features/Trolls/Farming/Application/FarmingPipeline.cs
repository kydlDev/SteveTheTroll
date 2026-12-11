using System;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Domain;

namespace SteveTheTroll.Features.Trolls.Farming.Application;

/// <summary>
///     D-170, farming slice: FarmGateInput -> validation (this client owns the troll: else Rejected, the game's AI
///     runs) -> FarmGateRules -> OperationResponse of FarmAction. One per farmer, built once. Game-free.
/// </summary>
internal sealed class FarmingPipeline
{
    internal const string NotOwner = "another client owns the troll";

    private readonly OperationPipeline<FarmGateInput, FarmAction> _pipeline;

    internal FarmingPipeline(Action<string> trace = null)
    {
        if (RuleLog.Due("FarmingPipeline.FarmingPipeline", 2d))
        {
            RuleLog.Every("FarmingPipeline.FarmingPipeline", 2d, $"FarmingPipeline.FarmingPipeline(trace={trace})");
        }

        _pipeline = new OperationPipeline<FarmGateInput, FarmAction>("FarmingPipeline",
                i => OperationResponse<FarmAction>.Success(FarmGateRules.Decide(i)))
            .Validate("owner", i => ValidationResult.RejectUnless(i.IsOwner, NotOwner));
        _pipeline.Trace = trace;
    }

    /// Expected outcome: Success with the gate's action, Rejected when another client owns the troll.
    internal OperationResponse<FarmAction> Evaluate(FarmGateInput input)
    {
        if (RuleLog.Due("FarmingPipeline.Evaluate", 2d))
        {
            RuleLog.Every("FarmingPipeline.Evaluate", 2d, $"FarmingPipeline.Evaluate(input={input})");
        }

        {
            OperationResponse<FarmAction> run = _pipeline.Run(input);
            if (RuleLog.Due("FarmingPipeline.Evaluate:32", 2d))
            {
                RuleLog.Every("FarmingPipeline.Evaluate:32", 2d,
                    $"FarmingPipeline.Evaluate: returns {run} (line 32)");
            }

            return run;
        }
    }
}
