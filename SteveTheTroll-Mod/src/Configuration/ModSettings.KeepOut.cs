// ModSettings.KeepOut.cs - 2026-12-12 (user): no tamed troll enters the circle around the player (it was 3 m for ...

using KydlCore.Common;

namespace SteveTheTroll.Configuration;

/// <summary>
///     2026-12-12 (user): no tamed troll enters the circle around the player (it was 3 m for followers only, now 5 m
///     for every troll); the player may walk into it. Tunable: the F7 menu changes it while the game runs.
/// </summary>
internal static partial class ModSettings
{
    internal static readonly Tunable<float> PlayerKeepOutRange = new("TrollTamed", "KeepOutRange", 5f, 0f, 15f,
        "2026-12-12: metres around you that no tamed troll walks into (it stops at the edge or walks around it). You " +
        "can walk closer than this to a troll, it does not walk away. 0 = off. A troll fighting a creature is not " +
        "held back.");
}
