// DepotRules.cs - TEST-043 (user: "why are they that close"): pure placement rules for troll depots ...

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
        if (RuleLog.Due("DepotRules.FromEdge", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.FromEdge", RuleLog.StatusSeconds,
                $"DepotRules.FromEdge(ringMetres={ringMetres}, anchorOuterRadius={anchorOuterRadius})");
        }

        float fromEdge = ringMetres + (anchorOuterRadius > 0f ? anchorOuterRadius : 0f);
        if (RuleLog.Due("DepotRules.FromEdge:23", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.FromEdge:23", RuleLog.StatusSeconds, $"DepotRules.FromEdge: returns {fromEdge}");
        }

        return fromEdge;
    }

    /// The stack stands in the depot ring around the bed (both edges count). Expected outcome: false for a negative
    /// distance.
    internal static bool InRing(float toBed, float min, float max)
    {
        if (RuleLog.Due("DepotRules.InRing", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.InRing", RuleLog.StatusSeconds,
                $"DepotRules.InRing(toBed={toBed}, min={min}, max={max})");
        }

        bool inRing = toBed >= 0f && toBed >= min && toBed <= max;
        if (RuleLog.Due("DepotRules.InRing:30", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.InRing:30", RuleLog.StatusSeconds, $"DepotRules.InRing: returns {inRing}");
        }

        return inRing;
    }

    /// D-107: another troll this close (flat) makes a depot busy - the next troll goes elsewhere. Expected outcome:
    /// true at exactly `radius`.
    internal static bool Crowded(float distance, float radius)
    {
        if (RuleLog.Due("DepotRules.Crowded", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.Crowded", RuleLog.StatusSeconds,
                $"DepotRules.Crowded(distance={distance}, radius={radius})");
        }

        bool crowded = distance >= 0f && distance <= radius;
        if (RuleLog.Due("DepotRules.Crowded:37", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.Crowded:37", RuleLog.StatusSeconds, $"DepotRules.Crowded: returns {crowded}");
        }

        return crowded;
    }

    /// D-149: a depot chest reserved by ANOTHER troll (holder != me, not expired) is not offered. holder 0 = nobody.
    internal static bool ReservedByOther(int holder, float reservedAt, int me, float now, float ttl)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"DepotRules.ReservedByOther(holder={holder}, reservedAt={reservedAt}, me={me}, now={now}, ttl={ttl})");
        }

        bool reservedByOther = holder != 0 && holder != me && now - reservedAt < ttl;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"DepotRules.ReservedByOther: returns {reservedByOther}");
        }

        return reservedByOther;
    }

    /// D-155 (user 2026-10-31: troll-built depot structures disappear as soon as they are emptied): the structure goes
    /// when it has chests and ALL of them are empty, nobody has one open, no troll is on its way to one, and no other
    /// structure stands on top of it. Expected outcome: false with no chest found.
    internal static bool Dismantle(int chests, int emptyChests, bool inUse, bool reserved, bool frameAbove)
    {
        if (RuleLog.Due("DepotRules.Dismantle", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.Dismantle", RuleLog.StatusSeconds,
                $"DepotRules.Dismantle(chests={chests}, emptyChests={emptyChests}, inUse={inUse}, " +
                $"reserved={reserved}, frameAbove={frameAbove})");
        }

        bool dismantle = Lifecycle(chests, emptyChests, inUse, reserved, frameAbove) == Verdict.Remove;
        if (RuleLog.Due("DepotRules.Dismantle:52", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.Dismantle:52", RuleLog.StatusSeconds,
                $"DepotRules.Dismantle: returns {dismantle}");
        }

        return dismantle;
    }

    /// D-160: the full lifecycle decision. Keep = something is still inside (or no chest found); Wait = empty but
    /// blocked (window open, troll on its way, frame above) - checked again later (TrollDepot.Tick); Remove = go now.
    internal static Verdict Lifecycle(int chests, int emptyChests, bool inUse, bool reserved, bool frameAbove)
    {
        if (RuleLog.Due("DepotRules.Lifecycle", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.Lifecycle", RuleLog.StatusSeconds,
                $"DepotRules.Lifecycle(chests={chests}, emptyChests={emptyChests}, inUse={inUse}, " +
                $"reserved={reserved}, frameAbove={frameAbove})");
        }

        if (chests <= 0 || emptyChests != chests)
        {
            const Verdict keep = Verdict.Keep;
            if (RuleLog.Due("DepotRules.Lifecycle:62", RuleLog.StatusSeconds))
            {
                RuleLog.Every("DepotRules.Lifecycle:62", RuleLog.StatusSeconds,
                    $"DepotRules.Lifecycle: returns {keep}");
            }

            return keep;
        }

        Verdict lifecycleResult = inUse || reserved || frameAbove ? Verdict.Wait : Verdict.Remove;
        if (RuleLog.Due("DepotRules.Lifecycle:65", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.Lifecycle:65", RuleLog.StatusSeconds,
                $"DepotRules.Lifecycle: returns {lifecycleResult}");
        }

        return lifecycleResult;
    }

    /// Far enough from another stack. Expected outcome: true at exactly `spacing`.
    internal static bool FarEnough(float distance, float spacing)
    {
        if (RuleLog.Due("DepotRules.FarEnough", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.FarEnough", RuleLog.StatusSeconds,
                $"DepotRules.FarEnough(distance={distance}, spacing={spacing})");
        }

        bool farEnough = distance >= spacing;
        if (RuleLog.Due("DepotRules.FarEnough:72", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRules.FarEnough:72", RuleLog.StatusSeconds,
                $"DepotRules.FarEnough: returns {farEnough}");
        }

        return farEnough;
    }

    internal enum Verdict
    {
        Keep,
        Wait,
        Remove
    }
}
