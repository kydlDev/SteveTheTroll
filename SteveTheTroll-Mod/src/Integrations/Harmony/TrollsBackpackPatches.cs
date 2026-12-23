// TrollsBackpackPatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the TrollsBackpack feature, declared ...

using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the TrollsBackpack feature, declared here; each one only forwards to
// the feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// BackpackDeath (Features/Trolls/Backpack/Infrastructure/BackpackDeath.cs)
[HarmonyPatch(typeof(Tameable), "OnDeath")]
internal static class BackpackDeathHook
{
    internal static void Prefix(Tameable __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackDeathHook.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackDeathHook.Prefix", RuleLog.StatusSeconds, $"BackpackDeathHook.Prefix(__instance={__instance})");
        }

        BackpackDeath.Prefix(__instance);
    }
}

// BackpackStore.LoadPatch (Features/Trolls/Backpack/Infrastructure/BackpackStore.cs)
[HarmonyPatch(typeof(Container), "Load")]
internal static class BackpackStore_LoadPatch
{
    internal static bool Prefix(Container __instance, ref bool __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore_LoadPatch.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackStore_LoadPatch.Prefix", RuleLog.StatusSeconds,
                $"BackpackStore_LoadPatch.Prefix(__instance={__instance}, __result={__result})");
        }

        bool prefix = BackpackStore.LoadPatch.Prefix(__instance, ref __result);
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore_LoadPatch.Prefix:28", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackStore_LoadPatch.Prefix:28", RuleLog.StatusSeconds,
                $"BackpackStore_LoadPatch.Prefix: returns {prefix}");
        }

        return prefix;
    }
}

// BackpackStore.SavePatch (Features/Trolls/Backpack/Infrastructure/BackpackStore.cs)
[HarmonyPatch(typeof(Container), "Save")]
internal static class BackpackStore_SavePatch
{
    internal static bool Prefix(Container __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore_SavePatch.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackStore_SavePatch.Prefix", RuleLog.StatusSeconds,
                $"BackpackStore_SavePatch.Prefix(__instance={__instance})");
        }

        bool prefix = BackpackStore.SavePatch.Prefix(__instance);
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore_SavePatch.Prefix:39", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackStore_SavePatch.Prefix:39", RuleLog.StatusSeconds,
                $"BackpackStore_SavePatch.Prefix: returns {prefix}");
        }

        return prefix;
    }
}

// TrollDepot.EmptyCheck (Features/Trolls/Backpack/Infrastructure/TrollDepot.cs)
[HarmonyPatch(typeof(Container), "Save")]
internal static class TrollDepot_EmptyCheck
{
    internal static void Postfix(Container __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot_EmptyCheck.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollDepot_EmptyCheck.Postfix", RuleLog.StatusSeconds,
                $"TrollDepot_EmptyCheck.Postfix(__instance={__instance})");
        }

        TrollDepot.EmptyCheck.Postfix(__instance);
    }
}

// TrollDepot.CloseCheck (Features/Trolls/Backpack/Infrastructure/TrollDepot.cs)
[HarmonyPatch(typeof(Container), "SetInUse")]
internal static class TrollDepot_CloseCheck
{
    internal static void Postfix(Container __instance, bool inUse)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot_CloseCheck.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollDepot_CloseCheck.Postfix", RuleLog.StatusSeconds,
                $"TrollDepot_CloseCheck.Postfix(__instance={__instance}, inUse={inUse})");
        }

        TrollDepot.CloseCheck.Postfix(__instance, inUse);
    }
}

// TrollDepot.ChestFlags (Features/Trolls/Backpack/Infrastructure/TrollDepot.cs)
[HarmonyPatch(typeof(WearNTear), "Awake")]
internal static class TrollDepot_ChestFlags
{
    internal static void Postfix(WearNTear __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot_ChestFlags.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollDepot_ChestFlags.Postfix", RuleLog.StatusSeconds,
                $"TrollDepot_ChestFlags.Postfix(__instance={__instance})");
        }

        TrollDepot.ChestFlags.Postfix(__instance);
    }
}

// DepotGround.RegisterOwn (Features/Trolls/Backpack/Infrastructure/DepotGround.cs): ObjectDB is made anew for the world
// (Awake) and copied for the main menu;
// the mod's own level ops go into its terrain op list each time
[HarmonyPatch(typeof(ObjectDB), "Awake")]
internal static class DepotGround_RegisterOwn_Awake
{
    internal static void Postfix()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("DepotGround_RegisterOwn_Awake.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("DepotGround_RegisterOwn_Awake.Postfix", RuleLog.StatusSeconds,
                $"DepotGround_RegisterOwn_Awake.Postfix: entered (tick {Environment.TickCount})");
        }

        DepotGround.RegisterOwn();
    }
}

// DepotGround.RegisterOwn, the menu's ObjectDB copy
[HarmonyPatch(typeof(ObjectDB), nameof(ObjectDB.CopyOtherDB))]
internal static class DepotGround_RegisterOwn_Copy
{
    internal static void Postfix()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("DepotGround_RegisterOwn_Copy.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("DepotGround_RegisterOwn_Copy.Postfix", RuleLog.StatusSeconds,
                $"DepotGround_RegisterOwn_Copy.Postfix: entered (tick {Environment.TickCount})");
        }

        DepotGround.RegisterOwn();
    }
}
