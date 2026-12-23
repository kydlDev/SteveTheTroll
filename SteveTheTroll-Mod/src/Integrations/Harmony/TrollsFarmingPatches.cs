// TrollsFarmingPatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the TrollsFarming feature, declared ...

using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the TrollsFarming feature, declared here; each one only forwards to
// the feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// TrollFarming.Steer (Features/Trolls/Farming/Infrastructure/TrollFarming.cs)
[HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
internal static class TrollFarming_Steer
{
    internal static bool Prefix(MonsterAI __instance, float dt, ref bool __result)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming_Steer.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming_Steer.Prefix", RuleLog.StatusSeconds,
                $"TrollFarming_Steer.Prefix(__instance={__instance}, dt={dt}, __result={__result})");
        }

        bool prefix = TrollFarming.Steer.Prefix(__instance, dt, ref __result);
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming_Steer.Prefix:17", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming_Steer.Prefix:17", RuleLog.StatusSeconds,
                $"TrollFarming_Steer.Prefix: returns {prefix}");
        }

        return prefix;
    }
}
