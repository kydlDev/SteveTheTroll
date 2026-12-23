// ModSettings.RageAura.cs - The rage aura of a raging troll (D-238, 2026-12-12 user): a red outline, and a red ...

using System;
using BepInEx.Configuration;
using KydlCore.Common;
using SteveTheTroll.Core;

namespace SteveTheTroll.Configuration;

/// <summary>
///     The rage aura of a raging troll (D-238, 2026-12-12 user): a red outline, and a red light that is off unless
///     asked for: every value of it is a Tunable, so the F7 menu (KydlTools) changes it while the game runs.
///     RageAuraPreview spawns a troll that stays enraged, to see the changes.
/// </summary>
internal enum RageAuraLook
{
    /// The red outline at its normal width (the RageAuraWidth Tunable, 4 px).
    Normal,

    /// A thin outline, 2 px.
    Thin,

    /// No outline.
    Off
}

internal static partial class ModSettings
{
    private const float ThinPixels = 2f;

    internal static readonly Tunable<int> RageAuraRed = new("TrollTamed", "RageAuraRed", 255, 0, 255,
        "D-238: red part (0-255) of the outline and light around a raging troll.");

    internal static readonly Tunable<int> RageAuraGreen = new("TrollTamed", "RageAuraGreen", 30, 0, 255,
        "D-238: green part (0-255) of the outline and light around a raging troll.");

    internal static readonly Tunable<int> RageAuraBlue = new("TrollTamed", "RageAuraBlue", 20, 0, 255,
        "D-238: blue part (0-255) of the outline and light around a raging troll.");

    internal static readonly Tunable<float> RageAuraIntensity = new("TrollTamed", "RageAuraIntensity", 0f, 0f, 3f,
        "D-238: brightness of the red light a raging troll throws on its surroundings (0 = no light; the outline is " +
        "RageAuraWidth).");

    internal static readonly Tunable<float> RageAuraSize = new("TrollTamed", "RageAuraSize", 4f, 1f, 20f,
        "2026-12-12: how far the red light of a raging troll reaches, in metres (the size of the glow on the ground " +
        "and around it).");

    internal static readonly Tunable<float> RageAuraHeight = new("TrollTamed", "RageAuraHeight", 1.5f, 0f, 4f,
        "2026-12-12: height above the troll's feet where the red light sits, in metres.");

    internal static readonly Tunable<float> RageAuraWidth = new("TrollTamed", "RageAuraWidth", 4f, 0f, 10f,
        "2026-12-12: width in screen pixels of the red outline around a raging troll, like the outline of " +
        "FocusFollowedPlayer (0 = no outline). Used when [Trolls] RageAura is Normal.");

    internal static readonly Tunable<bool> RageAuraThroughWalls = new("TrollTamed", "RageAuraThroughWalls", false,
        "2026-12-12: the outline of a raging troll shows through walls and hills (off = only where you can see the " +
        "troll).");

    internal static readonly Tunable<float> RageAuraPulse = new("TrollTamed", "RageAuraPulse", 0.15f, 0f, 0.5f,
        "2026-12-12: how much the outline and the light pulse (0 = steady, 0.5 = strong flicker).");

    internal static readonly Tunable<float> RageAuraPulseSpeed = new("TrollTamed", "RageAuraPulseSpeed", 6f, 0f, 20f,
        "2026-12-12: how fast the outline and the light pulse (0 = no pulse).");

    internal static readonly Tunable<bool> RageAuraPreview = new("TrollTamed", "RageAuraPreview", false,
        "2026-12-12: switch on to get a tame troll 8 m in front of you that stays enraged, so you can change the " +
        "RageAura values and see the glow at once. Switch off to remove it again.");

    /// [Trolls] RageAura (F6): how strong the red outline of a raging troll is (user 2026-12-12: players can reduce it
    /// to 2 px or switch it off). The width of Normal is the RageAuraWidth Tunable.
    internal static ConfigEntry<RageAuraLook> RageAura { get; set; }

    /// The outline width in screen pixels for this frame: Off 0, Thin 2, Normal RageAuraWidth.
    internal static float RageOutlineWidth
    {
        get
        {
            RageAuraLook look = RageAura == null ? RageAuraLook.Normal : RageAura.Value;
            if (look == RageAuraLook.Off)
            {
                return 0f;
            }

            return look == RageAuraLook.Thin ? Math.Min(ThinPixels, RageAuraWidth.Value) : RageAuraWidth.Value;
        }
    }

    internal static void BindRageAura(ConfigFile c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ModSettings.BindRageAura", RuleLog.StatusSeconds, $"ModSettings.BindRageAura(c={c})");
        }

        RageAura = c.Bind("Trolls", "RageAura", RageAuraLook.Normal,
            "The red outline around a raging troll. Normal: 4 px wide. Thin: 2 px. Off: no outline.");
    }
}
