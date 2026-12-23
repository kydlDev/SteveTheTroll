// TestingPatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the Testing feature, declared here; ...

using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Testing.TestHooks;
using UnityEngine;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the Testing feature, declared here; each one only forwards to the
// feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// TreeDamageLog (Testing/TestHooks/TreeDamageLog.cs)
[HarmonyPatch(typeof(TreeBase), "RPC_Damage")]
internal static class TreeDamageLog_Patch
{
    internal static void Prefix(TreeBase __instance, HitData hit)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TreeDamageLog_Patch.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TreeDamageLog_Patch.Prefix", RuleLog.StatusSeconds,
                $"TreeDamageLog_Patch.Prefix(__instance={__instance}, hit={hit})");
        }

        TreeDamageLog.Prefix(__instance, hit);
    }
}

// CombatTestHooks.HoldStill (Testing/TestHooks/CombatTestHooks.Part2.cs) - after every other UpdateAI postfix
// (TrollFarming steers in one)
[HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
internal static class CombatTestHooks_HoldStill
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(MonsterAI __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("CombatTestHooks_HoldStill.Postfix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CombatTestHooks_HoldStill.Postfix", RuleLog.StatusSeconds,
                $"CombatTestHooks_HoldStill.Postfix(__instance={__instance})");
        }

        CombatTestHooks.HoldStill(__instance);
    }
}

// MobSpawnBlock (Testing/TestHooks/MobSpawnBlock.cs) - skips the game's own creature spawns near the player while a
// test has armed it (stt.keepMobsClear); the prefix returns false = no spawn
[HarmonyPatch(typeof(SpawnSystem), "Spawn")]
internal static class MobSpawnBlock_Patch
{
    internal static bool Prefix(SpawnSystem.SpawnData critter, Vector3 spawnPoint)
    {
        if (RuleLog.IsOn() && RuleLog.Due("MobSpawnBlock_Patch.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("MobSpawnBlock_Patch.Prefix", RuleLog.StatusSeconds,
                $"MobSpawnBlock_Patch.Prefix(critter={critter}, spawnPoint={spawnPoint})");
        }

        bool allows = MobSpawnBlock.Allows(critter, spawnPoint);
        if (RuleLog.IsOn() && RuleLog.Due("MobSpawnBlock_Patch.Prefix:41", RuleLog.StatusSeconds))
        {
            RuleLog.Every("MobSpawnBlock_Patch.Prefix:41", RuleLog.StatusSeconds,
                $"MobSpawnBlock_Patch.Prefix: returns {allows}");
        }

        return allows;
    }
}

// MobSpawnBlock.ReportAppeared (D-207 diagnostics): while the block is armed, every creature that comes into being
// within the radius is logged with the call chain that created it
[HarmonyPatch(typeof(Character), "Awake")]
internal static class MobSpawnBlock_Appeared
{
    internal static void Postfix(Character __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("MobSpawnBlock_Appeared.Postfix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("MobSpawnBlock_Appeared.Postfix", RuleLog.StatusSeconds,
                $"MobSpawnBlock_Appeared.Postfix(__instance={__instance})");
        }

        MobSpawnBlock.ReportAppeared(__instance);
    }
}

// RecoveryTestHooks.CountWallHits (Testing/TestHooks/RecoveryTestHooks.cs)
[HarmonyPatch(typeof(WearNTear), "RPC_Damage")]
internal static class RecoveryTestHooks_CountWallHits
{
    internal static void Prefix(WearNTear __instance, HitData hit)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RecoveryTestHooks_CountWallHits.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryTestHooks_CountWallHits.Prefix", RuleLog.StatusSeconds,
                $"RecoveryTestHooks_CountWallHits.Prefix(__instance={__instance}, hit={hit})");
        }

        RecoveryTestHooks.CountWallHits.Prefix(__instance, hit);
    }
}
