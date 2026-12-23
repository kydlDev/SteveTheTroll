// DepotSpread.cs - One depot chest as the spread rule sees it (read by TrollDepot.Room). Readonly struct, ...

using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Backpack.Domain;

/// <summary>One depot chest as the spread rule sees it (read by TrollDepot.Room). Readonly struct, game-free.</summary>
internal readonly record struct DepotRoom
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

        int group = chests != null ? FirstGroup(chests) : -1;
        int best = group >= 0 ? FewestStacks(chests, group) : -1;
        int pick = best;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"DepotSpread.Pick: returns {pick} (group {group}, " +
                $"chests {(chests != null ? chests.Count : 0)})");
        }

        return pick;
    }

    /// The structure (group) of the first chest that can take the stack. Expected outcome: -1 when none can.
    private static int FirstGroup(IList<DepotRoom> chests)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"DepotSpread.FirstGroup(chests={chests.Count})");
        }

        int group = -1;
        for (int i = 0; group < 0 && i < chests.Count; i++)
        {
            if (chests[i].CanAdd)
            {
                group = chests[i].Group;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"DepotSpread.FirstGroup: returns {group}");
        }

        return group;
    }

    /// Of the chests of `group` that can take the stack, the index of the one with the fewest stacks (the first of
    /// equals). Expected outcome: -1 when none can.
    private static int FewestStacks(IList<DepotRoom> chests, int group)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"DepotSpread.FewestStacks(chests={chests.Count}, group={group})");
        }

        int best = -1;
        for (int i = 0; i < chests.Count; i++)
        {
            if (chests[i].CanAdd && chests[i].Group == group && (best < 0 || chests[i].Used < chests[best].Used))
            {
                best = i;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"DepotSpread.FewestStacks: returns {best}");
        }

        return best;
    }
}
