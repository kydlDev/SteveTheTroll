using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Infrastructure;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the Costume feature, declared here; each one only forwards to the
// feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// ClubBreaks (Features/Costume/Infrastructure/ClubBreaks.cs)
[HarmonyPatch]
internal static class ClubBreaksHook
{
    internal static IEnumerable<MethodBase> TargetMethods()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ClubBreaksHook.TargetMethods: entered (tick {Environment.TickCount})");
        }

        {
            IEnumerable<MethodBase> targetMethods = ClubBreaks.TargetMethods();
            if (RuleLog.IsOn() && ModLog.IsDue("ClubBreaksHook.TargetMethods:19", 2d))
            {
                ModLog.Every("ClubBreaksHook.TargetMethods:19", 2d,
                    $"ClubBreaksHook.TargetMethods: returns {targetMethods} (line 19)");
            }

            return targetMethods;
        }
    }

    internal static void Prefix(object __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("ClubBreaksHook.Prefix", 2d))
        {
            ModLog.Every("ClubBreaksHook.Prefix", 2d, $"ClubBreaksHook.Prefix(__instance={__instance}, hit={hit})");
        }

        ClubBreaks.Prefix(__instance, hit);
    }
}

// RecipeUnlockPatch (Features/Costume/Infrastructure/RecipeUnlockPatch.cs)
[HarmonyPatch(typeof(Player), "HaveRequirementItems")]
internal static class RecipeUnlockPatchHook
{
    internal static void Postfix(Player __instance, Recipe piece, bool discover, ref bool __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatchHook.Postfix", 2d))
        {
            ModLog.Every("RecipeUnlockPatchHook.Postfix", 2d,
                $"RecipeUnlockPatchHook.Postfix(__instance={__instance}, piece={piece}, discover={discover}, " +
                $"__result={__result})");
        }

        RecipeUnlockPatch.Postfix(__instance, piece, discover, ref __result);
    }
}

// SetCarryPatch (Features/Costume/Infrastructure/SetCarryPatch.cs)
[HarmonyPatch(typeof(Player), nameof(Player.GetMaxCarryWeight))]
internal static class SetCarryPatchHook
{
    internal static void Postfix(Player __instance, ref float __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SetCarryPatchHook.Postfix", 2d))
        {
            ModLog.Every("SetCarryPatchHook.Postfix", 2d,
                $"SetCarryPatchHook.Postfix(__instance={__instance}, __result={__result})");
        }

        SetCarryPatch.Postfix(__instance, ref __result);
    }
}

// SetTooltipPatch (Features/Costume/Infrastructure/SetTooltipPatch.cs)
[HarmonyPatch(typeof(SE_Stats), nameof(SE_Stats.GetTooltipString))]
internal static class SetTooltipPatchHook
{
    internal static void Postfix(SE_Stats __instance, ref string __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SetTooltipPatchHook.Postfix", 2d))
        {
            ModLog.Every("SetTooltipPatchHook.Postfix", 2d,
                $"SetTooltipPatchHook.Postfix(__instance={__instance}, __result={__result})");
        }

        SetTooltipPatch.Postfix(__instance, ref __result);
    }
}

// SlipperSetSecretPatch (Features/Costume/Infrastructure/SetTooltipPatch.cs)
[HarmonyPatch]
internal static class SlipperSetSecretPatchHook
{
    internal static IEnumerable<MethodBase> TargetMethods()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SlipperSetSecretPatchHook.TargetMethods: entered (tick {Environment.TickCount})");
        }

        {
            IEnumerable<MethodBase> targetMethods = SlipperSetSecretPatch.TargetMethods();
            if (RuleLog.IsOn() && ModLog.IsDue("SlipperSetSecretPatchHook.TargetMethods:69", 2d))
            {
                ModLog.Every("SlipperSetSecretPatchHook.TargetMethods:69", 2d,
                    $"SlipperSetSecretPatchHook.TargetMethods: returns {targetMethods} (line 69)");
            }

            return targetMethods;
        }
    }

    internal static void Prefix(ItemDrop.ItemData item, out StatusEffect __state)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperSetSecretPatchHook.Prefix", 2d))
        {
            ModLog.Every("SlipperSetSecretPatchHook.Prefix", 2d, $"SlipperSetSecretPatchHook.Prefix(item={item})");
        }

        SlipperSetSecretPatch.Prefix(item, out __state);
    }

    internal static void Finalizer(ItemDrop.ItemData item, StatusEffect __state)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperSetSecretPatchHook.Finalizer", 2d))
        {
            ModLog.Every("SlipperSetSecretPatchHook.Finalizer", 2d,
                $"SlipperSetSecretPatchHook.Finalizer(item={item}, __state={__state})");
        }

        SlipperSetSecretPatch.Finalizer(item, __state);
    }
}

// CostumeUnlock.Equip (Features/Costume/Infrastructure/CostumeUnlock.cs) - T-201
[HarmonyPatch(typeof(Humanoid), nameof(Humanoid.EquipItem))]
internal static class CostumeUnlock_Equip
{
    internal static void Postfix(Humanoid __instance, ItemDrop.ItemData item, bool __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeUnlock_Equip.Postfix", 2d))
        {
            ModLog.Every("CostumeUnlock_Equip.Postfix", 2d,
                $"CostumeUnlock_Equip.Postfix(__instance={__instance}, item={item}, __result={__result})");
        }

        CostumeUnlock.Equip.Postfix(__instance, item, __result);
    }
}
