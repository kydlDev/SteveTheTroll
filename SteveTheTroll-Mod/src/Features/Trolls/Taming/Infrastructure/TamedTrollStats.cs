// TamedTrollStats.cs - D-042 (user 2026-10-27, "always when tamed"): a tamed Troll has TamedHealthFactor x ...

using System.Globalization;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Taming.Infrastructure;

/// <summary>
///     D-042 (user 2026-10-27, "always when tamed"): a tamed Troll has TamedHealthFactor x its base health,
///     TamedDamageFactor x its damage, is at least Resistant to pierce / slash, Immune to fire / frost / lightning /
///     poison / spirit (D-118) and never staggers. Wild trolls and every other creature stay vanilla. Hooks (1.0.20,
///     Cecil): Character.GetMaxHealthBase (SetupMaxHealth multiplies it by the level), Attack.GetLevelDamageFactor,
///     Character.GetDamageModifiers, Character.AddStaggerDamage.
/// </summary>
internal static class TamedTrollStats
{
    private const double NoLimit = 1e9;
    private const float Percent = 100f;

    private static readonly AccessTools.FieldRef<Attack, Humanoid> AttackOwner =
        AccessTools.FieldRefAccess<Attack, Humanoid>("m_character");

    private static readonly Action<Character> SetupMaxHealth =
        AccessTools.MethodDelegate<Action<Character>>(AccessTools.Method(typeof(Character), "SetupMaxHealth"));

    private static int _healthLogs;
    private static int _damageLogs;
    private static int _modLogs;
    private static int _staggerLogs;

    private static float _nextLavaLog;

    /// In-game test Startup_TamingReflection: runs this class's reflection lookups. Expected outcome: whether both were
    /// found.
    internal static bool SelfCheck()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TamedTrollStats.SelfCheck: entered (tick {Environment.TickCount})");
        }

        bool selfCheck = SetupMaxHealth != null && AttackOwner != null;
        if (RuleLog.IsOn() && RuleLog.Due("TamedTrollStats.SelfCheck:48", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollStats.SelfCheck:48", RuleLog.StatusSeconds,
                $"TamedTrollStats.SelfCheck: returns {selfCheck}");
        }

        return selfCheck;
    }

    /// A tamed game Troll (the mod is on).
    internal static bool IsTamedTroll(Character c)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TamedTrollStats.IsTamedTroll", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollStats.IsTamedTroll", RuleLog.StatusSeconds, $"TamedTrollStats.IsTamedTroll(c={c})");
        }

        bool isTamedTroll = c != null && ModSettings.On && c.IsTamed() && TrollTaming.IsTroll(c);
        if (RuleLog.IsOn() && RuleLog.Due("TamedTrollStats.IsTamedTroll:68", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollStats.IsTamedTroll:68", RuleLog.StatusSeconds,
                $"TamedTrollStats.IsTamedTroll: returns {isTamedTroll}");
        }

        return isTamedTroll;
    }

    /// After taming (owner only): max health follows the new factor at once, health keeps its percentage. Expected
    /// outcome: returns the new max health (logged and checked against base x level x factor).
    internal static float Refresh(Character troll)
    {
        if (troll == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TamedTrollStats.Refresh:85", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TamedTrollStats.Refresh:85", RuleLog.StatusSeconds,
                    $"TamedTrollStats.Refresh: returns 0f - inputs (troll={troll})");
            }

            return 0f;
        }

        float pct = troll.GetHealthPercentage();
        SetupMaxHealth(troll);
        float max = troll.GetMaxHealth();
        troll.SetHealth(max * pct);
        // at least prefab health x level x factor (world-level scaling in GetMaxHealthBase can only add to it)
        float least = troll.m_health * troll.GetLevel() * ModSettings.TamedHealthFactor.Value * 0.99f;
        ModLog.Verbose("TamedTrollStats: " + TrollTaming.Tag(troll) + " max health " + max.ToString("F0", CultureInfo.InvariantCulture) +
                       " (prefab " + troll.m_health + ", level " + troll.GetLevel() + ", x"
                       + ModSettings.TamedHealthFactor.Value + "), health kept at " + (pct * Percent).ToString("F0", CultureInfo.InvariantCulture) +
                       " %");
        ModLog.CheckRange("TamedTrollStats: " + TrollTaming.Tag(troll) + " max health", max, least, NoLimit, "hp");
        return max;
    }

    /// How many of the five elemental types (fire, frost, lightning, poison, spirit) are Immune. Expected outcome: 5
    /// for a tamed troll.
    internal static int Immune(HitData.DamageModifiers m)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TamedTrollStats.Immune", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollStats.Immune", RuleLog.StatusSeconds, $"TamedTrollStats.Immune(m={m})");
        }

        int n = 0;
        foreach (HitData.DamageModifier x in new[] { m.m_fire, m.m_frost, m.m_lightning, m.m_poison, m.m_spirit })
        {
            if (x == HitData.DamageModifier.Immune)
            {
                n++;
            }
        }

        int immuneResult = n;
        if (RuleLog.IsOn() && RuleLog.Due("TamedTrollStats.Immune:129", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollStats.Immune:129", RuleLog.StatusSeconds,
                $"TamedTrollStats.Immune: returns {immuneResult}");
        }

        return immuneResult;
    }

    // Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollStats_MaxHealthBase (MIGRATION_DECISIONS
    // A5)
    internal static class MaxHealthBase
    {
        private const int HealthLogs = 6;

        internal static void Postfix(Character __instance, ref float __result)
        {
            if (!IsTamedTroll(__instance))
            {
                if (RuleLog.IsOn() && RuleLog.Due("MaxHealthBase.Postfix:149", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("MaxHealthBase.Postfix:149", RuleLog.StatusSeconds,
                        $"MaxHealthBase.Postfix: returns - inputs (__instance={__instance}, " +
                        $"__result={__result})");
                }

                return;
            }

            float before = __result;
            __result *= ModSettings.TamedHealthFactor.Value;
            if (_healthLogs < HealthLogs)
            {
                _healthLogs++;
                ModLog.Verbose("TamedTrollStats: " + TrollTaming.Tag(__instance) + " base health " + before + " -> " +
                               __result + " (x" + ModSettings.TamedHealthFactor.Value + ")");
            }
        }
    }

    // D-128 (TEST-052, user: "2 trolls took lava damage in ashlands, one actually died. They should be immune to
    // fire"): the game's lava damage is untyped true damage (HitType.AshlandsLava) that no fire immunity reduces. Tamed
    // trolls skip it (and the burning status it adds); wild trolls and players keep the game's heat damage. Harmony
    // hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollStats_NoLava (MIGRATION_DECISIONS A5)
    internal static class NoLava
    {
        private const float LavaLogPause = 5f;

        internal static bool Prefix(Character __instance)
        {
            if (!IsTamedTroll(__instance))
            {
                if (RuleLog.IsOn() && RuleLog.Due("NoLava.Prefix:181", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("NoLava.Prefix:181", RuleLog.StatusSeconds,
                        $"NoLava.Prefix: returns true - inputs (__instance={__instance})");
                }

                return true;
            }

            if (__instance.InLava() && Time.time >= _nextLavaLog)
            {
                _nextLavaLog = Time.time + LavaLogPause;
                ModLog.Verbose("TamedTrollStats: " + TrollTaming.Tag(__instance) + " in lava at " +
                               __instance.transform.position.ToString("F0", CultureInfo.InvariantCulture) + " - no heat damage (tamed, D-128)");
            }

            if (RuleLog.IsOn() && RuleLog.Due("NoLava.Prefix:199", RuleLog.StatusSeconds))
            {
                RuleLog.Every("NoLava.Prefix:199", RuleLog.StatusSeconds,
                    $"NoLava.Prefix: returns false - inputs (__instance={__instance})");
            }

            return false;
        }
    }

    // TEST-017 / TEST-018: two tamed trolls died 5-7 s after the world loaded with nothing in the log. Every hit on a
    // tamed troll is logged (type, damage, attacker, health after) so the next death shows its cause. Harmony hook:
    // src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollStats_HitLog (MIGRATION_DECISIONS A5)
    internal static class HitLog
    {
        private const float QuarterOfHealth = 0.25f;
        private const float ServerDamage = 1e9f;

        internal static void Postfix(Character __instance, HitData hit)
        {
            bool tamed = hit != null && IsTamedTroll(__instance);
            if (tamed)
            {
                Character a = hit.GetAttacker();
                Report(__instance, hit, a);
                TellOwner(__instance, a);
            }

            if (RuleLog.IsOn() && RuleLog.Due("HitLog.Postfix:0", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HitLog.Postfix:0", RuleLog.StatusSeconds,
                    $"HitLog.Postfix: done - tamed {tamed}, inputs (__instance={__instance}, hit={hit})");
            }
        }

        // The hit as one log line: Info for a console kill (the lab's killall, damage 1e10, no attacker: no real big
        // hit), Warn for a big hit or death, else Verbose.
        private static void Report(Character troll, HitData hit, Character a)
        {
            float total = hit.GetTotalDamage();
            string line = "TamedTrollStats: " + troll.name + " hit (" + hit.m_hitType + ") " +
                          total.ToString("F1", CultureInfo.InvariantCulture) + " damage by " + (a != null ? a.name : "nothing")
                          + ", health now " + troll.GetHealth().ToString("F0", CultureInfo.InvariantCulture) + " / " +
                          troll.GetMaxHealth().ToString("F0", CultureInfo.InvariantCulture) + " at " + troll.transform.position.ToString("F1", CultureInfo.InvariantCulture);
            if (a == null && total >= ServerDamage)
            {
                ModLog.Info(line + " (killed by a console command)");
            }
            else if (troll.GetHealth() <= 0f || total >= troll.GetMaxHealth() * QuarterOfHealth)
            {
                ModLog.Warn(line + " (big hit / death)");
            }
            else
            {
                ModLog.Verbose(line);
            }
        }

        // D-048: the owner is told when an enemy hits its troll (the troll fights back on its own); D-084: slams first,
        // then 15 s of farming on, then it goes for the attacker.
        private static void TellOwner(Character troll, Character a)
        {
            bool enemy = a != null && !a.IsPlayer() && !a.IsTamed() && !troll.IsDead();
            if (enemy && Player.m_localPlayer != null && TrollTaming.Owner(troll) == Player.m_localPlayer.GetPlayerID())
            {
                Tameable tame = troll.GetComponent<Tameable>();
                TrollDefend.UnderAttack(tame != null && !string.IsNullOrEmpty(tame.GetText())
                    ? tame.GetText()
                    : troll.name);
                TrollCounter.OnHit(troll, a);
            }

            if (RuleLog.IsOn() && RuleLog.Due("HitLog.TellOwner:0", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HitLog.TellOwner:0", RuleLog.StatusSeconds, $"HitLog.TellOwner: enemy {enemy} - inputs (troll={troll})");
            }
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollStats_DamageFactor (MIGRATION_DECISIONS
    // A5)
    internal static class DamageFactor
    {
        private const int DamageLogs = 6;

        internal static void Postfix(Attack __instance, ref float __result)
        {
            Humanoid owner = __instance != null ? AttackOwner(__instance) : null;
            if (!IsTamedTroll(owner))
            {
                if (RuleLog.IsOn() && RuleLog.Due("DamageFactor.Postfix:286", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("DamageFactor.Postfix:286", RuleLog.StatusSeconds,
                        $"DamageFactor.Postfix: returns - inputs (__instance={__instance}, " +
                        $"__result={__result})");
                }

                return;
            }

            float before = __result;
            __result *= ModSettings.TamedDamageFactor.Value;
            if (_damageLogs < DamageLogs)
            {
                _damageLogs++;
                ModLog.Verbose("TamedTrollStats: " + TrollTaming.Tag(owner) + " attack damage factor " + before +
                               " -> " + __result);
            }
        }
    }

    // D-118 (user 2026-10-28: "immune to fire / lightning and any other elemental type of dmg, poison included"): fire,
    // frost, lightning, poison and spirit (the game's elemental types) are Immune; pierce and slash stay at least
    // Resistant (D-042). Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollStats_Resistances
    // (MIGRATION_DECISIONS A5)
    internal static class Resistances
    {
        private const int ImmuneTypes = 5;
        private const int ModifierLogs = 3;

        internal static void Postfix(Character __instance, ref HitData.DamageModifiers __result)
        {
            if (!IsTamedTroll(__instance))
            {
                if (RuleLog.IsOn() && RuleLog.Due("Resistances.Postfix:319", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("Resistances.Postfix:319", RuleLog.StatusSeconds,
                        $"Resistances.Postfix: returns - inputs (__instance={__instance}, " +
                        $"__result={__result})");
                }

                return;
            }

            HitData.DamageModifiers r = __result;
            __result.m_pierce = Up(r.m_pierce);
            __result.m_slash = Up(r.m_slash);
            __result.m_fire = HitData.DamageModifier.Immune;
            __result.m_frost = HitData.DamageModifier.Immune;
            __result.m_lightning = HitData.DamageModifier.Immune;
            __result.m_poison = HitData.DamageModifier.Immune;
            __result.m_spirit = HitData.DamageModifier.Immune;
            if (_modLogs < ModifierLogs)
            {
                _modLogs++;
                ModLog.Verbose("TamedTrollStats: " + TrollTaming.Tag(__instance) + " resistances pierce " + r.m_pierce +
                               "->" + __result.m_pierce + ", slash " + r.m_slash + "->" + __result.m_slash
                               + ", fire " + r.m_fire + ", frost " + r.m_frost + ", lightning " + r.m_lightning +
                               ", poison " + r.m_poison + ", spirit " + r.m_spirit + " -> all Immune");
                ModLog.Check("TamedTrollStats: " + TrollTaming.Tag(__instance) + " elemental types immune",
                    Immune(__result), ImmuneTypes, 0, "type(s)");
            }
        }

        private static HitData.DamageModifier Up(HitData.DamageModifier m)
        {
            if (RuleLog.IsOn() && RuleLog.Due("Resistances.Up", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Resistances.Up", RuleLog.StatusSeconds, $"Resistances.Up(m={m})");
            }

            var upResult = (HitData.DamageModifier)TamingRules.AtLeastResistant((int)m);
            if (RuleLog.IsOn() && RuleLog.Due("Resistances.Up:357", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Resistances.Up:357", RuleLog.StatusSeconds, $"Resistances.Up: returns {upResult}");
            }

            return upResult;
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollStats_NoStagger (MIGRATION_DECISIONS A5)
    internal static class NoStagger
    {
        private const int StaggerLogs = 6;

        // Prefix false = the game's stagger code does not run; __result false = "did not stagger".
        internal static bool Prefix(Character __instance, float damage, ref bool __result)
        {
            bool tamed = IsTamedTroll(__instance);
            if (!tamed)
            {
                bool prefix = !tamed;
                if (RuleLog.IsOn() && RuleLog.Due("NoStagger.Prefix:379", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("NoStagger.Prefix:379", RuleLog.StatusSeconds,
                        $"NoStagger.Prefix: returns {prefix}");
                }

                return prefix;
            }

            __result = !tamed;
            if (_staggerLogs < StaggerLogs)
            {
                _staggerLogs++;
                ModLog.Verbose("TamedTrollStats: " + TrollTaming.Tag(__instance) + " ignored " + damage.ToString("F1", CultureInfo.InvariantCulture) +
                               " stagger damage (immune)");
            }

            bool prefixResult = !tamed;
            if (RuleLog.IsOn() && RuleLog.Due("NoStagger.Prefix:398", RuleLog.StatusSeconds))
            {
                RuleLog.Every("NoStagger.Prefix:398", RuleLog.StatusSeconds, $"NoStagger.Prefix: returns {prefixResult}");
            }

            return prefixResult;
        }
    }
}
