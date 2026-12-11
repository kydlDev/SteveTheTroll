using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Backpack.Domain;

/// <summary>One depot chest as the spread rule sees it (read by TrollDepot.Room). Readonly struct, game-free.</summary>
internal readonly struct DepotRoom
{
    /// The chest is not open and takes the stack.
    internal bool CanAdd { get; }

    /// Stacks already in it.
    internal int Used { get; }

    /// The depot structure (frame) the chest belongs to: chests of one frame share a group number.
    internal int Group { get; }

    internal DepotRoom(bool canAdd, int used, int group)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"DepotRoom.DepotRoom(canAdd={canAdd}, used={used}, group={group})");
        }

        CanAdd = canAdd;
        Used = used;
        Group = group;
    }
}

/// <summary>
///     User 2026-12-11 (a depot has 4 chests; a troll must unload across all 4, not fill one chest while three stay
///     empty): the unload goes to the NEAREST depot structure that has a chest with room, and inside that structure to
///     the chest with the fewest stacks. Game-free, unit-tested.
/// </summary>
internal static class DepotSpread
{
    /// `chests` are nearest first. Expected outcome: the index of the chosen chest; the first usable chest decides the
    /// structure, and of the usable chests of that structure the one with the fewest stacks wins (the first of equals);
    /// -1 when no chest can take the stack or the list is missing.
    internal static int Pick(IList<DepotRoom> chests)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"DepotSpread.Pick(chests={chests})");
        }

        int group = -1, best = -1;
        if (chests != null)
        {
            for (int i = 0; i < chests.Count; i++)
            {
                if (!chests[i].CanAdd)
                {
                    continue;
                }

                if (group < 0)
                {
                    group = chests[i].Group;
                }

                if (chests[i].Group == group && (best < 0 || chests[i].Used < chests[best].Used))
                {
                    best = i;
                }
            }
        }

        {
            int pick = best;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose(
                    $"DepotSpread.Pick: returns {pick} (group {group}, " +
                    $"chests {(chests != null ? chests.Count : 0)})");
            }

            return pick;
        }
    }
}
