// FarmingExecutor.cs - D-170: the actions a farmer binds once (method groups). Each returns whether it drove ...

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
    internal Func<bool> Stop;
    internal Func<bool> StopFollow;
    internal Func<bool> YieldToFight;
    internal Func<bool> RecoveryDrives;
    internal Func<bool> CheckFull;
    internal Func<bool> GoHome;
    internal Func<bool> NoWeapon;
    internal Func<bool> Work;
    internal Func<bool> Swing;
    internal Func<bool> StepForward;
    internal Func<bool> GiveUp;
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
        if (RuleLog.Due("FarmingExecutor.FarmingExecutor", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmingExecutor.FarmingExecutor", RuleLog.StatusSeconds,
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
        if (RuleLog.Due("FarmingExecutor.Execute", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmingExecutor.Execute", RuleLog.StatusSeconds,
                $"FarmingExecutor.Execute(action={action})");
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
        if (RuleLog.Due("FarmingExecutor.Execute:89", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmingExecutor.Execute:89", RuleLog.StatusSeconds,
                $"FarmingExecutor.Execute: returns {run}");
        }

        return run;
    }

    /// Expected outcome: as Execute, for the swing ladder's answer.
    internal OperationResponse<bool> Execute(SwingAction action)
    {
        if (RuleLog.Due("FarmingExecutor.Execute", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmingExecutor.Execute", RuleLog.StatusSeconds,
                $"FarmingExecutor.Execute(action={action})");
        }

        switch (action)
        {
            case SwingAction.StepForward:
            {
                OperationResponse<bool> run = Run(_a.StepForward, action);
                if (RuleLog.Due("FarmingExecutor.Execute:111", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("FarmingExecutor.Execute:111", RuleLog.StatusSeconds,
                        $"FarmingExecutor.Execute: returns {run}");
                }

                return run;
            }
            case SwingAction.GiveUp:
            {
                OperationResponse<bool> execute = Run(_a.GiveUp, action);
                if (RuleLog.Due("FarmingExecutor.Execute:122", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("FarmingExecutor.Execute:122", RuleLog.StatusSeconds,
                        $"FarmingExecutor.Execute: returns {execute}");
                }

                return execute;
            }
            default:
            {
                OperationResponse<bool> executeResult = Run(_a.Swing, action);
                if (RuleLog.Due("FarmingExecutor.Execute:133", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("FarmingExecutor.Execute:133", RuleLog.StatusSeconds,
                        $"FarmingExecutor.Execute: returns {executeResult}");
                }

                return executeResult;
            }
        }
    }

    // two overloads instead of one taking object: no boxing of the enum on the per-frame path (its name is only built
    // when nothing is bound)
    private OperationResponse<bool> Run(Func<bool> f, FarmAction a)
    {
        if (RuleLog.Due("FarmingExecutor.Run", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmingExecutor.Run", RuleLog.StatusSeconds, $"FarmingExecutor.Run(f={f}, a={a})");
        }

        OperationResponse<bool> run =
            f == null && Mine ? OperationResponse<bool>.Ignored("no action bound for " + a) : Run(f);
        if (RuleLog.Due("FarmingExecutor.Run:155", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmingExecutor.Run:155", RuleLog.StatusSeconds, $"FarmingExecutor.Run: returns {run}");
        }

        return run;
    }

    private OperationResponse<bool> Run(Func<bool> f, SwingAction a)
    {
        if (RuleLog.Due("FarmingExecutor.Run", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmingExecutor.Run", RuleLog.StatusSeconds, $"FarmingExecutor.Run(f={f}, a={a})");
        }

        OperationResponse<bool> run =
            f == null && Mine ? OperationResponse<bool>.Ignored("no action bound for " + a) : Run(f);
        if (RuleLog.Due("FarmingExecutor.Run:174", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmingExecutor.Run:174", RuleLog.StatusSeconds, $"FarmingExecutor.Run: returns {run}");
        }

        return run;
    }

    private OperationResponse<bool> Run(Func<bool> f)
    {
        if (RuleLog.Due("FarmingExecutor.Run", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmingExecutor.Run", RuleLog.StatusSeconds, $"FarmingExecutor.Run(f={f})");
        }

        if (!Mine)
        {
            var rejected = OperationResponse<bool>.Rejected(NotOwner);
            if (RuleLog.Due("FarmingExecutor.Run:195", RuleLog.StatusSeconds))
            {
                RuleLog.Every("FarmingExecutor.Run:195", RuleLog.StatusSeconds,
                    $"FarmingExecutor.Run: returns {rejected}");
            }

            return rejected;
        }

        var success = OperationResponse<bool>.Success(f());
        if (RuleLog.Due("FarmingExecutor.Run:206", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmingExecutor.Run:206", RuleLog.StatusSeconds, $"FarmingExecutor.Run: returns {success}");
        }

        return success;
    }
}
