using System;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Contracts;
using KydlCore.Core;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Backpack.Execution;

/// <summary>
///     D-173 (Architecture V2, P6 pickup slice): performs a PickupAction on the drop the adapter is working on. The
///     delegates are bound once by BackpackPickup to its own
///     methods (they act on its current drop: no closure per item). Ownership of the TROLL is checked here, at the
///     execution boundary. Game-free, unit-tested.
/// </summary>
internal sealed class PickupExecutor
{
    internal const string NotOwner = "not the troll's owner - nothing performed",
        Skipped = "nothing to do",
        NoRoom = "no room in any chest";

    private readonly Action _requestOwnership;
    private readonly Func<bool> _take;

    /// `take` puts the current drop into the backpack and removes it from the world; false = no chest had room.
    internal PickupExecutor(Action requestOwnership, Func<bool> take)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"PickupExecutor.PickupExecutor(requestOwnership={requestOwnership}, take={take})");
        _requestOwnership = requestOwnership;
        _take = take;
    }

    /// Expected outcome: Success(Take) when the item went in, Rejected(NoRoom) when no chest had room (the caller stops for this troll), Success(RequestOwnership) when asked,
    /// Ignored for Skip, Rejected(NotOwner) when this client does not own the troll (nothing ran).
    internal OperationResponse<PickupAction> Execute(ITrollOwnership troll, PickupAction action)
    {
        if (RuleLog.Due("PickupExecutor.Execute", 2d)) RuleLog.Every("PickupExecutor.Execute", 2d, $"PickupExecutor.Execute(troll={troll}, action={action})");
        if (action == PickupAction.Skip)
        {
            { var returnedAt40 = OperationResponse<PickupAction>.Ignored(Skipped); if (RuleLog.Due("PickupExecutor.Execute:40", 2d)) RuleLog.Every("PickupExecutor.Execute:40", 2d, $"PickupExecutor.Execute: returns {returnedAt40} (line 40)"); return returnedAt40; }
        }

        if (troll == null || !troll.IsOwner)
        {
            { var returnedAt45 = OperationResponse<PickupAction>.Rejected(NotOwner); if (RuleLog.Due("PickupExecutor.Execute:45", 2d)) RuleLog.Every("PickupExecutor.Execute:45", 2d, $"PickupExecutor.Execute: returns {returnedAt45} (line 45)"); return returnedAt45; }
        }

        if (action == PickupAction.RequestOwnership)
        {
            if (_requestOwnership != null)
            {
                _requestOwnership();
            }

            { var returnedAt55 = OperationResponse<PickupAction>.Success(action); if (RuleLog.Due("PickupExecutor.Execute:55", 2d)) RuleLog.Every("PickupExecutor.Execute:55", 2d, $"PickupExecutor.Execute: returns {returnedAt55} (line 55)"); return returnedAt55; }
        }

        bool taken = _take != null && _take();
        return taken
            ? OperationResponse<PickupAction>.Success(action)
            : OperationResponse<PickupAction>.Rejected(NoRoom);
    }
}
