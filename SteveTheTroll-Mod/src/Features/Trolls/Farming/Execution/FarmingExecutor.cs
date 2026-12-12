using System;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Farming.Domain;

namespace SteveTheTroll.Features.Trolls.Farming.Execution;

/// <summary>
///     D-170: the actions a farmer binds once (method groups). Each returns whether it drove the troll this frame (true
///     = the game's AI is skipped).
/// </summary>
internal sealed class FarmingActions
{
    internal Func<bool> Stop, StopFollow, YieldToFight, RecoveryDrives, CheckFull, GoHome, NoWeapon, Work;
    internal Func<bool> Swing, StepForward, GiveUp;
}

/// <summary>
///     D-170, farming slice: performs a FarmAction / SwingAction through the farmer's bound actions. Ownership is
///     checked here (not owner = Rejected, nothing performed). Success(value) = the action ran; value = whether it
///     drove the troll. Game-free.
/// </summary>
internal sealed class FarmingExecutor
{
    internal const string NotOwner = "not the owner - nothing performed";
    private readonly FarmingActions _a;

    private readonly ITrollOwnership _owner;

    internal FarmingExecutor(ITrollOwnership owner, FarmingActions actions)
    {
        if (RuleLog.Due("FarmingExecutor.FarmingExecutor", 2d))
        {
            RuleLog.Every("FarmingExecutor.FarmingExecutor", 2d,
                $"FarmingExecutor.FarmingExecutor(owner={owner}, actions={actions})");
        }

        _owner = owner;
        _a = actions ?? new FarmingActions();
    }

    private bool Mine => _owner != null && _owner.IsOwner;

    /// Expected outcome: Success(drove) when the bound action ran, Rejected when not the owner, Ignored when nothing is
    /// bound for it.
    internal OperationResponse<bool> Execute(FarmAction action)
    {
        if (RuleLog.Due("FarmingExecutor.Execute", 2d))
        {
            RuleLog.Every("FarmingExecutor.Execute", 2d, $"FarmingExecutor.Execute(action={action})");
        }

        Func<bool> job;
        switch (action)
        {
            case FarmAction.Stop:
                job = _a.Stop;
                break;
            case FarmAction.StopFollow:
                job = _a.StopFollow;
                break;
            case FarmAction.YieldToFight:
                job = _a.YieldToFight;
                break;
            case FarmAction.RecoveryDrives:
                job = _a.RecoveryDrives;
                break;
            case FarmAction.CheckFull:
                job = _a.CheckFull;
                break;
            case FarmAction.GoHome:
                job = _a.GoHome;
                break;
            case FarmAction.NoWeapon:
                job = _a.NoWeapon;
                break;
            default:
                job = _a.Work;
                break;
        }

        OperationResponse<bool> run = Run(job, action);
        if (RuleLog.Due("FarmingExecutor.Execute:89", 2d))
        {
            RuleLog.Every("FarmingExecutor.Execute:89", 2d, $"FarmingExecutor.Execute: returns {run} (line 89)");
        }

        return run;
    }

    /// Expected outcome: as Execute, for the swing ladder's answer.
    internal OperationResponse<bool> Execute(SwingAction action)
    {
        if (RuleLog.Due("FarmingExecutor.Execute", 2d))
        {
            RuleLog.Every("FarmingExecutor.Execute", 2d, $"FarmingExecutor.Execute(action={action})");
        }

        switch (action)
        {
            case SwingAction.StepForward:
            {
                OperationResponse<bool> run = Run(_a.StepForward, action);
                if (RuleLog.Due("FarmingExecutor.Execute:111", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:64", 2d,
                        $"FarmingExecutor.Execute: returns {run} (line 111)");
                }

                return run;
            }
            case SwingAction.GiveUp:
            {
                OperationResponse<bool> execute = Run(_a.GiveUp, action);
                if (RuleLog.Due("FarmingExecutor.Execute:122", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:65", 2d,
                        $"FarmingExecutor.Execute: returns {execute} (line 122)");
                }

                return execute;
            }
            default:
            {
                OperationResponse<bool> executeResult = Run(_a.Swing, action);
                if (RuleLog.Due("FarmingExecutor.Execute:133", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:66", 2d,
                        $"FarmingExecutor.Execute: returns {executeResult} (line 133)");
                }

                return executeResult;
            }
        }
    }

    // two overloads instead of one taking object: no boxing of the enum on the per-frame path (its name is only built
    // when nothing is bound)
    private OperationResponse<bool> Run(Func<bool> f, FarmAction a)
    {
        if (RuleLog.Due("FarmingExecutor.Run", 2d))
        {
            RuleLog.Every("FarmingExecutor.Run", 2d, $"FarmingExecutor.Run(f={f}, a={a})");
        }

        {
            OperationResponse<bool> run =
                f == null && Mine ? OperationResponse<bool>.Ignored("no action bound for " + a) : Run(f);
            if (RuleLog.Due("FarmingExecutor.Run:155", 2d))
            {
                RuleLog.Every("FarmingExecutor.Run:155", 2d, $"FarmingExecutor.Run: returns {run} (line 155)");
            }

            return run;
        }
    }

    private OperationResponse<bool> Run(Func<bool> f, SwingAction a)
    {
        if (RuleLog.Due("FarmingExecutor.Run", 2d))
        {
            RuleLog.Every("FarmingExecutor.Run", 2d, $"FarmingExecutor.Run(f={f}, a={a})");
        }

        {
            OperationResponse<bool> run =
                f == null && Mine ? OperationResponse<bool>.Ignored("no action bound for " + a) : Run(f);
            if (RuleLog.Due("FarmingExecutor.Run:174", 2d))
            {
                RuleLog.Every("FarmingExecutor.Run:174", 2d, $"FarmingExecutor.Run: returns {run} (line 174)");
            }

            return run;
        }
    }

    private OperationResponse<bool> Run(Func<bool> f)
    {
        if (RuleLog.Due("FarmingExecutor.Run", 2d))
        {
            RuleLog.Every("FarmingExecutor.Run", 2d, $"FarmingExecutor.Run(f={f})");
        }

        if (!Mine)
        {
            {
                var rejected = OperationResponse<bool>.Rejected(NotOwner);
                if (RuleLog.Due("FarmingExecutor.Run:195", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Run:88", 2d,
                        $"FarmingExecutor.Run: returns {rejected} (line 195)");
                }

                return rejected;
            }
        }

        {
            var success = OperationResponse<bool>.Success(f());
            if (RuleLog.Due("FarmingExecutor.Run:206", 2d))
            {
                RuleLog.Every("FarmingExecutor.Run:206", 2d, $"FarmingExecutor.Run: returns {success} (line 206)");
            }

            return success;
        }
    }
}
