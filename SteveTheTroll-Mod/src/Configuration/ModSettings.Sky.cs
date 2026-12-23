// ModSettings.Sky.cs - 2026-12-12 (user): trolls hit flying enemies (Gjall, Fallen Valkyrie ...). A troll ...

using KydlCore.Common;

namespace SteveTheTroll.Configuration;

/// <summary>
///     2026-12-12 (user): trolls hit flying enemies (Gjall, Fallen Valkyrie ...). A troll without a club throws a stone
///     that always arrives; a troll with a club swings up at it - only up to a height. Tunables for the F7 menu.
/// </summary>
internal static partial class ModSettings
{
    internal static readonly Tunable<float> SkyMinHeight = new("TrollTamed", "SkyMinHeight", 3.5f, 1f, 20f,
        "2026-12-12: metres above the ground from which a creature counts as flying for the troll's stone / club.");

    internal static readonly Tunable<float> SkyThrowRange = new("TrollTamed", "SkyThrowRange", 28f, 5f, 60f,
        "2026-12-12: metres (flat) from which a troll without a club throws a stone at a flying creature.");

    internal static readonly Tunable<float> SkyThrowDamage = new("TrollTamed", "SkyThrowDamage", 80f, 0f, 500f,
        "2026-12-12: blunt damage of the stone a troll throws at a flying creature.");

    internal static readonly Tunable<float> SkyClubReach = new("TrollTamed", "SkyClubReach", 4f, 1f, 10f,
        "2026-12-12: metres (flat) under a flying creature at which a troll with a club swings up at it.");

    internal static readonly Tunable<float> SkyClubMaxHeight = new("TrollTamed", "SkyClubMaxHeight", 9f, 3f, 20f,
        "2026-12-12: the club reaches a creature up to this many metres above the troll's feet; higher = the swing " +
        "misses.");

    internal static readonly Tunable<float> SkyClubDamage = new("TrollTamed", "SkyClubDamage", 120f, 0f, 500f,
        "2026-12-12: blunt damage of the club swing at a flying creature.");
}
