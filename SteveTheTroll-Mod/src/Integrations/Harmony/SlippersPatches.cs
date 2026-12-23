// SlippersPatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the Slippers feature, declared here; ...

using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Slippers.Infrastructure;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the Slippers feature, declared here; each one only forwards to the
// feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// SlipperVisualPatch (Features/Slippers/Infrastructure/SlipperItem.cs)
[HarmonyPatch(typeof(VisEquipment), "SetUtilityEquipped")]
internal static class SlipperVisualPatchHook
{
    internal static void Postfix(VisEquipment __instance, int hash)
    {
        if (RuleLog.IsOn() && RuleLog.Due("SlipperVisualPatchHook.Postfix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperVisualPatchHook.Postfix", RuleLog.StatusSeconds,
                $"SlipperVisualPatchHook.Postfix(__instance={__instance}, hash={hash})");
        }

        SlipperVisualPatch.Postfix(__instance, hash);
    }
}

// SlipperStatsPatch.BodyArmor (Features/Slippers/Infrastructure/SlipperStatsPatch.cs)
[HarmonyPatch(typeof(Player), nameof(Player.GetBodyArmor))]
internal static class SlipperStatsPatch_BodyArmor
{
    internal static void Postfix(Player __instance, ref float __result)
    {
        if (RuleLog.IsOn() && RuleLog.Due("SlipperStatsPatch_BodyArmor.Postfix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperStatsPatch_BodyArmor.Postfix", RuleLog.StatusSeconds,
                $"SlipperStatsPatch_BodyArmor.Postfix(__instance={__instance}, __result={__result})");
        }

        SlipperStatsPatch.BodyArmor.Postfix(__instance, ref __result);
    }
}

// SlipperStatsPatch.ArmorDamageMods (Features/Slippers/Infrastructure/SlipperStatsPatch.cs)
[HarmonyPatch(typeof(Player), "ApplyArmorDamageMods")]
internal static class SlipperStatsPatch_ArmorDamageMods
{
    internal static void Postfix(Player __instance, ref HitData.DamageModifiers mods)
    {
        if (RuleLog.IsOn() && RuleLog.Due("SlipperStatsPatch_ArmorDamageMods.Postfix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperStatsPatch_ArmorDamageMods.Postfix", RuleLog.StatusSeconds,
                $"SlipperStatsPatch_ArmorDamageMods.Postfix(__instance={__instance}, mods={mods})");
        }

        SlipperStatsPatch.ArmorDamageMods.Postfix(__instance, ref mods);
    }
}

// SlipperStatsPatch.Tooltip (Features/Slippers/Infrastructure/SlipperStatsPatch.cs)
[HarmonyPatch(typeof(ItemDrop.ItemData), nameof(ItemDrop.ItemData.GetTooltip), typeof(ItemDrop.ItemData), typeof(int),
    typeof(bool), typeof(float), typeof(int), typeof(bool))]
internal static class SlipperStatsPatch_Tooltip
{
    internal static void Postfix(ItemDrop.ItemData item, int qualityLevel, float worldLevel, ref string __result)
    {
        if (RuleLog.IsOn() && RuleLog.Due("SlipperStatsPatch_Tooltip.Postfix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperStatsPatch_Tooltip.Postfix", RuleLog.StatusSeconds,
                $"SlipperStatsPatch_Tooltip.Postfix(item={item}, qualityLevel={qualityLevel}, " +
                $"worldLevel={worldLevel}, __result={__result})");
        }

        SlipperStatsPatch.Tooltip.Postfix(item, qualityLevel, worldLevel, ref __result);
    }
}

// SlipperUpgradeCostPatch.GetAmount (Features/Slippers/Infrastructure/SlipperUpgradeCostPatch.cs)
[HarmonyPatch(typeof(Piece.Requirement), nameof(Piece.Requirement.GetAmount))]
internal static class SlipperUpgradeCostPatch_GetAmount
{
    internal static void Postfix(Piece.Requirement __instance, int qualityLevel, ref int __result)
    {
        if (RuleLog.IsOn() && RuleLog.Due("SlipperUpgradeCostPatch_GetAmount.Postfix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperUpgradeCostPatch_GetAmount.Postfix", RuleLog.StatusSeconds,
                $"SlipperUpgradeCostPatch_GetAmount.Postfix(__instance={__instance}, qualityLevel={qualityLevel}, " +
                $"__result={__result})");
        }

        SlipperUpgradeCostPatch.GetAmount.Postfix(__instance, qualityLevel, ref __result);
    }
}
