using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Hubs.Domain;

/// <summary>
///     User 2026-12-11: a troll brought to the player (My trolls tab) while the player stands on a Troll Hub must land on the hub's top stone platform, not
///     fall into the hub; a troll found inside the hub's stone is put on the platform. Game-free: the height the troll is put at.
/// </summary>
internal static class LandingRules
{
    /// <summary>The hub's platform surface above its lowest stairs (metres): the stone floors reach y 1.5 in the hub data; used when no ray hit one.</summary>
    internal const float PlatformTopFallback = 1.6f;

    /// <summary>
    ///     Where a troll found inside the hub's stone is put: on the platform surface a ray from above found at its x / z (`hit`, `topY`), else
    ///     PlatformTopFallback above the hub's base `hubY`; 0.3 m above the surface. Expected outcome: topY + 0.3, or hubY + 1.6 + 0.3 without a hit.
    /// </summary>
    internal static float PlatformY(bool hit, float topY, float hubY)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"LandingRules.PlatformY(hit={hit}, topY={topY}, hubY={hubY})");
        float y = (hit ? topY : hubY + PlatformTopFallback) + 0.3f;
        { if (RuleLog.IsOn()) RuleLog.Verbose($"LandingRules.PlatformY: returns {y} - {(hit ? "surface found from above" : "the hub data platform height")}"); return y; }
    }

    /// <summary>
    ///     The height to put a brought troll at. `hit` / `topY` = a ray from above the spot found a solid surface (terrain or a piece such as the hub platform) at topY;
    ///     without one the terrain height `ground` or 2 m below the player's feet, whichever is higher (the old rule). The troll stands 0.2 m above it.
    ///     Expected outcome: topY + 0.2 when a surface was hit, else max(ground, playerY - 2) + 0.2.
    /// </summary>
    internal static float StandY(bool hit, float topY, float ground, float playerY)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"LandingRules.StandY(hit={hit}, topY={topY}, ground={ground}, playerY={playerY})");
        float y = (hit ? topY : System.Math.Max(ground, playerY - 2f)) + 0.2f;
        { if (RuleLog.IsOn()) RuleLog.Verbose($"LandingRules.StandY: returns {y} - {(hit ? "on the surface found from above" : "terrain / below the player")}"); return y; }
    }
}
