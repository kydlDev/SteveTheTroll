// LandingRules.cs - User 2026-12-11: a troll brought to the player (My trolls tab) while the player stands ...

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Hubs.Domain;

/// <summary>
///     User 2026-12-11: a troll brought to the player (My trolls tab) while the player stands on a Troll Hub must land
///     on the hub's top stone platform, not fall into the hub; a troll found inside the hub's stone is put on the
///     platform. Game-free: the height the troll is put at.
/// </summary>
internal static class LandingRules
{
    /// <summary>
    ///     A hub surface this much or more above the feet means the troll is under / in the platform; more than
    ///     MaxUnder is a roof or beam, not the floor.
    /// </summary>
    internal const float MinUnder = 0.5f;
    internal const float MaxUnder = 2.5f;

    /// <summary>
    ///     The hub's platform surface above its lowest stairs (metres): measured in the lab (hub-landing): 2.0 m, the
    ///     stone floors in the hub data reach 1.5; used when no ray hit one.
    /// </summary>
    internal const float PlatformTopFallback = 2.0f;

    /// <summary>
    ///     Is a troll with its feet at `feetY` inside the hub's platform: a ray from above found a hub surface (`hit`)
    ///     at `surfaceY` that is MinUnder .. MaxUnder above the feet. Expected outcome: true for a surface 0.5 .. 2.5 m
    ///     over the feet; false without a hit, for a surface at the feet (standing on it) and for one higher up (a
    ///     roof, a beam).
    /// </summary>
    internal static bool NeedsLift(bool hit, float surfaceY, float feetY)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LandingRules.NeedsLift(hit={hit}, surfaceY={surfaceY}, feetY={feetY})");
        }

        float over = surfaceY - feetY;
        bool lift = hit && over >= MinUnder && over <= MaxUnder;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LandingRules.NeedsLift: returns {lift} - surface {over} m over the feet (hit {hit})");
        }

        return lift;
    }

    /// <summary>
    ///     Where a troll found inside the hub's stone is put: on the platform surface a ray from above found at its x /
    ///     z (`hit`, `topY`), else PlatformTopFallback above the hub's base `hubY`; 0.3 m above the surface. Expected
    ///     outcome: topY + 0.3, or hubY + 2.0 + 0.3 without a hit.
    /// </summary>
    internal static float PlatformY(bool hit, float topY, float hubY)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LandingRules.PlatformY(hit={hit}, topY={topY}, hubY={hubY})");
        }

        float y = (hit ? topY : hubY + PlatformTopFallback) + 0.3f;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"LandingRules.PlatformY: returns {y} " +
                $"- {(hit ? "surface found from above" : "the hub data platform height")}");
        }

        return y;
    }

    /// <summary>
    ///     The height to put a brought troll at. `hit` / `topY` = a ray from above the spot found a solid surface
    ///     (terrain or
    ///     a piece such as the hub platform) at topY;
    ///     without one the terrain height `ground` or 2 m below the player's feet, whichever is higher (the old rule).
    ///     The troll stands 0.2 m above it. Expected outcome: topY + 0.2 when a surface was hit, else max(ground,
    ///     playerY - 2) + 0.2.
    /// </summary>
    internal static float StandY(bool hit, float topY, float ground, float playerY)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LandingRules.StandY(hit={hit}, topY={topY}, ground={ground}, playerY={playerY})");
        }

        float y = (hit ? topY : Math.Max(ground, playerY - 2f)) + 0.2f;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"LandingRules.StandY: returns {y} " +
                $"- {(hit ? "on the surface found from above" : "terrain / below the player")}");
        }

        return y;
    }
}
