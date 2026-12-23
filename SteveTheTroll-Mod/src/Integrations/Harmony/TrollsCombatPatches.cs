// TrollsCombatPatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the TrollsCombat feature, declared ...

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
        if (RuleLog.IsOn() && RuleLog.Due("PlayerPieceGuard_GuardDamage.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PlayerPieceGuard_GuardDamage.Prefix", RuleLog.StatusSeconds,
                $"PlayerPieceGuard_GuardDamage.Prefix(__instance={__instance}, hit={hit})");
        }

        bool prefix = PlayerPieceGuard.GuardDamage.Prefix(__instance, hit);
        if (RuleLog.IsOn() && RuleLog.Due("PlayerPieceGuard_GuardDamage.Prefix:19", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PlayerPieceGuard_GuardDamage.Prefix:19", RuleLog.StatusSeconds,
                $"PlayerPieceGuard_GuardDamage.Prefix: returns {prefix}");
        }

        return prefix;
    }
}

// TrollDefend.PlayerHit (Features/Trolls/Combat/Infrastructure/TrollDefend.cs)
[HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
internal static class TrollDefend_PlayerHit
{
    internal static void Postfix(Character __instance, HitData hit)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDefend_PlayerHit.Postfix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDefend_PlayerHit.Postfix", RuleLog.StatusSeconds,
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

        IEnumerable<MethodBase> targetMethods = TrollFarmHits.TargetMethods();
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarmHitsHook.TargetMethods:41", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmHitsHook.TargetMethods:41", RuleLog.StatusSeconds,
                $"TrollFarmHitsHook.TargetMethods: returns {targetMethods}");
        }

        return targetMethods;
    }

    internal static void Prefix(object __instance, HitData hit)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarmHitsHook.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmHitsHook.Prefix", RuleLog.StatusSeconds,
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
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit_NoSwing.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit_NoSwing.Prefix", RuleLog.StatusSeconds,
                $"TrollNoHit_NoSwing.Prefix(__instance={__instance}, __result={__result})");
        }

        bool prefix = TrollNoHit.NoSwing.Prefix(__instance, ref __result);
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit_NoSwing.Prefix:58", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit_NoSwing.Prefix:58", RuleLog.StatusSeconds,
                $"TrollNoHit_NoSwing.Prefix: returns {prefix}");
        }

        return prefix;
    }
}

// TrollWalls.WallHit (Features/Trolls/Combat/Infrastructure/TrollWalls.cs)
[HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage))]
internal static class TrollWalls_WallHit
{
    internal static void Prefix(WearNTear __instance, HitData hit)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollWalls_WallHit.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWalls_WallHit.Prefix", RuleLog.StatusSeconds,
                $"TrollWalls_WallHit.Prefix(__instance={__instance}, hit={hit})");
        }

        TrollWalls.WallHit.Prefix(__instance, hit);
    }
}
