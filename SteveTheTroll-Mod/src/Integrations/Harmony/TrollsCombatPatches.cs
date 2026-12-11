using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the TrollsCombat feature, declared here; each one only forwards to the
// feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// PlayerPieceGuard.GuardDamage (Features/Trolls/Combat/Infrastructure/PlayerPieceGuard.cs)
[HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage))]
internal static class PlayerPieceGuard_GuardDamage
{
    internal static bool Prefix(WearNTear __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("PlayerPieceGuard_GuardDamage.Prefix", 2d))
        {
            ModLog.Every("PlayerPieceGuard_GuardDamage.Prefix", 2d,
                $"PlayerPieceGuard_GuardDamage.Prefix(__instance={__instance}, hit={hit})");
        }

        {
            bool prefix = PlayerPieceGuard.GuardDamage.Prefix(__instance, hit);
            if (RuleLog.IsOn() && ModLog.IsDue("PlayerPieceGuard_GuardDamage.Prefix:19", 2d))
            {
                ModLog.Every("PlayerPieceGuard_GuardDamage.Prefix:19", 2d,
                    $"PlayerPieceGuard_GuardDamage.Prefix: returns {prefix} (line 19)");
            }

            return prefix;
        }
    }
}

// TrollDefend.PlayerHit (Features/Trolls/Combat/Infrastructure/TrollDefend.cs)
[HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
internal static class TrollDefend_PlayerHit
{
    internal static void Postfix(Character __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDefend_PlayerHit.Postfix", 2d))
        {
            ModLog.Every("TrollDefend_PlayerHit.Postfix", 2d,
                $"TrollDefend_PlayerHit.Postfix(__instance={__instance}, hit={hit})");
        }

        TrollDefend.PlayerHit.Postfix(__instance, hit);
    }
}

// TrollFarmHits (Features/Trolls/Combat/Infrastructure/TrollFarmHits.cs)
[HarmonyPatch]
internal static class TrollFarmHitsHook
{
    internal static IEnumerable<MethodBase> TargetMethods()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmHitsHook.TargetMethods: entered (tick {Environment.TickCount})");
        }

        {
            IEnumerable<MethodBase> targetMethods = TrollFarmHits.TargetMethods();
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmHitsHook.TargetMethods:41", 2d))
            {
                ModLog.Every("TrollFarmHitsHook.TargetMethods:41", 2d,
                    $"TrollFarmHitsHook.TargetMethods: returns {targetMethods} (line 41)");
            }

            return targetMethods;
        }
    }

    internal static void Prefix(object __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmHitsHook.Prefix", 2d))
        {
            ModLog.Every("TrollFarmHitsHook.Prefix", 2d,
                $"TrollFarmHitsHook.Prefix(__instance={__instance}, hit={hit})");
        }

        TrollFarmHits.Prefix(__instance, hit);
    }
}

// TrollNoHit.NoSwing (Features/Trolls/Combat/Infrastructure/TrollNoHit.cs)
[HarmonyPatch(typeof(Humanoid), nameof(Humanoid.StartAttack))]
internal static class TrollNoHit_NoSwing
{
    internal static bool Prefix(Humanoid __instance, ref bool __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollNoHit_NoSwing.Prefix", 2d))
        {
            ModLog.Every("TrollNoHit_NoSwing.Prefix", 2d,
                $"TrollNoHit_NoSwing.Prefix(__instance={__instance}, __result={__result})");
        }

        {
            bool prefix = TrollNoHit.NoSwing.Prefix(__instance, ref __result);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollNoHit_NoSwing.Prefix:58", 2d))
            {
                ModLog.Every("TrollNoHit_NoSwing.Prefix:58", 2d,
                    $"TrollNoHit_NoSwing.Prefix: returns {prefix} (line 58)");
            }

            return prefix;
        }
    }
}

// TrollWalls.WallHit (Features/Trolls/Combat/Infrastructure/TrollWalls.cs)
[HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage))]
internal static class TrollWalls_WallHit
{
    internal static void Prefix(WearNTear __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollWalls_WallHit.Prefix", 2d))
        {
            ModLog.Every("TrollWalls_WallHit.Prefix", 2d,
                $"TrollWalls_WallHit.Prefix(__instance={__instance}, hit={hit})");
        }

        TrollWalls.WallHit.Prefix(__instance, hit);
    }
}
