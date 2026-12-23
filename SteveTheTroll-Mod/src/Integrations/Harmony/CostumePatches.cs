// CostumePatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the Costume feature, declared here; ...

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

        IEnumerable<MethodBase> targetMethods = ClubBreaks.TargetMethods();
        if (RuleLog.IsOn() && ModLog.IsDue("ClubBreaksHook.TargetMethods:19", RuleLog.StatusSeconds))
        {
            ModLog.Every("ClubBreaksHook.TargetMethods:19", RuleLog.StatusSeconds,
                $"ClubBreaksHook.TargetMethods: returns {targetMethods}");
        }

        return targetMethods;
    }

    internal static void Prefix(object __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("ClubBreaksHook.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("ClubBreaksHook.Prefix", RuleLog.StatusSeconds, $"ClubBreaksHook.Prefix(__instance={__instance}, hit={hit})");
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
        if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatchHook.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("RecipeUnlockPatchHook.Postfix", RuleLog.StatusSeconds,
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
        if (RuleLog.IsOn() && ModLog.IsDue("SetCarryPatchHook.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("SetCarryPatchHook.Postfix", RuleLog.StatusSeconds,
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
        if (RuleLog.IsOn() && ModLog.IsDue("SetTooltipPatchHook.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("SetTooltipPatchHook.Postfix", RuleLog.StatusSeconds,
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

        IEnumerable<MethodBase> targetMethods = SlipperSetSecretPatch.TargetMethods();
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperSetSecretPatchHook.TargetMethods:69", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperSetSecretPatchHook.TargetMethods:69", RuleLog.StatusSeconds,
                $"SlipperSetSecretPatchHook.TargetMethods: returns {targetMethods}");
        }

        return targetMethods;
    }

    internal static void Prefix(ItemDrop.ItemData item, out StatusEffect __state)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperSetSecretPatchHook.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperSetSecretPatchHook.Prefix", RuleLog.StatusSeconds, $"SlipperSetSecretPatchHook.Prefix(item={item})");
        }

        SlipperSetSecretPatch.Prefix(item, out __state);
    }

    internal static void Finalizer(ItemDrop.ItemData item, StatusEffect __state)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperSetSecretPatchHook.Finalizer", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperSetSecretPatchHook.Finalizer", RuleLog.StatusSeconds,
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
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeUnlock_Equip.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeUnlock_Equip.Postfix", RuleLog.StatusSeconds,
                $"CostumeUnlock_Equip.Postfix(__instance={__instance}, item={item}, __result={__result})");
        }

        CostumeUnlock.Equip.Postfix(__instance, item, __result);
    }
}
