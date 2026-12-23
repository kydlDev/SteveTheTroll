// TrollsRegistryPatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the TrollsRegistry feature, declared ...

using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the TrollsRegistry feature, declared here; each one only forwards to
// the feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// TrollRegistry.Death (Features/Trolls/Registry/Infrastructure/TrollRegistry.cs)
[HarmonyPatch(typeof(Tameable), "OnDeath")]
internal static class TrollRegistry_Death
{
    internal static void Postfix(Tameable __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry_Death.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollRegistry_Death.Postfix", RuleLog.StatusSeconds, $"TrollRegistry_Death.Postfix(__instance={__instance})");
        }

        TrollRegistry.Death.Postfix(__instance);
    }
}
