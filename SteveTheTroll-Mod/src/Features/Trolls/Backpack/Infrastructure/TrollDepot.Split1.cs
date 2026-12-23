// TrollDepot.Split1.cs - Size split of TrollDepot (PROJECT_RULES 7): the members of TrollDepot.cs that did not ...

using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Application;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

// Size split of TrollDepot (PROJECT_RULES 7): the members of TrollDepot.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class TrollDepot
{
    private const float SameLevelMetres = 0.5f;

    // Moves every stack of the backpack into a depot chest (building depots when allowed). Expected outcome: the number
    // of stacks moved; `left` counts the stacks that stayed in the backpack.
    private static int MoveAll(Character troll, Vector3 bed, long owner, ZDO zdo, bool trollOwner, out int left)
    {
        // T-217 O4 (manual test 00:27:45: a 1,538 ms frame 59 ms after "moved 96 stack(s)"; lab full-backpack-unloads
        // 1,594 ms): the depot chests were searched in the whole scene and sorted again for EVERY stack. They are found
        // and sorted once per unload and again only after a depot was built
        long t0 = Stopwatch.GetTimestamp();
        var st = new UnloadState
        {
            Troll = troll,
            Bed = bed,
            Owner = owner,
            TrollOwner = trollOwner,
            From = troll.transform.position
        };
        st.InReach = SortedChests(bed, owner, st.From);
        int moved = 0;
        left = 0;
        for (int i = 0; i < BackpackStore.ChestCount; i++)
        {
            Inventory inv = BackpackStore.Read(zdo, i);
            foreach (ItemDrop.ItemData item in new List<ItemDrop.ItemData>(inv.GetAllItems()))
            {
                Container into;
                if (Settle(st, item, out into) == UnloadStep.Put)
                {
                    into.GetInventory().AddItem(item.Clone());
                    inv.RemoveItem(item);
                    moved++;
                }
                else
                {
                    left++;
                }
            }

            BackpackStore.Write(zdo, i, inv);
        }

        Release(troll);
        double tookMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        ModLog.Info("TrollDepot: " + TrollTaming.Tag(troll) + " moved " + moved + " stack(s) into the depot, " + left +
                    " left, " + st.Built + " depot(s) built, " + st.InReach.Count + " depot chest(s) in reach, took " +
                    tookMs.ToString("F1", CultureInfo.InvariantCulture) + " ms");
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.MoveAll:518", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.MoveAll:518", RuleLog.StatusSeconds, $"TrollDepot.MoveAll: returns {moved} - left {left}");
        }

        return moved;
    }


    // What to do with one stack: Put (into `into`), Leave it, or - while the pipeline says BuildDepot - build a depot
    // first. Expected outcome: Put or Leave.
    private static UnloadStep Settle(UnloadState s, ItemDrop.ItemData item, out Container into)
    {
        into = Room(s.InReach, item);
        UnloadStep step = Unloads.Evaluate(new UnloadInput(s.TrollOwner, true, into != null, s.Built, MaxNewDepots))
            .Value;
        while (step == UnloadStep.BuildDepot)
        {
            Vector3 at;
            if (!TrollDepotBuild.Build(s.Troll, s.Bed, s.Owner, out at))
            {
                step = UnloadStep.Leave;
                break;
            }

            s.Built++;
            s.InReach = SortedChests(s.Bed, s.Owner, s.From);
            into = Room(s.InReach, item);
            step = Unloads.Evaluate(new UnloadInput(s.TrollOwner, true, into != null, s.Built, MaxNewDepots)).Value;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Settle:547", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Settle:547", RuleLog.StatusSeconds,
                $"TrollDepot.Settle: returns {step} - built {s.Built}");
        }

        return step;
    }


    // A depot chest that takes the whole stack, nearest to the troll first (D-107: the stack it walked to), this client
    // takes ownership of it when nobody has it open.
    private static List<Container> SortedChests(Vector3 bed, long owner, Vector3 from)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.SortedChests", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.SortedChests", RuleLog.StatusSeconds,
                $"TrollDepot.SortedChests(bed={bed}, owner={owner}, from={from})");
        }

        List<Container> list = Chests(bed, owner);
        list.Sort((a, b) =>
            (a.transform.position - from).sqrMagnitude.CompareTo((b.transform.position - from).sqrMagnitude));
        List<Container> sortedChests = list;
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.SortedChests:571", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.SortedChests:571", RuleLog.StatusSeconds,
                $"TrollDepot.SortedChests: returns {sortedChests}");
        }

        return sortedChests;
    }


    // `sorted` = SortedChests of this unload (nearest first). User 2026-12-11: the nearest depot STRUCTURE with a chest
    // that takes the item decides, and inside it the chest with the fewest stacks (DepotSpread), so the 4 chests of one
    // depot fill together. Chests of one structure: the same level (0.5 m) and within the frame's length of its first
    // chest.
    internal static Container Room(List<Container> sorted, ItemDrop.ItemData item)
    {
        var rooms = new List<DepotRoom>(sorted.Count);
        var anchors = new List<int>(); // index of the first chest of each structure
        foreach (Container c in sorted)
        {
            rooms.Add(RoomOf(c, sorted, anchors, rooms.Count, item));
        }

        Container taken = TakeRoom(sorted, rooms);
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Room:ret", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Room:ret", RuleLog.StatusSeconds,
                $"TrollDepot.Room: returns {(taken != null ? taken.name : "null")} ({rooms.Count} " +
                $"chests, {anchors.Count} structure(s))");
        }

        return taken;
    }


    // The room of one chest: whether it can take the item (and how full it is) and which structure it belongs to.
    private static DepotRoom RoomOf(Container c, List<Container> sorted, List<int> anchors, int index,
        ItemDrop.ItemData item)
    {
        int group = c != null ? GroupOf(c, sorted, anchors, index) : -1;
        bool can = c != null && !c.IsInUse() && c.GetInventory().CanAddItem(item);
        var room = new DepotRoom(can, can ? c.GetInventory().NrOfItems() : 0, group < 0 ? 0 : group);
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.RoomOf:611", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.RoomOf:611", RuleLog.StatusSeconds,
                $"TrollDepot.RoomOf: returns {room} - inputs (c={c}, index={index})");
        }

        return room;
    }


    // The structure of a chest: the first one within the structure radius (and height) of an earlier anchor, else a new
    // structure with this chest as its anchor.
    private static int GroupOf(Container c, List<Container> sorted, List<int> anchors, int index)
    {
        int group = -1;
        for (int g = 0; g < anchors.Count && group < 0; g++)
        {
            Vector3 d = c.transform.position - sorted[anchors[g]].transform.position;
            if (Mathf.Abs(d.y) <= SameLevelMetres && Flat(d) <= StructureRadius)
            {
                group = g;
            }
        }

        if (group < 0)
        {
            anchors.Add(index);
            group = anchors.Count - 1;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.GroupOf:639", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.GroupOf:639", RuleLog.StatusSeconds,
                $"TrollDepot.GroupOf: returns {group} - inputs (c={c}, index={index})");
        }

        return group;
    }


    // The chest with the most room by DepotSpread that this game owns (or can claim); null when none.
    private static Container TakeRoom(List<Container> sorted, List<DepotRoom> rooms)
    {
        Container taken = null;
        bool noMore = false;
        for (int tries = 0; tries < rooms.Count && taken == null && !noMore; tries++)
        {
            int pick = DepotSpread.Pick(rooms);
            if (pick < 0)
            {
                noMore = true;
            }
            else
            {
                ZNetView v = sorted[pick].GetComponent<ZNetView>();
                if (!v.IsOwner())
                {
                    v.ClaimOwnership();
                }

                if (v.IsOwner())
                {
                    taken = sorted[pick];
                }
                else
                {
                    rooms[pick] = new DepotRoom(false, 0, rooms[pick].Group); // not ours to fill: the next one
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.TakeRoom:678", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.TakeRoom:678", RuleLog.StatusSeconds,
                $"TrollDepot.TakeRoom: returns {taken} - {rooms.Count} room(s)");
        }

        return taken;
    }
}
