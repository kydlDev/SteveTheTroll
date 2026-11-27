using System;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Recovery.Domain;
using KydlCore.Core;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Recovery.Execution;

/// <summary>
///     Architecture V2 (D-169), recovery slice: turns a RecoveryDecision into the one side effect it stands for. It owns
///     the delegates (bound once by TrollRecovery to its own
///     methods: no closure per frame), the decision only carries data. Ownership is checked HERE, at the execution
///     boundary: a client that does not own the troll performs nothing.
///     Game-free (the delegates do the game work), so the mapping and the ownership gate are unit-tested.
/// </summary>
internal sealed class RecoveryExecutor
{
    internal const string NothingToDo = "no command", NotOwner = "not the owner - nothing performed";

    private readonly ITrollOwnership _owner;
    private readonly Action<RecoveryDecision> _startLeg;
    private readonly Action _startRage, _endRage, _endLeg, _cycleFailed, _cycleReset, _startLedge, _endLedge;

    internal RecoveryExecutor(ITrollOwnership owner, Action startRage, Action endRage,
        Action<RecoveryDecision> startLeg, Action endLeg, Action cycleFailed, Action cycleReset, Action startLedge = null,
        Action endLedge = null)
    {
        _startLedge = startLedge;
        _endLedge = endLedge;
        _owner = owner;
        _startRage = startRage;
        _endRage = endRage;
        _startLeg = startLeg;
        _endLeg = endLeg;
        _cycleFailed = cycleFailed;
        _cycleReset = cycleReset;
    }

    /// Expected outcome: Success(command) when its action ran; Ignored for None (or a command without an action); Rejected when this client is not the owner (nothing ran).
    /// Success means the action was ISSUED (a leg was started), not that the troll got anywhere.
    internal OperationResponse<RecoveryCmd> Execute(RecoveryDecision decision)
    {
        if (RuleLog.Due("RecoveryExecutor.Execute", 2d)) RuleLog.Every("RecoveryExecutor.Execute", 2d, $"RecoveryExecutor.Execute(decision={decision})");
        if (decision.IsNone)
        {
            { var returnedAt47 = OperationResponse<RecoveryCmd>.Ignored(NothingToDo); if (RuleLog.Due("RecoveryExecutor.Execute:47", 2d)) RuleLog.Every("RecoveryExecutor.Execute:47", 2d, $"RecoveryExecutor.Execute: returns {returnedAt47} (line 47)"); return returnedAt47; }
        }

        if (_owner == null || !_owner.IsOwner)
        {
            { var returnedAt52 = OperationResponse<RecoveryCmd>.Rejected(NotOwner); if (RuleLog.Due("RecoveryExecutor.Execute:52", 2d)) RuleLog.Every("RecoveryExecutor.Execute:52", 2d, $"RecoveryExecutor.Execute: returns {returnedAt52} (line 52)"); return returnedAt52; }
        }

        bool ran = Run(decision);
        return ran
            ? OperationResponse<RecoveryCmd>.Success(decision.Command)
            : OperationResponse<RecoveryCmd>.Ignored("no action bound for " + decision.Command);
    }

    private bool Run(RecoveryDecision d)
    {
        if (RuleLog.Due("RecoveryExecutor.Run", 2d)) RuleLog.Every("RecoveryExecutor.Run", 2d, $"RecoveryExecutor.Run(d={d})");
        switch (d.Command)
        {
            case RecoveryCmd.StartRage: { var returnedAt66 = Invoke(_startRage); if (RuleLog.Due("RecoveryExecutor.Run:66", 2d)) RuleLog.Every("RecoveryExecutor.Run:66", 2d, $"RecoveryExecutor.Run: returns {returnedAt66} (line 66)"); return returnedAt66; }
            case RecoveryCmd.EndRage: { var returnedAt67 = Invoke(_endRage); if (RuleLog.Due("RecoveryExecutor.Run:67", 2d)) RuleLog.Every("RecoveryExecutor.Run:67", 2d, $"RecoveryExecutor.Run: returns {returnedAt67} (line 67)"); return returnedAt67; }
            case RecoveryCmd.StartLeg:
                if (_startLeg == null)
                {
                    { var returnedAt71 = _startLeg != null; if (RuleLog.Due("RecoveryExecutor.Run:71", 2d)) RuleLog.Every("RecoveryExecutor.Run:71", 2d, $"RecoveryExecutor.Run: returns {returnedAt71} (line 71)"); return returnedAt71; }
                }

                _startLeg(d);
                { var returnedAt75 = _startLeg != null; if (RuleLog.Due("RecoveryExecutor.Run:75", 2d)) RuleLog.Every("RecoveryExecutor.Run:75", 2d, $"RecoveryExecutor.Run: returns {returnedAt75} (line 75)"); return returnedAt75; }
            case RecoveryCmd.EndLeg: { var returnedAt76 = Invoke(_endLeg); if (RuleLog.Due("RecoveryExecutor.Run:76", 2d)) RuleLog.Every("RecoveryExecutor.Run:76", 2d, $"RecoveryExecutor.Run: returns {returnedAt76} (line 76)"); return returnedAt76; }
            case RecoveryCmd.StartLedge: { var returnedAt77 = Invoke(_startLedge); if (RuleLog.Due("RecoveryExecutor.Run:77", 2d)) RuleLog.Every("RecoveryExecutor.Run:77", 2d, $"RecoveryExecutor.Run: returns {returnedAt77} (line 77)"); return returnedAt77; }
            case RecoveryCmd.EndLedge: { var returnedAt78 = Invoke(_endLedge); if (RuleLog.Due("RecoveryExecutor.Run:78", 2d)) RuleLog.Every("RecoveryExecutor.Run:78", 2d, $"RecoveryExecutor.Run: returns {returnedAt78} (line 78)"); return returnedAt78; }
            case RecoveryCmd.CycleFailed: { var returnedAt79 = Invoke(_cycleFailed); if (RuleLog.Due("RecoveryExecutor.Run:79", 2d)) RuleLog.Every("RecoveryExecutor.Run:79", 2d, $"RecoveryExecutor.Run: returns {returnedAt79} (line 79)"); return returnedAt79; }
            case RecoveryCmd.CycleReset: { var returnedAt80 = Invoke(_cycleReset); if (RuleLog.Due("RecoveryExecutor.Run:80", 2d)) RuleLog.Every("RecoveryExecutor.Run:80", 2d, $"RecoveryExecutor.Run: returns {returnedAt80} (line 80)"); return returnedAt80; }
            default: { var returnedAt81 = d.Command == RecoveryCmd.None; if (RuleLog.Due("RecoveryExecutor.Run:81", 2d)) RuleLog.Every("RecoveryExecutor.Run:81", 2d, $"RecoveryExecutor.Run: returns {returnedAt81} (line 81)"); return returnedAt81; }
        }
    }

    private static bool Invoke(Action a)
    {
        if (RuleLog.Due("RecoveryExecutor.Invoke", 2d)) RuleLog.Every("RecoveryExecutor.Invoke", 2d, $"RecoveryExecutor.Invoke(a={a})");
        if (a != null)
        {
            a();
        }

        { var returnedAt93 = a != null; if (RuleLog.Due("RecoveryExecutor.Invoke:93", 2d)) RuleLog.Every("RecoveryExecutor.Invoke:93", 2d, $"RecoveryExecutor.Invoke: returns {returnedAt93} (line 93)"); return returnedAt93; }
    }
}
