using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Core;
using KydlCore.Common;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the TrollsCombat feature, declared here; each one only forwards to the feature's own method
// (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests checks the targets still exist in the game.

// PlayerPieceGuard.GuardDamage (Features/Trolls/Combat/Infrastructure/PlayerPieceGuard.cs)
[HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage))]
internal static class PlayerPieceGuard_GuardDamage
{
    private static bool Prefix(WearNTear __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("PlayerPieceGuard_GuardDamage.Prefix", 2d)) ModLog.Every("PlayerPieceGuard_GuardDamage.Prefix", 2d, $"PlayerPieceGuard_GuardDamage.Prefix(__instance={__instance}, hit={hit})");
        { var returnedAt19 = PlayerPieceGuard.GuardDamage.Prefix(__instance, hit); if (RuleLog.IsOn() && ModLog.IsDue("PlayerPieceGuard_GuardDamage.Prefix:19", 2d)) ModLog.Every("PlayerPieceGuard_GuardDamage.Prefix:19", 2d, $"PlayerPieceGuard_GuardDamage.Prefix: returns {returnedAt19} (line 19)"); return returnedAt19; }
    }
}

// TrollDefend.PlayerHit (Features/Trolls/Combat/Infrastructure/TrollDefend.cs)
[HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
internal static class TrollDefend_PlayerHit
{
    private static void Postfix(Character __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDefend_PlayerHit.Postfix", 2d)) ModLog.Every("TrollDefend_PlayerHit.Postfix", 2d, $"TrollDefend_PlayerHit.Postfix(__instance={__instance}, hit={hit})");
        TrollDefend.PlayerHit.Postfix(__instance, hit);
    }
}

// TrollFarmHits (Features/Trolls/Combat/Infrastructure/TrollFarmHits.cs)
[HarmonyPatch]
internal static class TrollFarmHitsHook
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"TrollFarmHitsHook.TargetMethods: entered (tick {System.Environment.TickCount})");
        { var returnedAt41 = TrollFarmHits.TargetMethods(); if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmHitsHook.TargetMethods:41", 2d)) ModLog.Every("TrollFarmHitsHook.TargetMethods:41", 2d, $"TrollFarmHitsHook.TargetMethods: returns {returnedAt41} (line 41)"); return returnedAt41; }
    }

    private static void Prefix(object __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmHitsHook.Prefix", 2d)) ModLog.Every("TrollFarmHitsHook.Prefix", 2d, $"TrollFarmHitsHook.Prefix(__instance={__instance}, hit={hit})");
        TrollFarmHits.Prefix(__instance, hit);
    }
}

// TrollNoHit.NoSwing (Features/Trolls/Combat/Infrastructure/TrollNoHit.cs)
[HarmonyPatch(typeof(Humanoid), nameof(Humanoid.StartAttack))]
internal static class TrollNoHit_NoSwing
{
    private static bool Prefix(Humanoid __instance, ref bool __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollNoHit_NoSwing.Prefix", 2d)) ModLog.Every("TrollNoHit_NoSwing.Prefix", 2d, $"TrollNoHit_NoSwing.Prefix(__instance={__instance}, __result={__result})");
        { var returnedAt58 = TrollNoHit.NoSwing.Prefix(__instance, ref __result); if (RuleLog.IsOn() && ModLog.IsDue("TrollNoHit_NoSwing.Prefix:58", 2d)) ModLog.Every("TrollNoHit_NoSwing.Prefix:58", 2d, $"TrollNoHit_NoSwing.Prefix: returns {returnedAt58} (line 58)"); return returnedAt58; }
    }
}

// TrollWalls.WallHit (Features/Trolls/Combat/Infrastructure/TrollWalls.cs)
[HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage))]
internal static class TrollWalls_WallHit
{
    private static void Prefix(WearNTear __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollWalls_WallHit.Prefix", 2d)) ModLog.Every("TrollWalls_WallHit.Prefix", 2d, $"TrollWalls_WallHit.Prefix(__instance={__instance}, hit={hit})");
        TrollWalls.WallHit.Prefix(__instance, hit);
    }
}
