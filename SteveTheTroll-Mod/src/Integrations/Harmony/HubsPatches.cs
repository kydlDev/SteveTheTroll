// HubsPatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the Hubs feature, declared here; each ...

using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Presentation.Map;
using UnityEngine;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the Hubs feature, declared here; each one only forwards to the
// feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// HubPlacement.Visible (Features/Hubs/Infrastructure/HubPlacement.cs)
[HarmonyPatch(typeof(Player), nameof(Player.HaveRequirements), typeof(Piece), typeof(Player.RequirementMode))]
internal static class HubPlacement_Visible
{
    internal static void Postfix(Player __instance, Piece piece, Player.RequirementMode mode, ref bool __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement_Visible.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubPlacement_Visible.Postfix", RuleLog.StatusSeconds,
                $"HubPlacement_Visible.Postfix(__instance={__instance}, piece={piece}, mode={mode}, " +
                $"__result={__result})");
        }

        HubPlacement.Visible.Postfix(__instance, piece, mode, ref __result);
    }
}

// HubPlacement.Place (Features/Hubs/Infrastructure/HubPlacement.cs)
[HarmonyPatch(typeof(Player), "PlacePiece")]
internal static class HubPlacement_Place
{
    internal static bool Prefix(Player __instance, Piece piece, Vector3 pos)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement_Place.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubPlacement_Place.Prefix", RuleLog.StatusSeconds,
                $"HubPlacement_Place.Prefix(__instance={__instance}, piece={piece}, pos={pos})");
        }

        bool prefix = HubPlacement.Place.Prefix(__instance, piece, pos);
        if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement_Place.Prefix:30", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubPlacement_Place.Prefix:30", RuleLog.StatusSeconds,
                $"HubPlacement_Place.Prefix: returns {prefix}");
        }

        return prefix;
    }
}

// 2026-11-06 (user: players cannot remove hub map pins): the game's RemovePin (right-click on a pin) does nothing for a
// hub pin; HubMapPins removes it itself when the hub is gone.
[HarmonyPatch(typeof(Minimap), nameof(Minimap.RemovePin), typeof(Minimap.PinData))]
internal static class HubsPatch_KeepHubPins
{
    internal static bool Prefix(Minimap.PinData pin)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubsPatch_KeepHubPins.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubsPatch_KeepHubPins.Prefix", RuleLog.StatusSeconds, $"HubsPatch_KeepHubPins.Prefix(pin={pin})");
        }

        bool prefix = HubMapPins.Removing || !HubMapPins.IsHubPin(pin);
        if (RuleLog.IsOn() && ModLog.IsDue("HubsPatch_KeepHubPins.Prefix:41", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubsPatch_KeepHubPins.Prefix:41", RuleLog.StatusSeconds,
                $"HubsPatch_KeepHubPins.Prefix: returns {prefix}");
        }

        return prefix;
    }
}
