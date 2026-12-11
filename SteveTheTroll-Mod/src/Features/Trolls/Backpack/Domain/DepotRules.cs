using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Backpack.Domain;

/// <summary>
///     TEST-043 (user: "why are they that close"): pure placement rules for troll depots (unit-tested). Distances in
///     metres, flat.
/// </summary>
internal static class DepotRules
{
    /// Free space kept around a new depot to any building or other depot (a troll and a player fit through).
    internal const float Gap = 2f;

    /// Smallest distance between two depot stacks, centre to centre (depot 4.6 x 2.6 m + Gap on each side; D-107: 12 m
    /// so a troll unloading 8 - 10 m from one stack rarely makes the next one busy too).
    internal const float StackSpacing = 12f;

    /// D-225 (user 2026-11-10: "Yes depot ring should also count from outer edge"): a ring distance (the 15 m and the
    /// 50 m of the depot ring) counted from the outer edge of what the ring surrounds. `anchorOuterRadius` = how far
    /// that thing reaches from its own middle: 15.5 m for a Troll Hub, 0 for the bed. Expected outcomes: ringMetres +
    /// anchorOuterRadius; a negative radius counts as 0.
    internal static float FromEdge(float ringMetres, float anchorOuterRadius)
    {
        if (RuleLog.Due("DepotRules.FromEdge", 2d))
        {
            RuleLog.Every("DepotRules.FromEdge", 2d,
                $"DepotRules.FromEdge(ringMetres={ringMetres}, anchorOuterRadius={anchorOuterRadius})");
        }

        {
            float fromEdge = ringMetres + (anchorOuterRadius > 0f ? anchorOuterRadius : 0f);
            if (RuleLog.Due("DepotRules.FromEdge:23", 2d))
            {
                RuleLog.Every("DepotRules.FromEdge:23", 2d, $"DepotRules.FromEdge: returns {fromEdge} (line 23)");
            }

            return fromEdge;
        }
    }

    /// The stack stands in the depot ring around the bed (both edges count). Expected outcome: false for a negative
    /// distance.
    internal static bool InRing(float toBed, float min, float max)
    {
        if (RuleLog.Due("DepotRules.InRing", 2d))
        {
            RuleLog.Every("DepotRules.InRing", 2d, $"DepotRules.InRing(toBed={toBed}, min={min}, max={max})");
        }

        {
            bool inRing = toBed >= 0f && toBed >= min && toBed <= max;
            if (RuleLog.Due("DepotRules.InRing:30", 2d))
            {
                RuleLog.Every("DepotRules.InRing:30", 2d, $"DepotRules.InRing: returns {inRing} (line 30)");
            }

            return inRing;
        }
    }

    /// D-107: another troll this close (flat) makes a depot busy - the next troll goes elsewhere. Expected outcome:
    /// true at exactly `radius`.
    internal static bool Crowded(float distance, float radius)
    {
        if (RuleLog.Due("DepotRules.Crowded", 2d))
        {
            RuleLog.Every("DepotRules.Crowded", 2d, $"DepotRules.Crowded(distance={distance}, radius={radius})");
        }

        {
            bool crowded = distance >= 0f && distance <= radius;
            if (RuleLog.Due("DepotRules.Crowded:37", 2d))
            {
                RuleLog.Every("DepotRules.Crowded:37", 2d, $"DepotRules.Crowded: returns {crowded} (line 37)");
            }

            return crowded;
        }
    }

    /// D-149: a depot chest reserved by ANOTHER troll (holder != me, not expired) is not offered. holder 0 = nobody.
    internal static bool ReservedByOther(int holder, float reservedAt, int me, float now, float ttl)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"DepotRules.ReservedByOther(holder={holder}, reservedAt={reservedAt}, me={me}, now={now}, ttl={ttl})");
        }

        {
            bool reservedByOther = holder != 0 && holder != me && now - reservedAt < ttl;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"DepotRules.ReservedByOther: returns {reservedByOther} (line 44)");
            }

            return reservedByOther;
        }
    }

    /// D-155 (user 2026-10-31: troll-built depot structures disappear as soon as they are emptied): the structure goes
    /// when it has chests and ALL of them are empty, nobody has one open, no troll is on its way to one, and no other
    /// structure stands on top of it. Expected outcome: false with no chest found.
    internal static bool Dismantle(int chests, int emptyChests, bool inUse, bool reserved, bool frameAbove)
    {
        if (RuleLog.Due("DepotRules.Dismantle", 2d))
        {
            RuleLog.Every("DepotRules.Dismantle", 2d,
                $"DepotRules.Dismantle(chests={chests}, emptyChests={emptyChests}, inUse={inUse}, " +
                $"reserved={reserved}, frameAbove={frameAbove})");
        }

        {
            bool dismantle = Lifecycle(chests, emptyChests, inUse, reserved, frameAbove) == Verdict.Remove;
            if (RuleLog.Due("DepotRules.Dismantle:52", 2d))
            {
                RuleLog.Every("DepotRules.Dismantle:52", 2d, $"DepotRules.Dismantle: returns {dismantle} (line 52)");
            }

            return dismantle;
        }
    }

    /// D-160: the full lifecycle decision. Keep = something is still inside (or no chest found); Wait = empty but
    /// blocked (window open, troll on its way, frame above) - checked again later (TrollDepot.Tick); Remove = go now.
    internal static Verdict Lifecycle(int chests, int emptyChests, bool inUse, bool reserved, bool frameAbove)
    {
        if (RuleLog.Due("DepotRules.Lifecycle", 2d))
        {
            RuleLog.Every("DepotRules.Lifecycle", 2d,
                $"DepotRules.Lifecycle(chests={chests}, emptyChests={emptyChests}, inUse={inUse}, " +
                $"reserved={reserved}, frameAbove={frameAbove})");
        }

        if (chests <= 0 || emptyChests != chests)
        {
            {
                Verdict keep = Verdict.Keep;
                if (RuleLog.Due("DepotRules.Lifecycle:62", 2d))
                {
                    RuleLog.Every("DepotRules.Lifecycle:62", 2d,
                        $"DepotRules.Lifecycle: returns {keep} (line 62)");
                }

                return keep;
            }
        }

        {
            Verdict lifecycleResult = inUse || reserved || frameAbove ? Verdict.Wait : Verdict.Remove;
            if (RuleLog.Due("DepotRules.Lifecycle:65", 2d))
            {
                RuleLog.Every("DepotRules.Lifecycle:65", 2d,
                    $"DepotRules.Lifecycle: returns {lifecycleResult} (line 65)");
            }

            return lifecycleResult;
        }
    }

    /// Far enough from another stack. Expected outcome: true at exactly `spacing`.
    internal static bool FarEnough(float distance, float spacing)
    {
        if (RuleLog.Due("DepotRules.FarEnough", 2d))
        {
            RuleLog.Every("DepotRules.FarEnough", 2d, $"DepotRules.FarEnough(distance={distance}, spacing={spacing})");
        }

        {
            bool farEnough = distance >= spacing;
            if (RuleLog.Due("DepotRules.FarEnough:72", 2d))
            {
                RuleLog.Every("DepotRules.FarEnough:72", 2d, $"DepotRules.FarEnough: returns {farEnough} (line 72)");
            }

            return farEnough;
        }
    }

    internal enum Verdict
    {
        Keep,
        Wait,
        Remove
    }
}
