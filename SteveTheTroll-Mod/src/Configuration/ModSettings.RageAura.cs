using KydlCore.Common;

namespace SteveTheTroll.Configuration;

/// <summary>
///     The rage aura of a raging troll (D-238, 2026-12-12 user): a red outline, and a red light that is off unless asked for: every value of it is a Tunable, so the F7 menu
///     (KydlTools) changes it while the game runs. RageAuraPreview spawns a troll that stays enraged, to see the changes.
/// </summary>
internal static partial class ModSettings
{
    public static readonly Tunable<int> RageAuraRed = new("TrollTamed", "RageAuraRed", 255, 0, 255,
        "D-238: red part (0-255) of the outline and light around a raging troll.");

    public static readonly Tunable<int> RageAuraGreen = new("TrollTamed", "RageAuraGreen", 30, 0, 255,
        "D-238: green part (0-255) of the outline and light around a raging troll.");

    public static readonly Tunable<int> RageAuraBlue = new("TrollTamed", "RageAuraBlue", 20, 0, 255,
        "D-238: blue part (0-255) of the outline and light around a raging troll.");

    public static readonly Tunable<float> RageAuraIntensity = new("TrollTamed", "RageAuraIntensity", 0f, 0f, 3f,
        "D-238: brightness of the red light a raging troll throws on its surroundings (0 = no light; the outline is RageAuraWidth).");

    public static readonly Tunable<float> RageAuraSize = new("TrollTamed", "RageAuraSize", 4f, 1f, 20f,
        "2026-12-12: how far the red light of a raging troll reaches, in metres (the size of the glow on the ground and around it).");

    public static readonly Tunable<float> RageAuraHeight = new("TrollTamed", "RageAuraHeight", 1.5f, 0f, 4f,
        "2026-12-12: height above the troll's feet where the red light sits, in metres.");

    public static readonly Tunable<float> RageAuraWidth = new("TrollTamed", "RageAuraWidth", 4f, 0f, 10f,
        "2026-12-12: width in screen pixels of the red outline around a raging troll, like the outline of FocusFollowedPlayer (0 = no outline).");

    public static readonly Tunable<bool> RageAuraThroughWalls = new("TrollTamed", "RageAuraThroughWalls", false,
        "2026-12-12: the outline of a raging troll shows through walls and hills (off = only where you can see the troll).");

    public static readonly Tunable<float> RageAuraPulse = new("TrollTamed", "RageAuraPulse", 0.15f, 0f, 0.5f,
        "2026-12-12: how much the outline and the light pulse (0 = steady, 0.5 = strong flicker).");

    public static readonly Tunable<float> RageAuraPulseSpeed = new("TrollTamed", "RageAuraPulseSpeed", 6f, 0f, 20f,
        "2026-12-12: how fast the outline and the light pulse (0 = no pulse).");

    public static readonly Tunable<bool> RageAuraPreview = new("TrollTamed", "RageAuraPreview", false,
        "2026-12-12: switch on to get a tame troll 8 m in front of you that stays enraged, so you can change the RageAura values and see the glow at once. Switch off to remove it again.");
}