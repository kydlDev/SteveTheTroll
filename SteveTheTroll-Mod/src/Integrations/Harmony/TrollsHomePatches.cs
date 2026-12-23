// TrollsHomePatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the TrollsHome feature, declared here; ...

using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the TrollsHome feature, declared here; each one only forwards to the
// feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// TrollHome.Logout (Features/Trolls/Home/Infrastructure/TrollHome.cs)
[HarmonyPatch(typeof(Game), nameof(Game.Logout))]
internal static class TrollHome_Logout
{
    internal static void Prefix()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollHome_Logout.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHome_Logout.Prefix", RuleLog.StatusSeconds,
                $"TrollHome_Logout.Prefix: entered (tick {Environment.TickCount})");
        }

        TrollHome.Logout.Prefix();
    }
}

// TrollKeepOut.Prefix (Features/Trolls/Home/Infrastructure/TrollKeepOut.cs): 2026-12-12 no tamed troll walks into the
// circle around the player
[HarmonyPatch(typeof(BaseAI), "MoveTo")]
internal static class TrollKeepOut_MoveTo
{
    internal static void Prefix(BaseAI __instance, Character ___m_character, ref Vector3 point)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollKeepOut_MoveTo.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollKeepOut_MoveTo.Prefix", RuleLog.StatusSeconds,
                $"TrollKeepOut_MoveTo.Prefix(__instance={__instance}, point={point})");
        }

        TrollKeepOut.Prefix(__instance, ___m_character, ref point);
    }
}
