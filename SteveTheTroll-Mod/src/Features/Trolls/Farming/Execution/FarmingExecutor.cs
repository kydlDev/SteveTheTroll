using System;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using KydlCore.Core;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Farming.Execution;

/// <summary>
///     D-170: the actions a farmer binds once (method groups). Each returns whether it drove the troll this frame
///     (true = the game's AI is skipped).
/// </summary>
internal sealed class FarmingActions
{
    internal Func<bool> Stop, StopFollow, YieldToFight, RecoveryDrives, CheckFull, GoHome, NoWeapon, Work;
    internal Func<bool> Swing, StepForward, GiveUp;
}

/// <summary>
///     D-170, farming slice: performs a FarmAction / SwingAction through the farmer's bound actions. Ownership is checked
///     here (not owner = Rejected, nothing performed).
///     Success(value) = the action ran; value = whether it drove the troll. Game-free.
/// </summary>
internal sealed class FarmingExecutor
{
    internal const string NotOwner = "not the owner - nothing performed";
    private readonly FarmingActions _a;

    private readonly ITrollOwnership _owner;

    internal FarmingExecutor(ITrollOwnership owner, FarmingActions actions)
    {
        if (RuleLog.Due("FarmingExecutor.FarmingExecutor", 2d)) RuleLog.Every("FarmingExecutor.FarmingExecutor", 2d, $"FarmingExecutor.FarmingExecutor(owner={owner}, actions={actions})");
        _owner = owner;
        _a = actions ?? new FarmingActions();
    }

    private bool Mine => _owner != null && _owner.IsOwner;

    /// Expected outcome: Success(drove) when the bound action ran, Rejected when not the owner, Ignored when nothing is bound for it.
    internal OperationResponse<bool> Execute(FarmAction action)
    {
        if (RuleLog.Due("FarmingExecutor.Execute", 2d)) RuleLog.Every("FarmingExecutor.Execute", 2d, $"FarmingExecutor.Execute(action={action})");
        switch (action)
        {
            case FarmAction.Stop: { var returnedAt47 = Run(_a.Stop, action); if (RuleLog.Due("FarmingExecutor.Execute:47", 2d)) RuleLog.Every("FarmingExecutor.Execute:47", 2d, $"FarmingExecutor.Execute: returns {returnedAt47} (line 47)"); return returnedAt47; }
            case FarmAction.StopFollow: { var returnedAt48 = Run(_a.StopFollow, action); if (RuleLog.Due("FarmingExecutor.Execute:48", 2d)) RuleLog.Every("FarmingExecutor.Execute:48", 2d, $"FarmingExecutor.Execute: returns {returnedAt48} (line 48)"); return returnedAt48; }
            case FarmAction.YieldToFight: { var returnedAt49 = Run(_a.YieldToFight, action); if (RuleLog.Due("FarmingExecutor.Execute:49", 2d)) RuleLog.Every("FarmingExecutor.Execute:49", 2d, $"FarmingExecutor.Execute: returns {returnedAt49} (line 49)"); return returnedAt49; }
            case FarmAction.RecoveryDrives: { var returnedAt50 = Run(_a.RecoveryDrives, action); if (RuleLog.Due("FarmingExecutor.Execute:50", 2d)) RuleLog.Every("FarmingExecutor.Execute:50", 2d, $"FarmingExecutor.Execute: returns {returnedAt50} (line 50)"); return returnedAt50; }
            case FarmAction.CheckFull: { var returnedAt51 = Run(_a.CheckFull, action); if (RuleLog.Due("FarmingExecutor.Execute:51", 2d)) RuleLog.Every("FarmingExecutor.Execute:51", 2d, $"FarmingExecutor.Execute: returns {returnedAt51} (line 51)"); return returnedAt51; }
            case FarmAction.GoHome: { var returnedAt52 = Run(_a.GoHome, action); if (RuleLog.Due("FarmingExecutor.Execute:52", 2d)) RuleLog.Every("FarmingExecutor.Execute:52", 2d, $"FarmingExecutor.Execute: returns {returnedAt52} (line 52)"); return returnedAt52; }
            case FarmAction.NoWeapon: { var returnedAt53 = Run(_a.NoWeapon, action); if (RuleLog.Due("FarmingExecutor.Execute:53", 2d)) RuleLog.Every("FarmingExecutor.Execute:53", 2d, $"FarmingExecutor.Execute: returns {returnedAt53} (line 53)"); return returnedAt53; }
            default: { var returnedAt54 = Run(_a.Work, action); if (RuleLog.Due("FarmingExecutor.Execute:54", 2d)) RuleLog.Every("FarmingExecutor.Execute:54", 2d, $"FarmingExecutor.Execute: returns {returnedAt54} (line 54)"); return returnedAt54; }
        }
    }

    /// Expected outcome: as Execute, for the swing ladder's answer.
    internal OperationResponse<bool> Execute(SwingAction action)
    {
        if (RuleLog.Due("FarmingExecutor.Execute", 2d)) RuleLog.Every("FarmingExecutor.Execute", 2d, $"FarmingExecutor.Execute(action={action})");
        switch (action)
        {
            case SwingAction.StepForward: { var returnedAt64 = Run(_a.StepForward, action); if (RuleLog.Due("FarmingExecutor.Execute:64", 2d)) RuleLog.Every("FarmingExecutor.Execute:64", 2d, $"FarmingExecutor.Execute: returns {returnedAt64} (line 64)"); return returnedAt64; }
            case SwingAction.GiveUp: { var returnedAt65 = Run(_a.GiveUp, action); if (RuleLog.Due("FarmingExecutor.Execute:65", 2d)) RuleLog.Every("FarmingExecutor.Execute:65", 2d, $"FarmingExecutor.Execute: returns {returnedAt65} (line 65)"); return returnedAt65; }
            default: { var returnedAt66 = Run(_a.Swing, action); if (RuleLog.Due("FarmingExecutor.Execute:66", 2d)) RuleLog.Every("FarmingExecutor.Execute:66", 2d, $"FarmingExecutor.Execute: returns {returnedAt66} (line 66)"); return returnedAt66; }
        }
    }

    // two overloads instead of one taking object: no boxing of the enum on the per-frame path (its name is only built when nothing is bound)
    private OperationResponse<bool> Run(Func<bool> f, FarmAction a)
    {
        if (RuleLog.Due("FarmingExecutor.Run", 2d)) RuleLog.Every("FarmingExecutor.Run", 2d, $"FarmingExecutor.Run(f={f}, a={a})");
        { var returnedAt74 = f == null && Mine ? OperationResponse<bool>.Ignored("no action bound for " + a) : Run(f); if (RuleLog.Due("FarmingExecutor.Run:74", 2d)) RuleLog.Every("FarmingExecutor.Run:74", 2d, $"FarmingExecutor.Run: returns {returnedAt74} (line 74)"); return returnedAt74; }
    }

    private OperationResponse<bool> Run(Func<bool> f, SwingAction a)
    {
        if (RuleLog.Due("FarmingExecutor.Run", 2d)) RuleLog.Every("FarmingExecutor.Run", 2d, $"FarmingExecutor.Run(f={f}, a={a})");
        { var returnedAt80 = f == null && Mine ? OperationResponse<bool>.Ignored("no action bound for " + a) : Run(f); if (RuleLog.Due("FarmingExecutor.Run:80", 2d)) RuleLog.Every("FarmingExecutor.Run:80", 2d, $"FarmingExecutor.Run: returns {returnedAt80} (line 80)"); return returnedAt80; }
    }

    private OperationResponse<bool> Run(Func<bool> f)
    {
        if (RuleLog.Due("FarmingExecutor.Run", 2d)) RuleLog.Every("FarmingExecutor.Run", 2d, $"FarmingExecutor.Run(f={f})");
        if (!Mine)
        {
            { var returnedAt88 = OperationResponse<bool>.Rejected(NotOwner); if (RuleLog.Due("FarmingExecutor.Run:88", 2d)) RuleLog.Every("FarmingExecutor.Run:88", 2d, $"FarmingExecutor.Run: returns {returnedAt88} (line 88)"); return returnedAt88; }
        }

        { var returnedAt91 = OperationResponse<bool>.Success(f()); if (RuleLog.Due("FarmingExecutor.Run:91", 2d)) RuleLog.Every("FarmingExecutor.Run:91", 2d, $"FarmingExecutor.Run: returns {returnedAt91} (line 91)"); return returnedAt91; }
    }
}
