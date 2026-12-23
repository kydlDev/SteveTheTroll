// TrollDepot.cs - D-064 (user spec): a troll with a FULL backpack that reaches its owner's bed empties ...

using System.Collections.Generic;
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
    private const int NobodysId = 424242;
    private const int MostReserved = 100;
    private const float BeyondMetres = 15f;

    internal const string FlagKey = "stt_depot";
    internal const string OwnerKey = "stt_depot_owner";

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
        MaxFromBed + BeyondMetres +
        // depot chests are found up to here (D-225: the ring of a hub lies OuterRadius further out)
        HubData.OuterRadius;

    /// D-225 (user 2026-11-10: the depot ring counts from the hub's outer edge too): how far the thing the depots stand
    /// around reaches from its own middle - a Troll Hub's outer radius when a hub stands at `anchor`, 0 for the bed.
    /// Expected outcome: HubData.OuterRadius or 0.
    internal static float AnchorOuter(Vector3 anchor)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.AnchorOuter", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.AnchorOuter", RuleLog.StatusSeconds, $"TrollDepot.AnchorOuter(anchor={anchor})");
        }

        foreach (HubInfo h in HubRegistry.All())
        {
            if (Flat(h.Pos - anchor) < HubAnchorMetres)
            {
                const float outerRadius = HubData.OuterRadius;
                if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.AnchorOuter:100", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("TrollDepot.AnchorOuter:100", RuleLog.StatusSeconds,
                        $"TrollDepot.AnchorOuter: returns {outerRadius}");
                }

                return outerRadius;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.AnchorOuter:112", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.AnchorOuter:112", RuleLog.StatusSeconds,
                $"TrollDepot.AnchorOuter: returns 0f - inputs (anchor={anchor})");
        }

        return 0f;
    }

    /// The inner edge of the depot ring around `anchor`, metres from its MIDDLE (bed: MinFromBed; hub: MinFromBed + its
    /// outer radius).
    internal static float MinFrom(Vector3 anchor)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollDepot.MinFrom", RuleLog.StatusSeconds, $"TrollDepot.MinFrom(anchor={anchor})");
        }

        float fromEdge = DepotRules.FromEdge(MinFromBed, AnchorOuter(anchor));
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollDepot.MinFrom:132", RuleLog.StatusSeconds, $"TrollDepot.MinFrom: returns {fromEdge}");
        }

        return fromEdge;
    }

    /// The outer edge of the depot ring around `anchor`, metres from its MIDDLE.
    internal static float MaxFrom(Vector3 anchor)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollDepot.MaxFrom", RuleLog.StatusSeconds, $"TrollDepot.MaxFrom(anchor={anchor})");
        }

        float fromEdge = DepotRules.FromEdge(MaxFromBed, AnchorOuter(anchor));
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollDepot.MaxFrom:151", RuleLog.StatusSeconds, $"TrollDepot.MaxFrom: returns {fromEdge}");
        }

        return fromEdge;
    }

    internal static IEnumerable<ZNetView> Near(Vector3 at, string prefab)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Near", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Near", RuleLog.StatusSeconds, $"TrollDepot.Near(at={at}, prefab={prefab})");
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
        float r2 = SearchRadius * SearchRadius;
        float coarse2 = (SearchRadius + 4f) * (SearchRadius + 4f);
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
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Chests", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Chests", RuleLog.StatusSeconds, $"TrollDepot.Chests(bed={bed}, owner={owner})");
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

        List<Container> chestsResult = list;
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Chests:232", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Chests:232", RuleLog.StatusSeconds, $"TrollDepot.Chests: returns {chestsResult}");
        }

        return chestsResult;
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
                ModLog.Info("TrollDepot: " + TrollTaming.Tag(troll) +
                            " - every depot with room has another troll at it (" +
                            plan.Skipped + " chest(s)) - a new stack");
            }

            found = TrollDepotBuild.Build(troll, bed, owner, out target, plan.AvoidBusy);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Plan:268", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Plan:268", RuleLog.StatusSeconds,
                $"TrollDepot.Plan: returns {found} - inputs (troll={troll}, bed={bed}, owner={owner})");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.GatherFacts:300", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.GatherFacts:300", RuleLog.StatusSeconds, $"TrollDepot.GatherFacts: returns {unreachable}");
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
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Take:325", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Take:325", RuleLog.StatusSeconds, $"TrollDepot.Take: returns {at}");
        }

        return at;
    }

    /// D-107: another tamed troll stands within BusyRadius of the point (flat). Expected outcome: false when only `me`
    /// is there.
    internal static bool Busy(Vector3 at, Character me)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Busy", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Busy", RuleLog.StatusSeconds, $"TrollDepot.Busy(at={at}, me={me})");
        }

        foreach (Character c in Character.GetAllCharacters())
        {
            if (c == null || c == me || c.IsDead() || !c.IsTamed() || !TrollTaming.IsTroll(c))
            {
                continue;
            }

            if (DepotRules.Crowded(Flat(c.transform.position - at), BusyRadius))
            {
                if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Busy:353", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("TrollDepot.Busy:353", RuleLog.StatusSeconds,
                        $"TrollDepot.Busy: returns true - inputs (at={at}, me={me})");
                }

                return true;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Busy:365", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Busy:365", RuleLog.StatusSeconds,
                $"TrollDepot.Busy: returns false - inputs (at={at}, me={me})");
        }

        return false;
    }

    private static bool ReservedByOther(Container c, Character me)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.ReservedByOther", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.ReservedByOther", RuleLog.StatusSeconds, $"TrollDepot.ReservedByOther(c={c}, me={me})");
        }

        KeyValuePair<int, float> r;
        return Reserved.TryGetValue(c.GetInstanceID(), out r) &&
               DepotRules.ReservedByOther(r.Key, r.Value, me.GetInstanceID(), Time.time, ReserveSeconds);
    }

    private static void Reserve(Container c, Character me)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Reserve", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Reserve", RuleLog.StatusSeconds, $"TrollDepot.Reserve(c={c}, me={me})");
        }

        if (Reserved.Count > MostReserved)
        {
            Reserved.Clear();
        }

        Reserved[c.GetInstanceID()] = new KeyValuePair<int, float>(me.GetInstanceID(), Time.time);
    }

    /// D-160 (test hooks): reserves a chest for a troll that does not exist, as a troll on its way would.
    internal static void ReserveForTest(Container c)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.ReserveForTest", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.ReserveForTest", RuleLog.StatusSeconds, $"TrollDepot.ReserveForTest(c={c})");
        }

        Reserved[c.GetInstanceID()] = new KeyValuePair<int, float>(-NobodysId, Time.time);
    }

    private static void Release(Character me)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Release", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Release", RuleLog.StatusSeconds, $"TrollDepot.Release(me={me})");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Unload:457", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Unload:457", RuleLog.StatusSeconds, $"TrollDepot.Unload: returns {moved} - left {left}");
        }

        return moved;
    }

    // What one unload works on: the troll, its bed and owner, and the depot chests in reach (found again after a depot
    // was built).
    private sealed class UnloadState
    {
        internal Vector3 Bed;
        internal Vector3 From;
        internal int Built;
        internal List<Container> InReach;
        internal long Owner;
        internal Character Troll;
        internal bool TrollOwner;
    }
}
