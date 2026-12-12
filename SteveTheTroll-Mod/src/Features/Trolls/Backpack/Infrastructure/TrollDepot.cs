using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Application;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>
///     D-064 (user spec): a troll with a FULL backpack that reaches its owner's bed empties it into the owner's troll
///     depots near the bed. No depot with room -> a new one is built: on top of the latest stack while it is under 5
///     high, else a new stack at a spot that is near the bed (15 .. 50 m, D-097), not inside a house (nothing built
///     above it), free (no pieces / rocks in the footprint), on ground that is level or that the game's level op
///     flattens first (up to 2.5 m uneven, D-095), and that the troll can walk to within 10 m of (the game's
///     pathfinding for the troll; it unloads from 5 - 10 m away, D-106). Depot chests are the game's reinforced chests
///     marked stt_depot: they need no support (stacks never crumble) and cannot be removed for their materials.
/// </summary>
internal static partial class TrollDepot
{
    internal const string FlagKey = "stt_depot", OwnerKey = "stt_depot_owner";

    // MaxSlope: ground this even is used as is; MaxSlopeLevelled: what the level op (DepotGround) flattens first;
    // MaxSlopeAsIs: the old limit (depot on the highest point) when the game has no level op. Reach: the troll's path
    // must end this close to a new depot (D-106: it unloads from up to 10 m away)
    internal const float RingStep = 2f,
        Reach = 10f,
        MaxSlope = 0.15f,
        MaxSlopeLevelled = 2.5f,
        MaxSlopeRelaxed = 5f,
        MaxSlopeAsIs = 1f,
        ColumnMatch = 0.5f,
        StructureRadius = 2.6f;

    internal const int Angles = 16;
    private const int MaxNewDepots = 6;
    private const float ChestSlack = 1.5f;

    private const float BusyRadius = 10f;

    // D-149 (review: two trolls could pick the same chest before either is within BusyRadius): a troll that gets a
    // chest from Plan reserves it for ReserveSeconds (a stuck / dead / given-up troll frees it by time); Unload frees
    // the troll's reservations.
    private const float ReserveSeconds = 90f;

    private const float HubAnchorMetres = 1f;

    private static readonly AccessTools.FieldRef<ZNetScene, Dictionary<ZDO, ZNetView>> Instances =
        AccessTools.FieldRefAccess<ZNetScene, Dictionary<ZDO, ZNetView>>("m_instances");

    private static readonly List<Container> PlanChests = new();
    private static readonly List<DepotCandidate> PlanFacts = new();
    private static readonly UnloadPipeline Unloads = new();
    private static readonly Dictionary<int, KeyValuePair<int, float>> Reserved = new();

    private static readonly Dictionary<int, Container> Retry = new();
    private static float _nextRetry;
    private static readonly Dictionary<int, KeyValuePair<Container, float>> WaitingSince = new();

    /// D-095 / D-097 (user: "15(minimum) - 50m(maximum) from the bed"): new depot stacks stand this far from the bed,
    /// and a full troll unloads once within MaxFromBed (Tunables TrollBackpack DepotMinFromBed / DepotMaxFromBed).
    internal static float MinFromBed => ModSettings.DepotMinFromBed.Value;

    internal static float MaxFromBed => Mathf.Max(ModSettings.DepotMaxFromBed.Value, MinFromBed + RingStep);

    private static float SearchRadius =>
        MaxFromBed + 15f +
        // depot chests are found up to here (D-225: the ring of a hub lies OuterRadius further out)
        HubData.OuterRadius;

    /// D-225 (user 2026-11-10: the depot ring counts from the hub's outer edge too): how far the thing the depots stand
    /// around reaches from its own middle - a Troll Hub's outer radius when a hub stands at `anchor`, 0 for the bed.
    /// Expected outcome: HubData.OuterRadius or 0.
    internal static float AnchorOuter(Vector3 anchor)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.AnchorOuter", 2d))
        {
            ModLog.Every("TrollDepot.AnchorOuter", 2d, $"TrollDepot.AnchorOuter(anchor={anchor})");
        }

        foreach (HubInfo h in HubRegistry.All())
        {
            if (Flat(h.Pos - anchor) < HubAnchorMetres)
            {
                {
                    float outerRadius = HubData.OuterRadius;
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.AnchorOuter:100", 2d))
                    {
                        ModLog.Every("TrollDepot.AnchorOuter:86", 2d,
                            $"TrollDepot.AnchorOuter: returns {outerRadius} (line 100)");
                    }

                    return outerRadius;
                }
            }
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.AnchorOuter:112", 2d))
            {
                ModLog.Every("TrollDepot.AnchorOuter:90", 2d,
                    $"TrollDepot.AnchorOuter: returns 0f (line 112) - inputs (anchor={anchor})");
            }

            return 0f;
        }
    }

    /// The inner edge of the depot ring around `anchor`, metres from its MIDDLE (bed: MinFromBed; hub: MinFromBed + its
    /// outer radius).
    internal static float MinFrom(Vector3 anchor)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollDepot.MinFrom", 2d, $"TrollDepot.MinFrom(anchor={anchor})");
        }

        {
            float fromEdge = DepotRules.FromEdge(MinFromBed, AnchorOuter(anchor));
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollDepot.MinFrom:132", 2d, $"TrollDepot.MinFrom: returns {fromEdge} (line 132)");
            }

            return fromEdge;
        }
    }

    /// The outer edge of the depot ring around `anchor`, metres from its MIDDLE.
    internal static float MaxFrom(Vector3 anchor)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollDepot.MaxFrom", 2d, $"TrollDepot.MaxFrom(anchor={anchor})");
        }

        {
            float fromEdge = DepotRules.FromEdge(MaxFromBed, AnchorOuter(anchor));
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollDepot.MaxFrom:151", 2d, $"TrollDepot.MaxFrom: returns {fromEdge} (line 151)");
            }

            return fromEdge;
        }
    }

    internal static IEnumerable<ZNetView> Near(Vector3 at, string prefab)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Near", 2d))
        {
            ModLog.Every("TrollDepot.Near", 2d, $"TrollDepot.Near(at={at}, prefab={prefab})");
        }

        ZNetScene scene = ZNetScene.instance;
        Dictionary<ZDO, ZNetView> all = scene != null ? Instances(scene) : null;
        if (all == null)
        {
            yield break;
        }

        // T-217 O4 / O5: the prefab and the distance are read from the ZDO first (plain fields); only objects of that
        // prefab near the place are touched in the engine. Before, every networked object of the scene (13,000 ..
        // 29,000) paid for a Unity null check, transform.position and a prefab-name string per call
        float r2 = SearchRadius * SearchRadius, coarse2 = (SearchRadius + 4f) * (SearchRadius + 4f);
        int hash = prefab.GetStableHashCode();
        foreach (KeyValuePair<ZDO, ZNetView> kv in all)
        {
            if (kv.Key.GetPrefab() != hash || (kv.Key.GetPosition() - at).sqrMagnitude > coarse2)
            {
                continue;
            }

            ZNetView v = kv.Value;
            if (v == null || !v.IsValid() || (v.transform.position - at).sqrMagnitude > r2)
            {
                continue;
            }

            yield return v;
        }
    }

    private static List<Container> Chests(Vector3 bed, long owner)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Chests", 2d))
        {
            ModLog.Every("TrollDepot.Chests", 2d, $"TrollDepot.Chests(bed={bed}, owner={owner})");
        }

        var list = new List<Container>();
        // D-225: new depots of a hub stand 15 .. 50 m from its OUTER edge. Chests that already stand nearer (built
        // while the ring counted from the hub's middle, down to MinFromBed from the middle) are still unloaded into - a
        // player's filled depots must not go out of use with an update; only the far edge moves out
        float ringMax = MaxFrom(bed);
        foreach (ZNetView v in Near(bed, DepotData.ChestPrefab))
        {
            ZDO z = v.GetZDO();
            if (!z.GetBool(FlagKey) || z.GetLong(OwnerKey) != owner)
            {
                continue;
            }

            // D-104 (user: "sure"): depots outside the 15 .. 50 m ring (older ones next to the house) are not used any
            // more (a chest sits up to ~1.2 m from its frame's centre: a little slack on both edges)
            if (!DepotRules.InRing(Flat(v.transform.position - bed), MinFromBed - ChestSlack, ringMax + ChestSlack))
            {
                continue;
            }

            Container c = v.GetComponent<Container>();
            if (c != null)
            {
                list.Add(c);
            }
        }

        {
            List<Container> chestsResult = list;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Chests:232", 2d))
            {
                ModLog.Every("TrollDepot.Chests:232", 2d, $"TrollDepot.Chests: returns {chestsResult} (line 232)");
            }

            return chestsResult;
        }
    }

    /// Where the troll walks to unload. Expected outcome: true with a target (a depot chest with room, or a depot built
    /// now).
    internal static bool Plan(Character troll, Vector3 bed, long owner, out Vector3 target)
    {
        // D-173 (Architecture V2, P6): this reads the chests, DepotPlanner chooses (nearest with room, nobody else at /
        // walking to it - D-107 / D-149)
        target = bed;
        int unreachable = GatherFacts(troll, bed, owner);
        DepotPlan plan = DepotPlanner.Choose(PlanFacts);
        bool found = !plan.BuildNew;
        if (found)
        {
            target = Take(troll, plan, unreachable);
        }
        else
        {
            PlanChests.Clear();
            if (plan.Skipped > 0)
            {
                ModLog.Info("TrollDepot: " + TrollTaming.Tag(troll) + " - every depot with room has another troll at it (" +
                            plan.Skipped + " chest(s)) - a new stack");
            }

            found = TrollDepotBuild.Build(troll, bed, owner, out target, plan.AvoidBusy);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Plan:268", 2d))
        {
            ModLog.Every("TrollDepot.Plan:0", 2d,
                $"TrollDepot.Plan: returns {found} (line 268) - inputs (troll={troll}, bed={bed}, owner={owner})");
        }

        return found;
    }

    // Reads the depot chests into PlanChests / PlanFacts. Expected outcome: how many chests with room have no path for
    // the troll.
    private static int GatherFacts(Character troll, Vector3 bed, long owner)
    {
        PlanChests.Clear();
        PlanFacts.Clear();
        int unreachable = 0;
        foreach (Container c in Chests(bed, owner))
        {
            PlanChests.Add(c);
            bool room = c.GetInventory().HaveEmptySlot();
            bool crowded = room && Busy(c.transform.position, troll);
            bool reserved = room && ReservedByOther(c, troll);
            // #30: only a chest the troll could actually walk to is asked about (the path search is the expensive part)
            bool reachable = !room || crowded || reserved || DepotSpots.CanReach(troll, c.transform.position);
            if (!reachable)
            {
                unreachable++;
            }

            PlanFacts.Add(new DepotCandidate(room, crowded, reserved,
                Vector3.Distance(c.transform.position, troll.transform.position), reachable));
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.GatherFacts:300", 2d))
        {
            ModLog.Every("TrollDepot.GatherFacts:300", 2d, $"TrollDepot.GatherFacts: returns {unreachable} (line 300)");
        }

        return unreachable;
    }

    // The troll unloads at the chosen chest: reserves it and says so. Expected outcome: the chest's position.
    private static Vector3 Take(Character troll, DepotPlan plan, int unreachable)
    {
        Container chosen = PlanChests[plan.Chosen];
        float best = PlanFacts[plan.Chosen].Distance;
        bool chosenReachable = PlanFacts[plan.Chosen].Reachable;
        int busy = plan.Skipped;
        Vector3 at = chosen.transform.position;
        Reserve(chosen, troll);
        PlanChests.Clear();
        string noPathText = chosenReachable ? "" : " - this one has none either, walking there anyway";
        ModLog.Info($"TrollDepot: {TrollTaming.Tag(troll)} unloads at the depot chest {best:F1} m away" +
                    (busy > 0 ? $" ({busy} chest(s) skipped: another troll there)" : "") +
                    (unreachable > 0
                        ? $" ({unreachable} chest(s) with room have no path for the " +
                          $"troll{noPathText})"
                        : ""));
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Take:325", 2d))
        {
            ModLog.Every("TrollDepot.Take:325", 2d, $"TrollDepot.Take: returns {at} (line 325)");
        }

        return at;
    }

    /// D-107: another tamed troll stands within BusyRadius of the point (flat). Expected outcome: false when only `me`
    /// is there.
    internal static bool Busy(Vector3 at, Character me)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Busy", 2d))
        {
            ModLog.Every("TrollDepot.Busy", 2d, $"TrollDepot.Busy(at={at}, me={me})");
        }

        foreach (Character c in Character.GetAllCharacters())
        {
            if (c == null || c == me || c.IsDead() || !c.IsTamed() || !TrollTaming.IsTroll(c))
            {
                continue;
            }

            if (DepotRules.Crowded(Flat(c.transform.position - at), BusyRadius))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Busy:353", 2d))
                    {
                        ModLog.Every("TrollDepot.Busy:225", 2d,
                            $"TrollDepot.Busy: returns true (line 353) - inputs (at={at}, me={me})");
                    }

                    return true;
                }
            }
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Busy:365", 2d))
            {
                ModLog.Every("TrollDepot.Busy:229", 2d,
                    $"TrollDepot.Busy: returns false (line 365) - inputs (at={at}, me={me})");
            }

            return false;
        }
    }

    private static bool ReservedByOther(Container c, Character me)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.ReservedByOther", 2d))
        {
            ModLog.Every("TrollDepot.ReservedByOther", 2d, $"TrollDepot.ReservedByOther(c={c}, me={me})");
        }

        KeyValuePair<int, float> r;
        return Reserved.TryGetValue(c.GetInstanceID(), out r) &&
               DepotRules.ReservedByOther(r.Key, r.Value, me.GetInstanceID(), Time.time, ReserveSeconds);
    }

    private static void Reserve(Container c, Character me)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Reserve", 2d))
        {
            ModLog.Every("TrollDepot.Reserve", 2d, $"TrollDepot.Reserve(c={c}, me={me})");
        }

        if (Reserved.Count > 100)
        {
            Reserved.Clear();
        }

        Reserved[c.GetInstanceID()] = new KeyValuePair<int, float>(me.GetInstanceID(), Time.time);
    }

    /// D-160 (test hooks): reserves a chest for a troll that does not exist, as a troll on its way would.
    internal static void ReserveForTest(Container c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.ReserveForTest", 2d))
        {
            ModLog.Every("TrollDepot.ReserveForTest", 2d, $"TrollDepot.ReserveForTest(c={c})");
        }

        Reserved[c.GetInstanceID()] = new KeyValuePair<int, float>(-424242, Time.time);
    }

    private static void Release(Character me)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Release", 2d))
        {
            ModLog.Every("TrollDepot.Release", 2d, $"TrollDepot.Release(me={me})");
        }

        int id = me.GetInstanceID();
        var mine = new List<int>();
        foreach (KeyValuePair<int, KeyValuePair<int, float>> kv in Reserved)
        {
            if (kv.Value.Key == id)
            {
                mine.Add(kv.Key);
            }
        }

        foreach (int k in mine)
        {
            Reserved.Remove(k);
        }
    }

    /// Moves everything from the troll's backpack into the owner's depot chests near the bed, building more depots when
    /// needed. Expected outcome: the number of stacks moved; `left` = stacks that found no room.
    internal static int Unload(Character troll, Vector3 bed, long owner, out int left)
    {
        ZDO zdo = TrollTaming.Zdo(troll);
        ZNetView view = troll != null ? troll.GetComponent<ZNetView>() : null;
        bool trollOwner = view != null && view.IsValid() && view.IsOwner();
        left = 0;
        // D-173 (Architecture V2, P6): UnloadPipeline decides per stack (owner / data checks, then Put / BuildDepot /
        // Leave); this class reads and moves the items
        OperationResponse<UnloadStep> gate =
            Unloads.Evaluate(new UnloadInput(trollOwner, zdo != null, true, 0, MaxNewDepots));
        int moved = 0;
        if (gate.IsSuccess)
        {
            moved = MoveAll(troll, bed, owner, zdo, trollOwner, out left);
        }
        else
        {
            ModLog.Info("TrollDepot: " + TrollTaming.Tag(troll) + " unload not done - " + gate.Reason);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Unload:457", 2d))
        {
            ModLog.Every("TrollDepot.Unload:457", 2d, $"TrollDepot.Unload: returns {moved} (line 457) - left {left}");
        }

        return moved;
    }

    // What one unload works on: the troll, its bed and owner, and the depot chests in reach (found again after a depot was
    // built).
    private sealed class UnloadState
    {
        public Character Troll;
        public Vector3 Bed, From;
        public long Owner;
        public bool TrollOwner;
        public List<Container> InReach;
        public int Built;
    }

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
            Troll = troll, Bed = bed, Owner = owner, TrollOwner = trollOwner, From = troll.transform.position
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
                    tookMs.ToString("F1") + " ms");
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.MoveAll:518", 2d))
        {
            ModLog.Every("TrollDepot.MoveAll:518", 2d, $"TrollDepot.MoveAll: returns {moved} (line 518) - left {left}");
        }

        return moved;
    }

    // What to do with one stack: Put (into `into`), Leave it, or - while the pipeline says BuildDepot - build a depot
    // first. Expected outcome: Put or Leave.
    private static UnloadStep Settle(UnloadState s, ItemDrop.ItemData item, out Container into)
    {
        into = Room(s.InReach, item);
        UnloadStep step = Unloads.Evaluate(new UnloadInput(s.TrollOwner, true, into != null, s.Built, MaxNewDepots)).Value;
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Settle:547", 2d))
        {
            ModLog.Every("TrollDepot.Settle:547", 2d, $"TrollDepot.Settle: returns {step} (line 547) - built {s.Built}");
        }

        return step;
    }

    // A depot chest that takes the whole stack, nearest to the troll first (D-107: the stack it walked to), this client
    // takes ownership of it when nobody has it open.
    private static List<Container> SortedChests(Vector3 bed, long owner, Vector3 from)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.SortedChests", 2d))
        {
            ModLog.Every("TrollDepot.SortedChests", 2d,
                $"TrollDepot.SortedChests(bed={bed}, owner={owner}, from={from})");
        }

        List<Container> list = Chests(bed, owner);
        list.Sort((a, b) =>
            (a.transform.position - from).sqrMagnitude.CompareTo((b.transform.position - from).sqrMagnitude));
        {
            List<Container> sortedChests = list;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.SortedChests:571", 2d))
            {
                ModLog.Every("TrollDepot.SortedChests:352", 2d,
                    $"TrollDepot.SortedChests: returns {sortedChests} (line 571)");
            }

            return sortedChests;
        }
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Room:ret", 2d))
        {
            ModLog.Every("TrollDepot.Room:ret", 2d,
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.RoomOf:611", 2d))
        {
            ModLog.Every("TrollDepot.RoomOf:611", 2d, $"TrollDepot.RoomOf: returns {room} (line 611) - inputs (c={c}, index={index})");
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
            if (Mathf.Abs(d.y) <= 0.5f && Flat(d) <= StructureRadius)
            {
                group = g;
            }
        }

        if (group < 0)
        {
            anchors.Add(index);
            group = anchors.Count - 1;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.GroupOf:639", 2d))
        {
            ModLog.Every("TrollDepot.GroupOf:639", 2d, $"TrollDepot.GroupOf: returns {group} (line 639) - inputs (c={c}, index={index})");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.TakeRoom:678", 2d))
        {
            ModLog.Every("TrollDepot.TakeRoom:678", 2d, $"TrollDepot.TakeRoom: returns {taken} (line 678) - {rooms.Count} room(s)");
        }

        return taken;
    }
}
