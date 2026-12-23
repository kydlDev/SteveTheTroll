// FirstTrollRules.cs - Where the player stands (x, z) and looks (forward x, z; any length, zero = north)

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.World.Domain;

/// <summary>Where the player stands (x, z) and looks (forward x, z; any length, zero = north).</summary>
internal readonly record struct AheadStart
{
    internal AheadStart(float x, float z, float forwardX, float forwardZ)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"AheadStart.AheadStart(x={x}, z={z}, forward=({forwardX}, {forwardZ}))");
        }

        X = x;
        Z = z;
        ForwardX = forwardX;
        ForwardZ = forwardZ;
    }

    internal float X { get; }
    internal float Z { get; }
    internal float ForwardX { get; }
    internal float ForwardZ { get; }
}

/// <summary>
///     D-237 (user 2026-12-11): a player with no tamed troll gets one wild troll 50 m in front of them as soon as they
///     cross 200 m from their bed. Game-free rules: when it fires, and where the troll stands. Flat metres.
/// </summary>
internal static class FirstTrollRules
{
    /// <summary>Metres from the bed after which the first troll comes (D-237).</summary>
    internal const float BedRadius = 200f;

    /// <summary>Metres in front of the player where it stands (D-237).</summary>
    internal const float Ahead = 50f;

    /// The heading changes tried when the first spot is not usable (water, an unloaded zone): straight ahead, then 30
    /// degrees to each side, up to 90 degrees.
    internal static readonly float[] HeadingTurns = { 0f, 30f, -30f, 60f, -60f, 90f, -90f };

    /// <summary>
    ///     One step of the rule. `armed` = the player has been inside the circle since the last spawn (so a spawn fires
    ///     on a CROSSING, not on every tick outside); `tamed` = living own tamed trolls; `bedDistance` = flat metres to
    ///     the bed (-1 = no bed); `radius` = the circle (0 = rule off). Expected outcomes: inside the circle -> armed,
    ///     no spawn; outside, armed and no tamed troll -> spawn, disarmed; no bed or radius 0 -> nothing, armed
    ///     unchanged.
    /// </summary>
    internal static bool Step(bool armed, int tamed, float bedDistance, float radius, out bool armedAfter)
    {
        if (RuleLog.Due("FirstTrollRules.Step", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FirstTrollRules.Step", RuleLog.StatusSeconds,
                $"FirstTrollRules.Step(armed={armed}, tamed={tamed}, bedDistance={bedDistance}, radius={radius})");
        }

        bool usable = radius > 0f && bedDistance >= 0f;
        bool inside = usable && bedDistance < radius;
        bool spawn = usable && !inside && armed && tamed <= 0;
        armedAfter = inside || (armed && !spawn);
        bool stepResult = spawn;
        if (RuleLog.Due("FirstTrollRules.Step:71", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FirstTrollRules.Step:71", RuleLog.StatusSeconds,
                $"FirstTrollRules.Step: returns {stepResult} - armedAfter={armedAfter}, " +
                $"usable={usable}, inside={inside}");
        }

        return stepResult;
    }

    /// <summary>
    ///     The spot `ahead` metres in front of the player, turned by `turnDegrees` (positive = to the right, seen from
    ///     above). `forwardX` / `forwardZ` is the player's look direction (any length; a zero vector means north, +Z).
    ///     Expected outcome: a point exactly `ahead` metres from the player.
    /// </summary>
    internal static void AheadPoint(AheadStart from, float ahead, float turnDegrees, out float outX,
        out float outZ)
    {
        float x = from.X;
        float z = from.Z;
        float forwardX = from.ForwardX;
        float forwardZ = from.ForwardZ;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"FirstTrollRules.AheadPoint(x={x}, z={z}, forward=({forwardX}, {forwardZ}), ahead={ahead}, " +
                $"turnDegrees={turnDegrees})");
        }

        float length = (float)Math.Sqrt(forwardX * forwardX + forwardZ * forwardZ);
        float fx = length > 0.0001f ? forwardX / length : 0f;
        float fz = length > 0.0001f ? forwardZ / length : 1f;
        float rad = turnDegrees * 0.017453292f;
        float cos = (float)Math.Cos(rad);
        float sin = (float)Math.Sin(rad);
        outX = x + (fx * cos + fz * sin) * ahead;
        outZ = z + (fz * cos - fx * sin) * ahead;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"FirstTrollRules.AheadPoint: returns ({outX}, {outZ})");
        }
    }
}
