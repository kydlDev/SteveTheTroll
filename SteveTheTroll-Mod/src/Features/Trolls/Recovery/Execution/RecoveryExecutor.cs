// RecoveryExecutor.cs - The game-side actions a recovery decision can run (any may be null: that command then ...

using System;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Recovery.Domain;

namespace SteveTheTroll.Features.Trolls.Recovery.Execution;

/// <summary>
///     The game-side actions a recovery decision can run (any may be null: that command then does nothing).
/// </summary>
internal sealed class RecoveryActions
{
    internal Action StartRage { get; set; }
    internal Action EndRage { get; set; }
    internal Action<RecoveryDecision> StartLeg { get; set; }
    internal Action EndLeg { get; set; }
    internal Action CycleFailed { get; set; }
    internal Action CycleReset { get; set; }
    internal Action StartLedge { get; set; }
    internal Action EndLedge { get; set; }
}

/// <summary>
///     Architecture V2 (D-169), recovery slice: turns a RecoveryDecision into the one side effect it stands for. It
///     owns the delegates (bound once by TrollRecovery to its own methods: no closure per frame), the decision only
///     carries data. Ownership is checked HERE, at the execution boundary: a client that does not own the troll
///     performs nothing. Game-free (the delegates do the game work), so the mapping and the ownership gate are
///     unit-tested.
/// </summary>
internal sealed class RecoveryExecutor
{
    internal const string NothingToDo = "no command";
    internal const string NotOwner = "not the owner - nothing performed";

    private readonly ITrollOwnership _owner;
    private readonly Action<RecoveryDecision> _startLeg;
    private readonly Action _startRage;
    private readonly Action _endRage;
    private readonly Action _endLeg;
    private readonly Action _cycleFailed;
    private readonly Action _cycleReset;
    private readonly Action _startLedge;
    private readonly Action _endLedge;

    internal RecoveryExecutor(ITrollOwnership owner, RecoveryActions actions)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RecoveryExecutor.RecoveryExecutor(owner={owner}, actions={actions})");
        }

        _owner = owner;
        _startLedge = actions.StartLedge;
        _endLedge = actions.EndLedge;
        _startRage = actions.StartRage;
        _endRage = actions.EndRage;
        _startLeg = actions.StartLeg;
        _endLeg = actions.EndLeg;
        _cycleFailed = actions.CycleFailed;
        _cycleReset = actions.CycleReset;
    }

    /// Expected outcome: Success(command) when its action ran; Ignored for None (or a command without an action);
    /// Rejected when this client is not the owner (nothing ran). Success means the action was ISSUED (a leg was
    /// started), not that the troll got anywhere.
    internal OperationResponse<RecoveryCmd> Execute(RecoveryDecision decision)
    {
        if (RuleLog.Due("RecoveryExecutor.Execute", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryExecutor.Execute", RuleLog.StatusSeconds, $"RecoveryExecutor.Execute(decision={decision})");
        }

        if (decision.IsNone)
        {
            var ignored = OperationResponse<RecoveryCmd>.Ignored(NothingToDo);
            if (RuleLog.Due("RecoveryExecutor.Execute:75", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RecoveryExecutor.Execute:75", RuleLog.StatusSeconds,
                    $"RecoveryExecutor.Execute: returns {ignored}");
            }

            return ignored;
        }

        if (_owner == null || !_owner.IsOwner)
        {
            var rejected = OperationResponse<RecoveryCmd>.Rejected(NotOwner);
            if (RuleLog.Due("RecoveryExecutor.Execute:89", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RecoveryExecutor.Execute:89", RuleLog.StatusSeconds,
                    $"RecoveryExecutor.Execute: returns {rejected}");
            }

            return rejected;
        }

        bool ran = Run(decision);
        return ran
            ? OperationResponse<RecoveryCmd>.Success(decision.Command)
            : OperationResponse<RecoveryCmd>.Ignored("no action bound for " + decision.Command);
    }

    private bool Run(RecoveryDecision d)
    {
        bool ok;
        switch (d.Command)
        {
            case RecoveryCmd.StartRage:
                ok = Invoke(_startRage);
                break;
            case RecoveryCmd.EndRage:
                ok = Invoke(_endRage);
                break;
            case RecoveryCmd.StartLeg:
                ok = _startLeg != null;
                if (ok)
                {
                    _startLeg(d);
                }

                break;
            case RecoveryCmd.EndLeg:
                ok = Invoke(_endLeg);
                break;
            case RecoveryCmd.StartLedge:
                ok = Invoke(_startLedge);
                break;
            case RecoveryCmd.EndLedge:
                ok = Invoke(_endLedge);
                break;
            case RecoveryCmd.CycleFailed:
                ok = Invoke(_cycleFailed);
                break;
            case RecoveryCmd.CycleReset:
                ok = Invoke(_cycleReset);
                break;
            default:
                ok = d.Command == RecoveryCmd.None;
                break;
        }

        if (RuleLog.Due("RecoveryExecutor.Run:143", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryExecutor.Run:143", RuleLog.StatusSeconds,
                $"RecoveryExecutor.Run: returns {ok} - inputs (d={d})");
        }

        return ok;
    }

    private static bool Invoke(Action a)
    {
        if (RuleLog.Due("RecoveryExecutor.Invoke", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryExecutor.Invoke", RuleLog.StatusSeconds, $"RecoveryExecutor.Invoke(a={a})");
        }

        if (a != null)
        {
            a();
        }

        bool invoke = a != null;
        if (RuleLog.Due("RecoveryExecutor.Invoke:166", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryExecutor.Invoke:166", RuleLog.StatusSeconds,
                $"RecoveryExecutor.Invoke: returns {invoke}");
        }

        return invoke;
    }
}
