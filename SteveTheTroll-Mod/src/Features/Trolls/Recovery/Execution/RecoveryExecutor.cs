using System;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Recovery.Domain;

namespace SteveTheTroll.Features.Trolls.Recovery.Execution;

/// <summary>The game-side actions a recovery decision can run (any may be null: that command then does nothing).</summary>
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
    internal const string NothingToDo = "no command", NotOwner = "not the owner - nothing performed";

    private readonly ITrollOwnership _owner;
    private readonly Action<RecoveryDecision> _startLeg;
    private readonly Action _startRage, _endRage, _endLeg, _cycleFailed, _cycleReset, _startLedge, _endLedge;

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
        if (RuleLog.Due("RecoveryExecutor.Execute", 2d))
        {
            RuleLog.Every("RecoveryExecutor.Execute", 2d, $"RecoveryExecutor.Execute(decision={decision})");
        }

        if (decision.IsNone)
        {
            {
                var ignored = OperationResponse<RecoveryCmd>.Ignored(NothingToDo);
                if (RuleLog.Due("RecoveryExecutor.Execute:47", 2d))
                {
                    RuleLog.Every("RecoveryExecutor.Execute:47", 2d,
                        $"RecoveryExecutor.Execute: returns {ignored} (line 70)");
                }

                return ignored;
            }
        }

        if (_owner == null || !_owner.IsOwner)
        {
            {
                var rejected = OperationResponse<RecoveryCmd>.Rejected(NotOwner);
                if (RuleLog.Due("RecoveryExecutor.Execute:52", 2d))
                {
                    RuleLog.Every("RecoveryExecutor.Execute:52", 2d,
                        $"RecoveryExecutor.Execute: returns {rejected} (line 84)");
                }

                return rejected;
            }
        }

        bool ran = Run(decision);
        return ran
            ? OperationResponse<RecoveryCmd>.Success(decision.Command)
            : OperationResponse<RecoveryCmd>.Ignored("no action bound for " + decision.Command);
    }

    private bool Run(RecoveryDecision d)
    {
        if (RuleLog.Due("RecoveryExecutor.Run", 2d))
        {
            RuleLog.Every("RecoveryExecutor.Run", 2d, $"RecoveryExecutor.Run(d={d})");
        }

        switch (d.Command)
        {
            case RecoveryCmd.StartRage:
            {
                bool invoke = Invoke(_startRage);
                if (RuleLog.Due("RecoveryExecutor.Run:66", 2d))
                {
                    RuleLog.Every("RecoveryExecutor.Run:66", 2d,
                        $"RecoveryExecutor.Run: returns {invoke} (line 112)");
                }

                return invoke;
            }
            case RecoveryCmd.EndRage:
            {
                bool run = Invoke(_endRage);
                if (RuleLog.Due("RecoveryExecutor.Run:67", 2d))
                {
                    RuleLog.Every("RecoveryExecutor.Run:67", 2d,
                        $"RecoveryExecutor.Run: returns {run} (line 123)");
                }

                return run;
            }
            case RecoveryCmd.StartLeg:
            {
                if (_startLeg == null)
                {
                    {
                        bool runResult = _startLeg != null;
                        if (RuleLog.Due("RecoveryExecutor.Run:71", 2d))
                        {
                            RuleLog.Every("RecoveryExecutor.Run:71", 2d,
                                $"RecoveryExecutor.Run: returns {runResult} (line 137)");
                        }

                        return runResult;
                    }
                }

                _startLeg(d);
                bool runValue = _startLeg != null;
                if (RuleLog.Due("RecoveryExecutor.Run:75", 2d))
                {
                    RuleLog.Every("RecoveryExecutor.Run:75", 2d,
                        $"RecoveryExecutor.Run: returns {runValue} (line 149)");
                }

                return runValue;
            }
            case RecoveryCmd.EndLeg:
            {
                bool invokeResult = Invoke(_endLeg);
                if (RuleLog.Due("RecoveryExecutor.Run:76", 2d))
                {
                    RuleLog.Every("RecoveryExecutor.Run:76", 2d,
                        $"RecoveryExecutor.Run: returns {invokeResult} (line 160)");
                }

                return invokeResult;
            }
            case RecoveryCmd.StartLedge:
            {
                bool invokeValue = Invoke(_startLedge);
                if (RuleLog.Due("RecoveryExecutor.Run:77", 2d))
                {
                    RuleLog.Every("RecoveryExecutor.Run:77", 2d,
                        $"RecoveryExecutor.Run: returns {invokeValue} (line 171)");
                }

                return invokeValue;
            }
            case RecoveryCmd.EndLedge:
            {
                bool invoke2 = Invoke(_endLedge);
                if (RuleLog.Due("RecoveryExecutor.Run:78", 2d))
                {
                    RuleLog.Every("RecoveryExecutor.Run:78", 2d,
                        $"RecoveryExecutor.Run: returns {invoke2} (line 182)");
                }

                return invoke2;
            }
            case RecoveryCmd.CycleFailed:
            {
                bool invoke3 = Invoke(_cycleFailed);
                if (RuleLog.Due("RecoveryExecutor.Run:79", 2d))
                {
                    RuleLog.Every("RecoveryExecutor.Run:79", 2d,
                        $"RecoveryExecutor.Run: returns {invoke3} (line 193)");
                }

                return invoke3;
            }
            case RecoveryCmd.CycleReset:
            {
                bool invoke4 = Invoke(_cycleReset);
                if (RuleLog.Due("RecoveryExecutor.Run:80", 2d))
                {
                    RuleLog.Every("RecoveryExecutor.Run:80", 2d,
                        $"RecoveryExecutor.Run: returns {invoke4} (line 204)");
                }

                return invoke4;
            }
            default:
            {
                bool run2 = d.Command == RecoveryCmd.None;
                if (RuleLog.Due("RecoveryExecutor.Run:81", 2d))
                {
                    RuleLog.Every("RecoveryExecutor.Run:81", 2d,
                        $"RecoveryExecutor.Run: returns {run2} (line 215)");
                }

                return run2;
            }
        }
    }

    private static bool Invoke(Action a)
    {
        if (RuleLog.Due("RecoveryExecutor.Invoke", 2d))
        {
            RuleLog.Every("RecoveryExecutor.Invoke", 2d, $"RecoveryExecutor.Invoke(a={a})");
        }

        if (a != null)
        {
            a();
        }

        {
            bool invoke = a != null;
            if (RuleLog.Due("RecoveryExecutor.Invoke:93", 2d))
            {
                RuleLog.Every("RecoveryExecutor.Invoke:93", 2d,
                    $"RecoveryExecutor.Invoke: returns {invoke} (line 240)");
            }

            return invoke;
        }
    }
}
