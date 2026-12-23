// HubRules.cs - D-135 (user 2026-10-30): the pure rules of the Troll Hubs, unit-tested ...

using System;
using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Hubs.Domain;

/// <summary>
///     D-135 (user 2026-10-30): the pure rules of the Troll Hubs, unit-tested (HubRulesTests). Distances are flat
///     metres. Max 10 hubs per player; hubs at least 2000 m apart; a hub serves a 2000 m circle; inside a served circle
///     tamed trolls are 50 % faster than vanilla (instead of 25 %). D-159 (user 2026-10-31): a troll auto-assigns to
///     and goes to any hub within AutoReach (2000
///     m);
///     with no hub within FarRadius (2250 m) it works at half speed; it does not go further than FarmLeash (1950 m)
///     from its hub to farm (only following the player, or the F6 teleport, takes it further).
/// </summary>
internal static partial class HubRules
{
    /// The no-spawn area around a hub (the workbench's PlayerBase area, user 2026-11-06): the configured metres, 0 =
    /// none, never negative, never above MaxNoSpawn. Expected outcome: 0 .. MaxNoSpawn.
    internal const float MaxNoSpawn = 150f;

    internal const int MaxHubs = 10;

    internal const float MinSpacing = 2000f,
        ServeRadius = 2000f,
        FarRadius = 2250f,
        ManualReach = 2000f,
        AutoReach = 2000f,
        FarmLeash = 1950f;

    internal const float FarSpeedShare = 0.5f;
    internal const float HubSpeedFactor = 1.5f;

    internal static float NoSpawnRadius(float configured)
    {
        if (RuleLog.Due("HubRules.NoSpawnRadius", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.NoSpawnRadius", RuleLog.StatusSeconds, $"HubRules.NoSpawnRadius(configured={configured})");
        }

        float noSpawnRadius = configured <= 0f || float.IsNaN(configured)
            ? 0f
            : Math.Min(configured, MaxNoSpawn);
        if (RuleLog.Due("HubRules.NoSpawnRadius:23", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.NoSpawnRadius:23", RuleLog.StatusSeconds,
                $"HubRules.NoSpawnRadius: returns {noSpawnRadius}");
        }

        return noSpawnRadius;
    }

    /// D-214 (user 2026-11-10): the no-spawn area is measured from the hub's OUTER edge, so the sphere around its
    /// middle is the configured metres + the building's outer radius (HubData.OuterRadius). Expected outcome: 0 when
    /// the setting is 0 (off), else NoSpawnRadius(configured) + OuterRadius.
    internal static float NoSpawnSphereRadius(float configured)
    {
        if (RuleLog.Due("HubRules.NoSpawnSphereRadius", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.NoSpawnSphereRadius", RuleLog.StatusSeconds, $"HubRules.NoSpawnSphereRadius(configured={configured})");
        }

        float r = NoSpawnRadius(configured);
        float noSpawnSphereRadius = r <= 0f ? 0f : r + HubData.OuterRadius;
        if (RuleLog.Due("HubRules.NoSpawnSphereRadius:32", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.NoSpawnSphereRadius:32", RuleLog.StatusSeconds,
                $"HubRules.NoSpawnSphereRadius: returns {noSpawnSphereRadius}");
        }

        return noSpawnSphereRadius;
    }

    /// D-217 (user 2026-11-10: "yes, everything should be from the outer limit"): EVERY hub distance the rules below
    /// are given
    /// - ServeRadius, FarRadius, ManualReach, AutoReach, FarmLeash - is the flat distance from the hub's OUTER edge
    /// (HubData.OuterRadius from its middle), not from its middle.
    /// Expected outcomes: -1 stays -1 (no hub);
    /// 0 anywhere inside the building; else the middle distance minus OuterRadius.
    internal static float EdgeDistance(float fromMiddle)
    {
        if (RuleLog.Due("HubRules.EdgeDistance", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.EdgeDistance", RuleLog.StatusSeconds, $"HubRules.EdgeDistance(fromMiddle={fromMiddle})");
        }

        if (fromMiddle < 0f)
        {
            if (RuleLog.Due("HubRules.EdgeDistance:54", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRules.EdgeDistance:54", RuleLog.StatusSeconds,
                    $"HubRules.EdgeDistance: returns -1f - inputs (fromMiddle={fromMiddle})");
            }

            return -1f;
        }

        float edgeDistance = fromMiddle <= HubData.OuterRadius ? 0f : fromMiddle - HubData.OuterRadius;
        if (RuleLog.Due("HubRules.EdgeDistance:57", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.EdgeDistance:57", RuleLog.StatusSeconds,
                $"HubRules.EdgeDistance: returns {edgeDistance}");
        }

        return edgeDistance;
    }

    /// D-217: the gap between two hubs' outer edges for MinSpacing (edge to edge, so the middles are at least
    /// MinSpacing + 2 x OuterRadius apart). Expected outcomes: -1 stays -1 (no other hub); 0 for overlapping hubs; else
    /// the middle distance minus 2 x OuterRadius.
    internal static float EdgeToEdge(float middleToMiddle)
    {
        if (RuleLog.Due("HubRules.EdgeToEdge", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.EdgeToEdge", RuleLog.StatusSeconds, $"HubRules.EdgeToEdge(middleToMiddle={middleToMiddle})");
        }

        if (middleToMiddle < 0f)
        {
            if (RuleLog.Due("HubRules.EdgeToEdge:67", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRules.EdgeToEdge:67", RuleLog.StatusSeconds,
                    $"HubRules.EdgeToEdge: returns -1f - inputs (middleToMiddle={middleToMiddle})");
            }

            return -1f;
        }

        const float both = 2f * HubData.OuterRadius;
        float edgeToEdge = middleToMiddle <= both ? 0f : middleToMiddle - both;
        if (RuleLog.Due("HubRules.EdgeToEdge:71", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.EdgeToEdge:71", RuleLog.StatusSeconds, $"HubRules.EdgeToEdge: returns {edgeToEdge}");
        }

        return edgeToEdge;
    }

    /// D-217: the radius around a hub's MIDDLE that equals `fromEdge` metres beyond its outer edge (for code that works
    /// with circles around the middle, e.g. the explore ring).
    internal static float RadiusFromMiddle(float fromEdge)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"HubRules.RadiusFromMiddle(fromEdge={fromEdge})");
        }

        float radiusFromMiddle = fromEdge + HubData.OuterRadius;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"HubRules.RadiusFromMiddle: returns {radiusFromMiddle}");
        }

        return radiusFromMiddle;
    }

    /// May the player build another hub? `own` = hubs the player has, `nearest` = flat distance between the new hub's
    /// outer edge and the outer edge of the nearest hub of ANY player (EdgeToEdge; -1 = none). Expected outcome:
    /// TooMany at 10, TooClose below 2000 m (exactly 2000 m is fine), else Ok.
    internal static Verdict Check(int own, float nearest)
    {
        if (RuleLog.Due("HubRules.Check", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.Check", RuleLog.StatusSeconds, $"HubRules.Check(own={own}, nearest={nearest})");
        }

        if (own >= MaxHubs)
        {
            const Verdict tooMany = Verdict.TooMany;
            if (RuleLog.Due("HubRules.Check:88", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRules.Check:88", RuleLog.StatusSeconds, $"HubRules.Check: returns {tooMany}");
            }

            return tooMany;
        }

        if (nearest >= 0f && nearest < MinSpacing)
        {
            const Verdict tooClose = Verdict.TooClose;
            if (RuleLog.Due("HubRules.Check:93", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRules.Check:93", RuleLog.StatusSeconds, $"HubRules.Check: returns {tooClose}");
            }

            return tooClose;
        }

        const Verdict check = Verdict.Ok;
        if (RuleLog.Due("HubRules.Check:96", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.Check:96", RuleLog.StatusSeconds, $"HubRules.Check: returns {check}");
        }

        return check;
    }

    /// The smallest number from 1 that is not used yet. Expected outcome: 1 for none, 3 for {1, 2}, 2 for {1, 3}.
    internal static int NextNumber(ICollection<int> used)
    {
        if (RuleLog.Due("HubRules.NextNumber", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.NextNumber", RuleLog.StatusSeconds, $"HubRules.NextNumber(used={used})");
        }

        int n = 1;
        while (used != null && used.Contains(n))
        {
            n++;
        }

        int nextNumber = n;
        if (RuleLog.Due("HubRules.NextNumber:109", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.NextNumber:109", RuleLog.StatusSeconds,
                $"HubRules.NextNumber: returns {nextNumber}");
        }

        return nextNumber;
    }

    internal static string DefaultName(int number)
    {
        if (RuleLog.Due("HubRules.DefaultName", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.DefaultName", RuleLog.StatusSeconds, $"HubRules.DefaultName(number={number})");
        }

        string defaultName = "HUB " + number;
        if (RuleLog.Due("HubRules.DefaultName:115", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.DefaultName:115", RuleLog.StatusSeconds,
                $"HubRules.DefaultName: returns {defaultName}");
        }

        return defaultName;
    }

    /// Is a troll at `distance` inside the circle a hub serves? Expected outcome: true at exactly the radius.
    internal static bool Serves(float distance, float radius)
    {
        if (RuleLog.Due("HubRules.Serves", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.Serves", RuleLog.StatusSeconds, $"HubRules.Serves(distance={distance}, radius={radius})");
        }

        bool servesResult = distance >= 0f && distance <= radius;
        if (RuleLog.Due("HubRules.Serves:123", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.Serves:123", RuleLog.StatusSeconds, $"HubRules.Serves: returns {servesResult}");
        }

        return servesResult;
    }

    /// The movement factor of a tamed troll. `tamed` = the usual tamed factor (1.25). Hubs off or no set bonus ->
    /// `tamed`;
    /// inside a served circle -> HubSpeedFactor; no hub within FarRadius (nearest = -1: no hub at all) -> tamed x
    /// FarSpeedShare; in between -> `tamed`.
    internal static float SpeedFactor(float tamed, bool hubsOn, bool setActive, float nearest)
    {
        if (RuleLog.Due("HubRules.SpeedFactor", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.SpeedFactor", RuleLog.StatusSeconds,
                $"HubRules.SpeedFactor(tamed={tamed}, hubsOn={hubsOn}, setActive={setActive}, nearest={nearest})");
        }

        if (!hubsOn || !setActive)
        {
            float speedFactor = tamed;
            if (RuleLog.Due("HubRules.SpeedFactor:133", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRules.SpeedFactor:133", RuleLog.StatusSeconds,
                    $"HubRules.SpeedFactor: returns {speedFactor}");
            }

            return speedFactor;
        }

        if (nearest >= 0f && Serves(nearest, ServeRadius))
        {
            const float hubSpeedFactor = HubSpeedFactor;
            if (RuleLog.Due("HubRules.SpeedFactor:138", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRules.SpeedFactor:138", RuleLog.StatusSeconds,
                    $"HubRules.SpeedFactor: returns {hubSpeedFactor}");
            }

            return hubSpeedFactor;
        }

        if (nearest >= 0f && nearest <= FarRadius)
        {
            float speedFactorResult = tamed;
            if (RuleLog.Due("HubRules.SpeedFactor:143", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRules.SpeedFactor:143", RuleLog.StatusSeconds,
                    $"HubRules.SpeedFactor: returns {speedFactorResult}");
            }

            return speedFactorResult;
        }

        float speedFactorValue = tamed * FarSpeedShare;
        if (RuleLog.Due("HubRules.SpeedFactor:146", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.SpeedFactor:146", RuleLog.StatusSeconds,
                $"HubRules.SpeedFactor: returns {speedFactorValue}");
        }

        return speedFactorValue;
    }

    /// Which hub a troll uses. `manual` = the hub number it was sent to (0 = none), `manualDistance` = flat distance to
    /// that hub (-1 = hub gone), `nearestNumber` = the nearest hub (0 = none) at flat distance `nearestDistance` (-1 =
    /// none). Expected outcome: the manual hub while it is within ManualReach, else the nearest one when it is within
    /// AutoReach (and `auto` is on, or a hub was chosen by hand), else 0 (the bed is used).
    internal static int Pick(int manual, float manualDistance, int nearestNumber, float nearestDistance, bool auto)
    {
        if (RuleLog.Due("HubRules.Pick", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.Pick", RuleLog.StatusSeconds,
                $"HubRules.Pick(manual={manual}, manualDistance={manualDistance}, nearestNumber={nearestNumber}, " +
                $"nearestDistance={nearestDistance}, auto={auto})");
        }

        if (manual > 0 && manualDistance >= 0f && manualDistance <= ManualReach)
        {
            int pick = manual;
            if (RuleLog.Due("HubRules.Pick:157", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRules.Pick:157", RuleLog.StatusSeconds, $"HubRules.Pick: returns {pick}");
            }

            return pick;
        }

        if (!(auto || manual > 0) || nearestNumber <= 0)
        {
            if (RuleLog.Due("HubRules.Pick:162", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRules.Pick:162", RuleLog.StatusSeconds,
                    $"HubRules.Pick: returns 0 - inputs (manual={manual}, " +
                    $"manualDistance={manualDistance}, nearestNumber={nearestNumber}, " +
                    $"nearestDistance={nearestDistance}, auto={auto})");
            }

            return 0;
        }

        int pickResult = nearestDistance >= 0f && nearestDistance <= AutoReach ? nearestNumber : 0;
        if (RuleLog.Due("HubRules.Pick:165", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.Pick:165", RuleLog.StatusSeconds, $"HubRules.Pick: returns {pickResult}");
        }

        return pickResult;
    }

    /// May a troll whose hub is `hubDistance` (flat metres from the hub, -1 = it has no hub) farm at a spot `spotToHub`
    /// metres from that hub? A troll without a hub is not limited; with one, never beyond FarmLeash (exactly 1950 m is
    /// fine). Expected outcome: true when allowed. D-160: the index of `owner`'s hub nearest to the troll (hubs of
    /// other owners and negative distances are ignored; ties: the first); -1 = none. `distance` = its distance (-1).
    internal static int NearestOwned(long owner, long[] owners, float[] distances, out float distance)
    {
        if (RuleLog.Due("HubRules.NearestOwned", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.NearestOwned", RuleLog.StatusSeconds,
                $"HubRules.NearestOwned(owner={owner}, owners={owners}, distances={distances})");
        }

        int best = -1;
        distance = -1f;
        for (int i = 0; i < owners.Length && i < distances.Length; i++)
        {
            if (owners[i] != owner || distances[i] < 0f)
            {
                continue;
            }

            if (best < 0 || distances[i] < distance)
            {
                best = i;
                distance = distances[i];
            }
        }

        int nearestOwned = best;
        if (RuleLog.Due("HubRules.NearestOwned:190", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.NearestOwned:190", RuleLog.StatusSeconds,
                $"HubRules.NearestOwned: returns {nearestOwned}");
        }

        return nearestOwned;
    }

    /// D-162 (user 2026-10-31): should a troll without a follow order walk back to its hub? It starts when it is
    /// further than AutoReach (2000 m) from the hub and keeps going (`returning`) until it is inside FarmLeash (1950 m)
    /// - the gap stops it from turning round at the line. Expected outcome: false without a hub (`distance` -1).
    internal static bool ShouldReturn(bool hasHub, float distance, bool returning)
    {
        if (RuleLog.Due("HubRules.ShouldReturn", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.ShouldReturn", RuleLog.StatusSeconds,
                $"HubRules.ShouldReturn(hasHub={hasHub}, distance={distance}, returning={returning})");
        }

        if (!hasHub || distance < 0f)
        {
            if (RuleLog.Due("HubRules.ShouldReturn:200", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRules.ShouldReturn:200", RuleLog.StatusSeconds,
                    $"HubRules.ShouldReturn: returns false - inputs (hasHub={hasHub}, " +
                    $"distance={distance}, returning={returning})");
            }

            return false;
        }

        bool shouldReturn = returning ? distance > FarmLeash : distance > AutoReach;
        if (RuleLog.Due("HubRules.ShouldReturn:203", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRules.ShouldReturn:203", RuleLog.StatusSeconds,
                $"HubRules.ShouldReturn: returns {shouldReturn}");
        }

        return shouldReturn;
    }
}
