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

        switch (action)
        {
            case FarmAction.Stop:
            {
                OperationResponse<bool> run = Run(_a.Stop, action);
                if (RuleLog.Due("FarmingExecutor.Execute:47", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:47", 2d,
                        $"FarmingExecutor.Execute: returns {run} (line 47)");
                }

                return run;
            }
            case FarmAction.StopFollow:
            {
                OperationResponse<bool> execute = Run(_a.StopFollow, action);
                if (RuleLog.Due("FarmingExecutor.Execute:48", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:48", 2d,
                        $"FarmingExecutor.Execute: returns {execute} (line 48)");
                }

                return execute;
            }
            case FarmAction.YieldToFight:
            {
                OperationResponse<bool> executeResult = Run(_a.YieldToFight, action);
                if (RuleLog.Due("FarmingExecutor.Execute:49", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:49", 2d,
                        $"FarmingExecutor.Execute: returns {executeResult} (line 49)");
                }

                return executeResult;
            }
            case FarmAction.RecoveryDrives:
            {
                OperationResponse<bool> runResult = Run(_a.RecoveryDrives, action);
                if (RuleLog.Due("FarmingExecutor.Execute:50", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:50", 2d,
                        $"FarmingExecutor.Execute: returns {runResult} (line 50)");
                }

                return runResult;
            }
            case FarmAction.CheckFull:
            {
                OperationResponse<bool> runValue = Run(_a.CheckFull, action);
                if (RuleLog.Due("FarmingExecutor.Execute:51", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:51", 2d,
                        $"FarmingExecutor.Execute: returns {runValue} (line 51)");
                }

                return runValue;
            }
            case FarmAction.GoHome:
            {
                OperationResponse<bool> run2 = Run(_a.GoHome, action);
                if (RuleLog.Due("FarmingExecutor.Execute:52", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:52", 2d,
                        $"FarmingExecutor.Execute: returns {run2} (line 52)");
                }

                return run2;
            }
            case FarmAction.NoWeapon:
            {
                OperationResponse<bool> run3 = Run(_a.NoWeapon, action);
                if (RuleLog.Due("FarmingExecutor.Execute:53", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:53", 2d,
                        $"FarmingExecutor.Execute: returns {run3} (line 53)");
                }

                return run3;
            }
            default:
            {
                OperationResponse<bool> run4 = Run(_a.Work, action);
                if (RuleLog.Due("FarmingExecutor.Execute:54", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:54", 2d,
                        $"FarmingExecutor.Execute: returns {run4} (line 54)");
                }

                return run4;
            }
        }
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
                if (RuleLog.Due("FarmingExecutor.Execute:64", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:64", 2d,
                        $"FarmingExecutor.Execute: returns {run} (line 64)");
                }

                return run;
            }
            case SwingAction.GiveUp:
            {
                OperationResponse<bool> execute = Run(_a.GiveUp, action);
                if (RuleLog.Due("FarmingExecutor.Execute:65", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:65", 2d,
                        $"FarmingExecutor.Execute: returns {execute} (line 65)");
                }

                return execute;
            }
            default:
            {
                OperationResponse<bool> executeResult = Run(_a.Swing, action);
                if (RuleLog.Due("FarmingExecutor.Execute:66", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Execute:66", 2d,
                        $"FarmingExecutor.Execute: returns {executeResult} (line 66)");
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
            if (RuleLog.Due("FarmingExecutor.Run:74", 2d))
            {
                RuleLog.Every("FarmingExecutor.Run:74", 2d, $"FarmingExecutor.Run: returns {run} (line 74)");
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
            if (RuleLog.Due("FarmingExecutor.Run:80", 2d))
            {
                RuleLog.Every("FarmingExecutor.Run:80", 2d, $"FarmingExecutor.Run: returns {run} (line 80)");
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
                if (RuleLog.Due("FarmingExecutor.Run:88", 2d))
                {
                    RuleLog.Every("FarmingExecutor.Run:88", 2d,
                        $"FarmingExecutor.Run: returns {rejected} (line 88)");
                }

                return rejected;
            }
        }

        {
            var success = OperationResponse<bool>.Success(f());
            if (RuleLog.Due("FarmingExecutor.Run:91", 2d))
            {
                RuleLog.Every("FarmingExecutor.Run:91", 2d, $"FarmingExecutor.Run: returns {success} (line 91)");
            }

            return success;
        }
    }
}
