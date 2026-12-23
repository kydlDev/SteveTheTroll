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
    internal const float ReserveSeconds = 90f;

    private static readonly List<Container> PlanChests = new();
    private static readonly List<DepotCandidate> PlanFacts = new();
    private static readonly UnloadPipeline Unloads = new();
    internal static readonly Dictionary<int, KeyValuePair<int, float>> Reserved = new();

    private static readonly Dictionary<int, Container> Retry = new();
    private static float _nextRetry;
    private static readonly Dictionary<int, KeyValuePair<Container, float>> WaitingSince = new();

    /// D-095 / D-097 (user: "15(minimum) - 50m(maximum) from the bed"): new depot stacks stand this far from the bed,
    /// and a full troll unloads once within MaxFromBed (Tunables TrollBackpack DepotMinFromBed / DepotMaxFromBed).
    internal static float MinFromBed => ModSettings.DepotMinFromBed.Value;

    internal static float MaxFromBed => Mathf.Max(ModSettings.DepotMaxFromBed.Value, MinFromBed + RingStep);

    private static List<Container> Chests(Vector3 bed, long owner)
    {
        if (RuleLog.Due("TrollDepot.Chests", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Chests", RuleLog.StatusSeconds, $"TrollDepot.Chests(bed={bed}, owner={owner})");
        }

        var list = new List<Container>();
        // D-225: new depots of a hub stand 15 .. 50 m from its OUTER edge. Chests that already stand nearer (built
        // while the ring counted from the hub's middle, down to MinFromBed from the middle) are still unloaded into - a
        // player's filled depots must not go out of use with an update; only the far edge moves out
        float ringMax = DepotRing.MaxFrom(bed);
        foreach (ZNetView v in DepotFrames.Near(bed, DepotData.ChestPrefab))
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
        if (RuleLog.Due("TrollDepot.Chests:232", RuleLog.StatusSeconds))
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

        if (RuleLog.Due("TrollDepot.Plan:268", RuleLog.StatusSeconds))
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
            bool reserved = room && DepotReservations.ReservedByOther(c, troll);
            // #30: only a chest the troll could actually walk to is asked about (the path search is the expensive part)
            bool reachable = !room || crowded || reserved || DepotSpots.CanReach(troll, c.transform.position);
            if (!reachable)
            {
                unreachable++;
            }

            PlanFacts.Add(new DepotCandidate(room, crowded, reserved,
                Vector3.Distance(c.transform.position, troll.transform.position), reachable));
        }

        if (RuleLog.Due("TrollDepot.GatherFacts:300", RuleLog.StatusSeconds))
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
        DepotReservations.Reserve(chosen, troll);
        PlanChests.Clear();
        string noPathText = chosenReachable ? "" : " - this one has none either, walking there anyway";
        ModLog.Info($"TrollDepot: {TrollTaming.Tag(troll)} unloads at the depot chest {best:F1} m away" +
                    (busy > 0 ? $" ({busy} chest(s) skipped: another troll there)" : "") +
                    (unreachable > 0
                        ? $" ({unreachable} chest(s) with room have no path for the " +
                          $"troll{noPathText})"
                        : ""));
        if (RuleLog.Due("TrollDepot.Take:325", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Take:325", RuleLog.StatusSeconds, $"TrollDepot.Take: returns {at}");
        }

        return at;
    }

    /// D-107: another tamed troll stands within BusyRadius of the point (flat). Expected outcome: false when only `me`
    /// is there.
    internal static bool Busy(Vector3 at, Character me)
    {
        if (RuleLog.Due("TrollDepot.Busy", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Busy", RuleLog.StatusSeconds, $"TrollDepot.Busy(at={at}, me={me})");
        }

        foreach (Character c in Character.GetAllCharacters())
        {
            if (c == me || !TrollIs.Tamed(c))
            {
                continue;
            }

            if (DepotRules.Crowded(Flat(c.transform.position - at), BusyRadius))
            {
                if (RuleLog.Due("TrollDepot.Busy:353", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("TrollDepot.Busy:353", RuleLog.StatusSeconds,
                        $"TrollDepot.Busy: returns true - inputs (at={at}, me={me})");
                }

                return true;
            }
        }

        if (RuleLog.Due("TrollDepot.Busy:365", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Busy:365", RuleLog.StatusSeconds,
                $"TrollDepot.Busy: returns false - inputs (at={at}, me={me})");
        }

        return false;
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

        if (RuleLog.Due("TrollDepot.Unload:457", RuleLog.StatusSeconds))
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
