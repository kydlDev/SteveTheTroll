// SetCarryPatch.cs - D-112 (user 2026-10-28: "the set gives 25% increased carry weight ... a value and not ...

using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Costume.Infrastructure;

/// <summary>
///     D-112 (user 2026-10-28: "the set gives 25% increased carry weight ... a value and not a set value; with
///     megingjord the total ... would increase by more than 75kg"): while the set effect "Steve The Troll" is on, the
///     player's max carry weight is the game's total (base 300 + Megingjord + any other effect) x (1 +
///     SetCarryPercent). Hook (1.0.21): Player.GetMaxCarryWeight (status effects already applied).
/// </summary>
// Harmony hook: src/Integrations/Harmony/CostumePatches.cs, SetCarryPatchHook (MIGRATION_DECISIONS A5)
internal static class SetCarryPatch
{
    private const double CarryTolerance = 0.01;
    private const float Percent = 100f;

    private static float _lastLogged = -1f;

    /// Pure: the carry limit with the set. Expected outcome: limit x (1 + percent); a percent of 0 or less leaves it as
    /// it is.
    internal static float WithSet(float limit, float percent)
    {
        if (RuleLog.IsOn() && RuleLog.Due("SetCarryPatch.WithSet", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SetCarryPatch.WithSet", RuleLog.StatusSeconds, $"SetCarryPatch.WithSet(limit={limit}, percent={percent})");
        }

        float withSet = percent > 0f ? limit * (1f + percent) : limit;
        if (RuleLog.IsOn() && RuleLog.Due("SetCarryPatch.WithSet:25", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SetCarryPatch.WithSet:25", RuleLog.StatusSeconds,
                $"SetCarryPatch.WithSet: returns {withSet}");
        }

        return withSet;
    }

    internal static void Postfix(Player __instance, ref float __result)
    {
        int hash = CostumeItems.SetEffectHash;
        if (__instance == null || hash == 0 || !ModSettings.On)
        {
            if (RuleLog.IsOn() && RuleLog.Due("SetCarryPatch.Postfix:33", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SetCarryPatch.Postfix:33", RuleLog.StatusSeconds,
                    $"SetCarryPatch.Postfix: returns - inputs (__instance={__instance}, " +
                    $"__result={__result})");
            }

            return;
        }

        SEMan se = __instance.GetSEMan();
        if (se == null || !se.HaveStatusEffect(hash))
        {
            if (RuleLog.IsOn() && RuleLog.Due("SetCarryPatch.Postfix:39", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SetCarryPatch.Postfix:39", RuleLog.StatusSeconds,
                    $"SetCarryPatch.Postfix: returns - inputs (__instance={__instance}, " +
                    $"__result={__result})");
            }

            return;
        }

        float before = __result;
        __result = WithSet(before, CostumeItems.SetCarryPercent);
        if (!Mathf.Approximately(before, _lastLogged))
        {
            _lastLogged = before;
            ModLog.Verbose("SetCarryPatch: " + __instance.GetPlayerName() + " max carry " + before.ToString("F0", CultureInfo.InvariantCulture) +
                           " -> " + __result.ToString("F0", CultureInfo.InvariantCulture) + " (set +" +
                           (CostumeItems.SetCarryPercent * Percent).ToString("0", CultureInfo.InvariantCulture) + " %)");
            ModLog.Check("SetCarryPatch: carry with the set", __result, before * (1f + CostumeItems.SetCarryPercent),
                CarryTolerance, "kg");
        }
    }
}
