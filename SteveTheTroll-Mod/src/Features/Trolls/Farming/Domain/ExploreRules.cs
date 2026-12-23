// ExploreRules.cs - Where the troll stands and which way it walks (0 = +x, 90 = +z)

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Farming.Domain;

/// <summary>Where the troll stands and which way it walks (0 = +x, 90 = +z).</summary>
internal readonly record struct ExploreStart
{
    internal ExploreStart(float x, float z, float headingDeg)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ExploreStart.ExploreStart(x={x}, z={z}, headingDeg={headingDeg})");
        }

        X = x;
        Z = z;
        HeadingDeg = headingDeg;
    }

    internal float X { get; }
    internal float Z { get; }
    internal float HeadingDeg { get; }
}

/// <summary>The hub (x, z) and the leash radius round it.</summary>
internal readonly record struct ExploreHub
{
    internal ExploreHub(float x, float z, float leash)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ExploreHub.ExploreHub(x={x}, z={z}, leash={leash})");
        }

        X = x;
        Z = z;
        Leash = leash;
    }

    internal float X { get; }
    internal float Z { get; }
    internal float Leash { get; }
}

/// <summary>
///     D-189 (user 2026-11-06 14:10: when everything within the hub's farm range is farmed, the troll "continues
///     walking forward, loads zones as it goes, and is stopped only at 1950 m from the hub"): the game-free choice of
///     the next exploration point. The troll walks StepMetres along its heading; at the leash circle it turns (60
///     degrees, alternating sides) until every direction is spent.
/// </summary>
internal static class ExploreRules
{
    internal const float StepMetres = 150f;
    internal const float EdgeMargin = 25f;
    internal const float MinProgress = 40f;
    internal const float TurnDegrees = 60f;
    internal const int Candidates = 6;

    /// The next flat point to walk to from (px, pz) with a hub at (hx, hz): along `headingDeg` (0 = +x, 90 = +z),
    /// StepMetres long, pulled back onto the circle of leash - EdgeMargin m round the hub. A direction is skipped when
    /// the point is blocked (a place the troll gave up) or the walk gains less than MinProgress m. Tries the heading,
    /// then +60, -60, +120, -120, 180. Expected outcome: true with the point and the heading that worked; false when
    /// every direction is spent (the troll waits).
    internal static bool Next(ExploreStart start, ExploreHub hub, Func<float, float, bool> blocked, out float tx,
        out float tz, out float usedHeading)
    {
        float px = start.X;
        float pz = start.Z;
        float headingDeg = start.HeadingDeg;
        float hx = hub.X;
        float hz = hub.Z;
        float leash = hub.Leash;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"ExploreRules.Next(px={px}, pz={pz}, hx={hx}, hz={hz}, headingDeg={headingDeg}, leash={leash}, " +
                $"blocked={blocked})");
        }

        tx = px;
        tz = pz;
        usedHeading = headingDeg;
        float limit = leash - EdgeMargin;
        for (int i = 0; i < Candidates; i++)
        {
            float h = headingDeg + TurnFor(i);
            float rad = h * (float)Math.PI / 180f;
            float x = px + (float)Math.Cos(rad) * StepMetres;
            float z = pz + (float)Math.Sin(rad) * StepMetres;
            float dx = x - hx;
            float dz = z - hz;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            if (dist > limit && dist > 0f)
            {
                x = hx + dx / dist * limit;
                z = hz + dz / dist * limit;
            }

            float gx = x - px;
            float gz = z - pz;
            if (!Usable(gx, gz, x, z, blocked))
            {
                continue;
            }

            tx = x;
            tz = z;
            usedHeading = h;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose(
                    $"ExploreRules.Next: returns true - inputs (px={px}, pz={pz}, hx={hx}, hz={hz}, " +
                    $"headingDeg={headingDeg}, leash={leash}, blocked={blocked})");
            }

            return true;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"ExploreRules.Next: returns false - inputs (px={px}, pz={pz}, hx={hx}, hz={hz}, " +
                $"headingDeg={headingDeg}, leash={leash}, blocked={blocked})");
        }

        return false;
    }

    /// The heading (degrees, 0 = +x, 90 = +z) a troll at (px, pz) starts exploring in: away from the hub; standing on
    /// the hub (within 5 m) it takes `forwardDeg`. Expected outcome: any angle.
    internal static float StartHeading(float px, float pz, float hx, float hz, float forwardDeg)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ExploreRules.StartHeading(px={px}, pz={pz}, hx={hx}, hz={hz}, forwardDeg={forwardDeg})");
        }

        float dx = px - hx;
        float dz = pz - hz;
        float startHeading =
            dx * dx + dz * dz < 25f ? forwardDeg : (float)Math.Atan2(dz, dx) * 180f / (float)Math.PI;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"ExploreRules.StartHeading: returns {startHeading}");
        }

        return startHeading;
    }

    /// The turn (degrees) of the i-th candidate: 0, then +60, -60, +120, -120, 180. Expected outcome: 0 for i = 0.
    private static float TurnFor(int i)
    {
        float side = i % 2 != 0 ? 1f : -1f;
        float turn = i == 0 ? 0f : (i + 1) / 2 * TurnDegrees * side;
        if (RuleLog.Due("ExploreRules.TurnFor:155", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ExploreRules.TurnFor:155", RuleLog.StatusSeconds,
                $"ExploreRules.TurnFor(i={i}): returns {turn}");
        }

        return turn;
    }

    /// A candidate is usable when the walk gains MinProgress m and the point is not blocked. Expected outcome: false
    /// for a short walk or a blocked point.
    private static bool Usable(float gx, float gz, float x, float z, Func<float, float, bool> blocked)
    {
        bool far = (float)Math.Sqrt(gx * gx + gz * gz) >= MinProgress;
        bool usable = far && (blocked == null || !blocked(x, z));
        if (RuleLog.Due("ExploreRules.Usable:170", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ExploreRules.Usable:170", RuleLog.StatusSeconds,
                $"ExploreRules.Usable(x={x}, z={z}): returns {usable} - far {far}");
        }

        return usable;
    }
}
