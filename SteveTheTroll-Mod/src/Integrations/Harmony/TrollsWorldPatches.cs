// TrollsWorldPatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the TrollsWorld feature, declared here; ...

using System;
using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the TrollsWorld feature, declared here; each one only forwards to the
// feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// TrollSpawnBoost.SpawnList (Features/Trolls/World/Infrastructure/TrollSpawnBoost.cs)
[HarmonyPatch(typeof(SpawnSystem), "UpdateSpawnList")]
internal static class TrollSpawnBoost_SpawnList
{
    internal static void Prefix(SpawnSystem __instance, List<SpawnSystem.SpawnData> spawners, bool eventSpawners)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSpawnBoost_SpawnList.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollSpawnBoost_SpawnList.Prefix", RuleLog.StatusSeconds,
                $"TrollSpawnBoost_SpawnList.Prefix(__instance={__instance}, spawners={spawners}, " +
                $"eventSpawners={eventSpawners})");
        }

        TrollSpawnBoost.SpawnList.Prefix(__instance, spawners, eventSpawners);
    }

    internal static void Finalizer()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollSpawnBoost_SpawnList.Finalizer: entered (tick {Environment.TickCount})");
        }

        TrollSpawnBoost.SpawnList.Finalizer();
    }
}

// TrollSpawnBoost.SpawnRing (Features/Trolls/World/Infrastructure/TrollSpawnBoost.cs)
[HarmonyPatch(typeof(SpawnSystem), "IsSpawnPointGood")]
internal static class TrollSpawnBoost_SpawnRing
{
    internal static void Postfix(SpawnSystem.SpawnData spawn, ref Vector3 spawnPoint, ref bool __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSpawnBoost_SpawnRing.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollSpawnBoost_SpawnRing.Postfix", RuleLog.StatusSeconds,
                $"TrollSpawnBoost_SpawnRing.Postfix(spawn={spawn}, spawnPoint={spawnPoint}, __result={__result})");
        }

        TrollSpawnBoost.SpawnRing.Postfix(spawn, ref spawnPoint, ref __result);
    }
}

// TrollSpawnBoost.SpawnOne (Features/Trolls/World/Infrastructure/TrollSpawnBoost.cs)
[HarmonyPatch(typeof(SpawnSystem), "Spawn")]
internal static class TrollSpawnBoost_SpawnOne
{
    internal static void Prefix(SpawnSystem.SpawnData critter, Vector3 spawnPoint)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSpawnBoost_SpawnOne.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollSpawnBoost_SpawnOne.Prefix", RuleLog.StatusSeconds,
                $"TrollSpawnBoost_SpawnOne.Prefix(critter={critter}, spawnPoint={spawnPoint})");
        }

        TrollSpawnBoost.SpawnOne.Prefix(critter, spawnPoint);
    }
}

// TrollSpawnBoost.LogForBoosted (Features/Trolls/World/Infrastructure/TrollSpawnBoost.cs)
[HarmonyPatch(typeof(Humanoid), nameof(Humanoid.GiveDefaultItems))]
internal static class TrollSpawnBoost_LogForBoosted
{
    internal static void Prefix(Humanoid __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSpawnBoost_LogForBoosted.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollSpawnBoost_LogForBoosted.Prefix", RuleLog.StatusSeconds,
                $"TrollSpawnBoost_LogForBoosted.Prefix(__instance={__instance})");
        }

        TrollSpawnBoost.LogForBoosted.Prefix(__instance);
    }
}

// TrollZones.Create (Features/Trolls/World/Infrastructure/TrollZones.cs)
[HarmonyPatch(typeof(ZNetScene), "CreateObjects")]
internal static class TrollZones_Create
{
    internal static void Postfix()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones_Create.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones_Create.Postfix", RuleLog.StatusSeconds,
                $"TrollZones_Create.Postfix: entered (tick {Environment.TickCount})");
        }

        TrollZones.Create.Postfix();
    }

    internal static void Prefix(List<ZDO> currentNearObjects)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones_Create.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones_Create.Prefix", RuleLog.StatusSeconds,
                $"TrollZones_Create.Prefix(currentNearObjects={currentNearObjects})");
        }

        TrollZones.Create.Prefix(currentNearObjects);
    }
}
