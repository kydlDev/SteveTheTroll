// UnloadPipeline.cs - D-173 (P6): the facts for one stack of an unload (read by TrollDepot.Unload). Readonly ...

using System;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Domain;

namespace SteveTheTroll.Features.Trolls.Backpack.Application;

/// <summary>
///     D-173 (P6): the facts for one stack of an unload (read by TrollDepot.Unload). Readonly struct, game-free.
/// </summary>
internal readonly record struct UnloadInput
{
    internal bool TrollOwner { get; }
    internal bool HasBackpackData { get; }
    internal bool ChestWithRoom { get; }
    internal int Built { get; }
    internal int MaxNew { get; }

    internal UnloadInput(bool trollOwner, bool hasBackpackData, bool chestWithRoom, int built, int maxNew)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"UnloadInput.UnloadInput(trollOwner={trollOwner}, hasBackpackData={hasBackpackData}, " +
                $"chestWithRoom={chestWithRoom}, built={built}, maxNew={maxNew})");
        }

        TrollOwner = trollOwner;
        HasBackpackData = hasBackpackData;
        ChestWithRoom = chestWithRoom;
        Built = built;
        MaxNew = maxNew;
    }
}

/// <summary>
///     D-173 (Architecture V2, P6 unload slice): UnloadInput -> validation (another client owns the troll: Rejected -
///     its chests are written only by the owner; no backpack data: Ignored) -> UnloadRules.ForStack ->
///     OperationResponse of UnloadStep. Built once, no allocation per run. Game-free.
/// </summary>
internal sealed class UnloadPipeline
{
    internal const string NotOwner = "another client owns the troll";
    internal const string NoData = "the troll has no backpack data";

    private readonly OperationPipeline<UnloadInput, UnloadStep> _pipeline;

    internal UnloadPipeline(Action<string> trace = null)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"UnloadPipeline.UnloadPipeline(trace={trace})");
        }

        _pipeline = new OperationPipeline<UnloadInput, UnloadStep>("UnloadPipeline",
                i => OperationResponse<UnloadStep>.Success(UnloadRules.ForStack(i.ChestWithRoom, i.Built, i.MaxNew)))
            .Validate("troll owner", i => ValidationResult.RejectUnless(i.TrollOwner, NotOwner))
            .Validate("backpack data", i => ValidationResult.IgnoreUnless(i.HasBackpackData, NoData));
        _pipeline.Trace = trace;
    }

    internal OperationResponse<UnloadStep> Evaluate(UnloadInput input)
    {
        if (RuleLog.Due("UnloadPipeline.Evaluate", RuleLog.StatusSeconds))
        {
            RuleLog.Every("UnloadPipeline.Evaluate", RuleLog.StatusSeconds, $"UnloadPipeline.Evaluate(input={input})");
        }

        OperationResponse<UnloadStep> evaluate = _pipeline.Run(input);
        if (RuleLog.Due("UnloadPipeline.Evaluate:52", RuleLog.StatusSeconds))
        {
            RuleLog.Every("UnloadPipeline.Evaluate:52", RuleLog.StatusSeconds,
                $"UnloadPipeline.Evaluate: returns {evaluate}");
        }

        return evaluate;
    }
}
