// TrollsWaterPatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the TrollsWater feature, declared here; ...

using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Water.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the TrollsWater feature, declared here; each one only forwards to the
// feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// TrollWaterKeep.KeepAway (Features/Trolls/Water/Infrastructure/TrollWaterKeep.cs)
[HarmonyPatch(typeof(BaseAI), "Follow")]
internal static class TrollWaterKeep_KeepAway
{
    internal static bool Prefix(BaseAI __instance, GameObject go, float dt)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollWaterKeep_KeepAway.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWaterKeep_KeepAway.Prefix", RuleLog.StatusSeconds,
                $"TrollWaterKeep_KeepAway.Prefix(__instance={__instance}, go={go}, dt={dt})");
        }

        bool prefix = TrollWaterKeep.KeepAway.Prefix(__instance, go, dt);
        if (RuleLog.IsOn() && RuleLog.Due("TrollWaterKeep_KeepAway.Prefix:18", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWaterKeep_KeepAway.Prefix:18", RuleLog.StatusSeconds,
                $"TrollWaterKeep_KeepAway.Prefix: returns {prefix}");
        }

        return prefix;
    }
}

// TrollWaterKeep.NoShipDamage (Features/Trolls/Water/Infrastructure/TrollWaterKeep.cs)
[HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage))]
internal static class TrollWaterKeep_NoShipDamage
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(WearNTear __instance, HitData hit)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollWaterKeep_NoShipDamage.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWaterKeep_NoShipDamage.Prefix", RuleLog.StatusSeconds,
                $"TrollWaterKeep_NoShipDamage.Prefix(__instance={__instance}, hit={hit})");
        }

        bool prefix = TrollWaterKeep.NoShipDamage.Prefix(__instance, hit);
        if (RuleLog.IsOn() && RuleLog.Due("TrollWaterKeep_NoShipDamage.Prefix:30", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWaterKeep_NoShipDamage.Prefix:30", RuleLog.StatusSeconds,
                $"TrollWaterKeep_NoShipDamage.Prefix: returns {prefix}");
        }

        return prefix;
    }
}
