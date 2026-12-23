// SpacingRules.cs - The other trolls' positions: the first Count entries of X and Z are valid

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Home.Domain;

/// <summary>The other trolls' positions: the first Count entries of X and Z are valid.</summary>
internal readonly record struct SpacingNeighbours
{
    internal SpacingNeighbours(float[] x, float[] z, int count)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SpacingNeighbours.SpacingNeighbours(count={count})");
        }

        X = x;
        Z = z;
        Count = count;
    }

    internal float[] X { get; }
    internal float[] Z { get; }
    internal int Count { get; }
}

/// <summary>
///     D-237 (user 2026-12-11): trolls that follow the player keep about 3 m from the player and from each other.
///     Game-free rule: which way a following troll steps to get out of the others' personal space. Flat metres (x / z).
/// </summary>
internal static class SpacingRules
{
    private const float TinyLength = 0.001f;
    private const float Touching = 0.01f;

    /// <summary>The distance a following troll tries to keep (metres).</summary>
    internal const float Spacing = 3f;

    /// <summary>
    ///     A troll only steps away when it is this much closer than Spacing - so it does not jitter on the edge (the
    ///     game's own follow stops at 3 m).
    /// </summary>
    internal const float Slack = 0.2f;

    /// <summary>
    ///     The step direction away from everyone closer than Spacing - Slack: the sum of the away-vectors, each
    ///     weighted by how deep the other one is inside the circle. `tieBreak` (any number, e.g. the troll's id) picks
    ///     the direction when another one stands exactly on this one. Expected outcome: true with a unit direction
    ///     while someone is too close; false (direction 0) when nobody is or the pushes cancel out.
    /// </summary>
    internal static bool Push(float x, float z, SpacingNeighbours others, int tieBreak, out float dirX,
        out float dirZ)
    {
        float[] otherX = others.X;
        float[] otherZ = others.Z;
        int count = others.Count;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SpacingRules.Push(x={x}, z={z}, count={count}, tieBreak={tieBreak})");
        }

        dirX = 0f;
        dirZ = 0f;
        const float limit = Spacing - Slack;
        for (int i = 0; i < count; i++)
        {
            float dx = x - otherX[i];
            float dz = z - otherZ[i];
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d >= limit)
            {
                continue;
            }

            if (d < Touching)
            {
                float a = tieBreak * 2.4f; // golden-ish angle: different ids go different ways
                dx = (float)Math.Cos(a);
                dz = (float)Math.Sin(a);
                d = 1f;
            }

            float weight = (Spacing - d) / Spacing;
            dirX += dx / d * weight;
            dirZ += dz / d * weight;
        }

        float len = (float)Math.Sqrt(dirX * dirX + dirZ * dirZ);
        if (len < TinyLength)
        {
            dirX = 0f;
            dirZ = 0f;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose(
                    $"SpacingRules.Push: returns false - nobody within {limit} m of ({x}, {z}), {count} checked");
            }

            return false;
        }

        dirX /= len;
        dirZ /= len;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SpacingRules.Push: returns true - dir=({dirX}, {dirZ})");
        }

        return true;
    }
}
