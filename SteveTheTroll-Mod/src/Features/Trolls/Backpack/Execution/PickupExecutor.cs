// PickupExecutor.cs - D-173 (Architecture V2, P6 pickup slice): performs a PickupAction on the drop the ...

using System;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Contracts;

namespace SteveTheTroll.Features.Trolls.Backpack.Execution;

/// <summary>
///     D-173 (Architecture V2, P6 pickup slice): performs a PickupAction on the drop the adapter is working on. The
///     delegates are bound once by BackpackPickup to its own methods (they act on its current drop: no closure per
///     item). Ownership of the TROLL is checked here, at the execution boundary. Game-free, unit-tested.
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
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"PickupExecutor.PickupExecutor(requestOwnership={requestOwnership}, take={take})");
        }

        _requestOwnership = requestOwnership;
        _take = take;
    }

    /// Expected outcome: Success(Take) when the item went in, Rejected(NoRoom) when no chest had room (the caller stops
    /// for this troll), Success(RequestOwnership) when asked, Ignored for Skip, Rejected(NotOwner) when this client
    /// does not own the troll (nothing ran).
    internal OperationResponse<PickupAction> Execute(ITrollOwnership troll, PickupAction action)
    {
        if (RuleLog.Due("PickupExecutor.Execute", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PickupExecutor.Execute", RuleLog.StatusSeconds, $"PickupExecutor.Execute(troll={troll}, action={action})");
        }

        if (action == PickupAction.Skip)
        {
            var ignored = OperationResponse<PickupAction>.Ignored(Skipped);
            if (RuleLog.Due("PickupExecutor.Execute:40", RuleLog.StatusSeconds))
            {
                RuleLog.Every("PickupExecutor.Execute:40", RuleLog.StatusSeconds,
                    $"PickupExecutor.Execute: returns {ignored}");
            }

            return ignored;
        }

        if (troll == null || !troll.IsOwner)
        {
            var rejected = OperationResponse<PickupAction>.Rejected(NotOwner);
            if (RuleLog.Due("PickupExecutor.Execute:45", RuleLog.StatusSeconds))
            {
                RuleLog.Every("PickupExecutor.Execute:45", RuleLog.StatusSeconds,
                    $"PickupExecutor.Execute: returns {rejected}");
            }

            return rejected;
        }

        if (action == PickupAction.RequestOwnership)
        {
            if (_requestOwnership != null)
            {
                _requestOwnership();
            }

            var success = OperationResponse<PickupAction>.Success(action);
            if (RuleLog.Due("PickupExecutor.Execute:55", RuleLog.StatusSeconds))
            {
                RuleLog.Every("PickupExecutor.Execute:55", RuleLog.StatusSeconds,
                    $"PickupExecutor.Execute: returns {success}");
            }

            return success;
        }

        bool taken = _take != null && _take();
        return taken
            ? OperationResponse<PickupAction>.Success(action)
            : OperationResponse<PickupAction>.Rejected(NoRoom);
    }
}
