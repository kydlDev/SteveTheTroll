// TrollsTamingPatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the TrollsTaming feature, declared ...

using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the TrollsTaming feature, declared here; each one only forwards to the
// feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// TamedTrollSpeed.SwimUpdate (Features/Trolls/Taming/Infrastructure/TamedTrollSpeed.cs)
[HarmonyPatch(typeof(Character), "UpdateSwimming")]
internal static class TamedTrollSpeed_SwimUpdate
{
    internal static void Prefix(Character __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed_SwimUpdate.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TamedTrollSpeed_SwimUpdate.Prefix", RuleLog.StatusSeconds,
                $"TamedTrollSpeed_SwimUpdate.Prefix(__instance={__instance})");
        }

        TamedTrollSpeed.SwimUpdate.Prefix(__instance);
    }
}

// TamedTrollSpeed.Free (Features/Trolls/Taming/Infrastructure/TamedTrollSpeed.cs)
[HarmonyPatch(typeof(CharacterAnimEvent), nameof(CharacterAnimEvent.CustomFixedUpdate))]
internal static class TamedTrollSpeed_Free
{
    internal static void Postfix(CharacterAnimEvent __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed_Free.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TamedTrollSpeed_Free.Postfix", RuleLog.StatusSeconds, $"TamedTrollSpeed_Free.Postfix(__instance={__instance})");
        }

        TamedTrollSpeed.Free.Postfix(__instance);
    }
}

// TamedTrollSpeed.AttackClip (Features/Trolls/Taming/Infrastructure/TamedTrollSpeed.cs)
[HarmonyPatch(typeof(CharacterAnimEvent), nameof(CharacterAnimEvent.Speed))]
internal static class TamedTrollSpeed_AttackClip
{
    internal static void Postfix(CharacterAnimEvent __instance, float speedScale)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed_AttackClip.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TamedTrollSpeed_AttackClip.Postfix", RuleLog.StatusSeconds,
                $"TamedTrollSpeed_AttackClip.Postfix(__instance={__instance}, speedScale={speedScale})");
        }

        TamedTrollSpeed.AttackClip.Postfix(__instance, speedScale);
    }
}

// TamedTrollStats.MaxHealthBase (Features/Trolls/Taming/Infrastructure/TamedTrollStats.cs)
[HarmonyPatch(typeof(Character), nameof(Character.GetMaxHealthBase))]
internal static class TamedTrollStats_MaxHealthBase
{
    internal static void Postfix(Character __instance, ref float __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats_MaxHealthBase.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TamedTrollStats_MaxHealthBase.Postfix", RuleLog.StatusSeconds,
                $"TamedTrollStats_MaxHealthBase.Postfix(__instance={__instance}, __result={__result})");
        }

        TamedTrollStats.MaxHealthBase.Postfix(__instance, ref __result);
    }
}

// TamedTrollStats.NoLava (Features/Trolls/Taming/Infrastructure/TamedTrollStats.cs)
[HarmonyPatch(typeof(Character), "UpdateHeatDamage")]
internal static class TamedTrollStats_NoLava
{
    internal static bool Prefix(Character __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats_NoLava.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TamedTrollStats_NoLava.Prefix", RuleLog.StatusSeconds,
                $"TamedTrollStats_NoLava.Prefix(__instance={__instance})");
        }

        bool prefix = TamedTrollStats.NoLava.Prefix(__instance);
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats_NoLava.Prefix:61", RuleLog.StatusSeconds))
        {
            ModLog.Every("TamedTrollStats_NoLava.Prefix:61", RuleLog.StatusSeconds,
                $"TamedTrollStats_NoLava.Prefix: returns {prefix}");
        }

        return prefix;
    }
}

// TamedTrollStats.HitLog (Features/Trolls/Taming/Infrastructure/TamedTrollStats.cs)
[HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
internal static class TamedTrollStats_HitLog
{
    internal static void Postfix(Character __instance, HitData hit)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats_HitLog.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TamedTrollStats_HitLog.Postfix", RuleLog.StatusSeconds,
                $"TamedTrollStats_HitLog.Postfix(__instance={__instance}, hit={hit})");
        }

        TamedTrollStats.HitLog.Postfix(__instance, hit);
    }
}

// TamedTrollStats.DamageFactor (Features/Trolls/Taming/Infrastructure/TamedTrollStats.cs)
[HarmonyPatch(typeof(Attack), "GetLevelDamageFactor")]
internal static class TamedTrollStats_DamageFactor
{
    internal static void Postfix(Attack __instance, ref float __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats_DamageFactor.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TamedTrollStats_DamageFactor.Postfix", RuleLog.StatusSeconds,
                $"TamedTrollStats_DamageFactor.Postfix(__instance={__instance}, __result={__result})");
        }

        TamedTrollStats.DamageFactor.Postfix(__instance, ref __result);
    }
}

// TamedTrollStats.Resistances (Features/Trolls/Taming/Infrastructure/TamedTrollStats.cs)
[HarmonyPatch(typeof(Character), nameof(Character.GetDamageModifiers))]
internal static class TamedTrollStats_Resistances
{
    internal static void Postfix(Character __instance, ref HitData.DamageModifiers __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats_Resistances.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TamedTrollStats_Resistances.Postfix", RuleLog.StatusSeconds,
                $"TamedTrollStats_Resistances.Postfix(__instance={__instance}, __result={__result})");
        }

        TamedTrollStats.Resistances.Postfix(__instance, ref __result);
    }
}

// TamedTrollStats.NoStagger (Features/Trolls/Taming/Infrastructure/TamedTrollStats.cs)
[HarmonyPatch(typeof(Character), "AddStaggerDamage")]
internal static class TamedTrollStats_NoStagger
{
    internal static bool Prefix(Character __instance, float damage, ref bool __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats_NoStagger.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TamedTrollStats_NoStagger.Prefix", RuleLog.StatusSeconds,
                $"TamedTrollStats_NoStagger.Prefix(__instance={__instance}, damage={damage}, __result={__result})");
        }

        bool prefix = TamedTrollStats.NoStagger.Prefix(__instance, damage, ref __result);
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats_NoStagger.Prefix:105", RuleLog.StatusSeconds))
        {
            ModLog.Every("TamedTrollStats_NoStagger.Prefix:105", RuleLog.StatusSeconds,
                $"TamedTrollStats_NoStagger.Prefix: returns {prefix}");
        }

        return prefix;
    }
}

// TrollHover (Features/Trolls/Taming/Infrastructure/TrollHover.cs)
[HarmonyPatch(typeof(Tameable), nameof(Tameable.GetHoverText))]
internal static class TrollHoverHook
{
    internal static void Postfix(Tameable __instance, ref string __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollHoverHook.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollHoverHook.Postfix", RuleLog.StatusSeconds,
                $"TrollHoverHook.Postfix(__instance={__instance}, __result={__result})");
        }

        TrollHover.Postfix(__instance, ref __result);
    }
}

// TrollTamingPatch.TamingUpdate (Features/Trolls/Taming/Infrastructure/TrollTamingPatch.cs)
[HarmonyPatch(typeof(Tameable), "TamingUpdate")]
internal static class TrollTamingPatch_TamingUpdate
{
    internal static bool Prefix(Tameable __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch_TamingUpdate.Prefix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollTamingPatch_TamingUpdate.Prefix", RuleLog.StatusSeconds,
                $"TrollTamingPatch_TamingUpdate.Prefix(__instance={__instance})");
        }

        bool prefix = TrollTamingPatch.TamingUpdate.Prefix(__instance);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch_TamingUpdate.Prefix:127", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollTamingPatch_TamingUpdate.Prefix:127", RuleLog.StatusSeconds,
                $"TrollTamingPatch_TamingUpdate.Prefix: returns {prefix}");
        }

        return prefix;
    }
}

// TrollTamingPatch.StatusString (Features/Trolls/Taming/Infrastructure/TrollTamingPatch.cs)
[HarmonyPatch(typeof(Tameable), nameof(Tameable.GetStatusString))]
internal static class TrollTamingPatch_StatusString
{
    internal static void Postfix(Tameable __instance, ref string __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch_StatusString.Postfix", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollTamingPatch_StatusString.Postfix", RuleLog.StatusSeconds,
                $"TrollTamingPatch_StatusString.Postfix(__instance={__instance}, __result={__result})");
        }

        TrollTamingPatch.StatusString.Postfix(__instance, ref __result);
    }
}
