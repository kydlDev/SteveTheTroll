using HarmonyLib;
using SteveTheTroll.Features.Trolls.Water.Infrastructure;
using UnityEngine;
using SteveTheTroll.Core;
using KydlCore.Common;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the TrollsWater feature, declared here; each one only forwards to the feature's own method
// (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests checks the targets still exist in the game.

// TrollWaterKeep.KeepAway (Features/Trolls/Water/Infrastructure/TrollWaterKeep.cs)
[HarmonyPatch(typeof(BaseAI), "Follow")]
internal static class TrollWaterKeep_KeepAway
{
    private static bool Prefix(BaseAI __instance, GameObject go, float dt)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep_KeepAway.Prefix", 2d)) ModLog.Every("TrollWaterKeep_KeepAway.Prefix", 2d, $"TrollWaterKeep_KeepAway.Prefix(__instance={__instance}, go={go}, dt={dt})");
        { var returnedAt18 = TrollWaterKeep.KeepAway.Prefix(__instance, go, dt); if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep_KeepAway.Prefix:18", 2d)) ModLog.Every("TrollWaterKeep_KeepAway.Prefix:18", 2d, $"TrollWaterKeep_KeepAway.Prefix: returns {returnedAt18} (line 18)"); return returnedAt18; }
    }
}

// TrollWaterKeep.NoShipDamage (Features/Trolls/Water/Infrastructure/TrollWaterKeep.cs)
[HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage))]
internal static class TrollWaterKeep_NoShipDamage
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(WearNTear __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep_NoShipDamage.Prefix", 2d)) ModLog.Every("TrollWaterKeep_NoShipDamage.Prefix", 2d, $"TrollWaterKeep_NoShipDamage.Prefix(__instance={__instance}, hit={hit})");
        { var returnedAt30 = TrollWaterKeep.NoShipDamage.Prefix(__instance, hit); if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep_NoShipDamage.Prefix:30", 2d)) ModLog.Every("TrollWaterKeep_NoShipDamage.Prefix:30", 2d, $"TrollWaterKeep_NoShipDamage.Prefix: returns {returnedAt30} (line 30)"); return returnedAt30; }
    }
}
