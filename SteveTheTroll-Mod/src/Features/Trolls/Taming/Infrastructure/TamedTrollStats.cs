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
    private static readonly AccessTools.FieldRef<Attack, Humanoid> AttackOwner =
        AccessTools.FieldRefAccess<Attack, Humanoid>("m_character");

    private static readonly Action<Character> SetupMaxHealth =
        AccessTools.MethodDelegate<Action<Character>>(AccessTools.Method(typeof(Character), "SetupMaxHealth"));

    private static int _healthLogs, _damageLogs, _modLogs, _staggerLogs;

    private static float _nextLavaLog;

    /// In-game test Startup_TamingReflection: runs this class's reflection lookups. Expected outcome: whether both were
    /// found.
    internal static bool SelfCheck()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TamedTrollStats.SelfCheck: entered (tick {Environment.TickCount})");
        }

        {
            bool selfCheck = SetupMaxHealth != null && AttackOwner != null;
            if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats.SelfCheck:37", 2d))
            {
                ModLog.Every("TamedTrollStats.SelfCheck:37", 2d,
                    $"TamedTrollStats.SelfCheck: returns {selfCheck} (line 37)");
            }

            return selfCheck;
        }
    }

    /// A tamed game Troll (the mod is on).
    internal static bool IsTamedTroll(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats.IsTamedTroll", 2d))
        {
            ModLog.Every("TamedTrollStats.IsTamedTroll", 2d, $"TamedTrollStats.IsTamedTroll(c={c})");
        }

        {
            bool isTamedTroll = c != null && ModSettings.On && c.IsTamed() && TrollTaming.IsTroll(c);
            if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats.IsTamedTroll:44", 2d))
            {
                ModLog.Every("TamedTrollStats.IsTamedTroll:44", 2d,
                    $"TamedTrollStats.IsTamedTroll: returns {isTamedTroll} (line 44)");
            }

            return isTamedTroll;
        }
    }

    /// After taming (owner only): max health follows the new factor at once, health keeps its percentage. Expected
    /// outcome: returns the new max health (logged and checked against base x level x factor).
    internal static float Refresh(Character troll)
    {
        if (troll == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats.Refresh:53", 2d))
                {
                    ModLog.Every("TamedTrollStats.Refresh:53", 2d,
                        $"TamedTrollStats.Refresh: returns 0f (line 53) - inputs (troll={troll})");
                }

                return 0f;
            }
        }

        float pct = troll.GetHealthPercentage();
        SetupMaxHealth(troll);
        float max = troll.GetMaxHealth();
        troll.SetHealth(max * pct);
        // at least prefab health x level x factor (world-level scaling in GetMaxHealthBase can only add to it)
        float least = troll.m_health * troll.GetLevel() * ModSettings.TamedHealthFactor.Value * 0.99f;
        ModLog.Verbose("TamedTrollStats: " + TrollTaming.Tag(troll) + " max health " + max.ToString("F0") +
                       " (prefab " + troll.m_health + ", level " + troll.GetLevel() + ", x"
                       + ModSettings.TamedHealthFactor.Value + "), health kept at " + (pct * 100f).ToString("F0") +
                       " %");
        ModLog.CheckRange("TamedTrollStats: " + TrollTaming.Tag(troll) + " max health", max, least, 1e9, "hp");
        return max;
    }

    /// How many of the five elemental types (fire, frost, lightning, poison, spirit) are Immune. Expected outcome: 5
    /// for a tamed troll.
    internal static int Immune(HitData.DamageModifiers m)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats.Immune", 2d))
        {
            ModLog.Every("TamedTrollStats.Immune", 2d, $"TamedTrollStats.Immune(m={m})");
        }

        int n = 0;
        foreach (HitData.DamageModifier x in new[] { m.m_fire, m.m_frost, m.m_lightning, m.m_poison, m.m_spirit })
        {
            if (x == HitData.DamageModifier.Immune)
            {
                n++;
            }
        }

        {
            int immuneResult = n;
            if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollStats.Immune:83", 2d))
            {
                ModLog.Every("TamedTrollStats.Immune:83", 2d,
                    $"TamedTrollStats.Immune: returns {immuneResult} (line 83)");
            }

            return immuneResult;
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollStats_MaxHealthBase (MIGRATION_DECISIONS
    // A5)
    internal static class MaxHealthBase
    {
        internal static void Postfix(Character __instance, ref float __result)
        {
            if (!IsTamedTroll(__instance))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("MaxHealthBase.Postfix:93", 2d))
                    {
                        ModLog.Every("MaxHealthBase.Postfix:93", 2d,
                            $"MaxHealthBase.Postfix: returns (line 93) - inputs (__instance={__instance}, " +
                            $"__result={__result})");
                    }

                    return;
                }
            }

            float before = __result;
            __result *= ModSettings.TamedHealthFactor.Value;
            if (_healthLogs < 6)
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
        internal static bool Prefix(Character __instance)
        {
            if (!IsTamedTroll(__instance))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("NoLava.Prefix:117", 2d))
                    {
                        ModLog.Every("NoLava.Prefix:117", 2d,
                            $"NoLava.Prefix: returns true (line 117) - inputs (__instance={__instance})");
                    }

                    return true;
                }
            }

            if (__instance.InLava() && Time.time >= _nextLavaLog)
            {
                _nextLavaLog = Time.time + 5f;
                ModLog.Verbose("TamedTrollStats: " + TrollTaming.Tag(__instance) + " in lava at " +
                               __instance.transform.position.ToString("F0") + " - no heat damage (tamed, D-128)");
            }

            {
                if (RuleLog.IsOn() && ModLog.IsDue("NoLava.Prefix:127", 2d))
                {
                    ModLog.Every("NoLava.Prefix:127", 2d,
                        $"NoLava.Prefix: returns false (line 127) - inputs (__instance={__instance})");
                }

                return false;
            }
        }
    }

    // TEST-017 / TEST-018: two tamed trolls died 5-7 s after the world loaded with nothing in the log. Every hit on a
    // tamed troll is logged (type, damage, attacker, health after) so the next death shows its cause. Harmony hook:
    // src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollStats_HitLog (MIGRATION_DECISIONS A5)
    internal static class HitLog
    {
        internal static void Postfix(Character __instance, HitData hit)
        {
            if (hit == null || !IsTamedTroll(__instance))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("HitLog.Postfix:140", 2d))
                    {
                        ModLog.Every("HitLog.Postfix:140", 2d,
                            $"HitLog.Postfix: returns (line 140) - inputs (__instance={__instance}, hit={hit})");
                    }

                    return;
                }
            }

            Character a = hit.GetAttacker();
            float total = hit.GetTotalDamage();
            string line = "TamedTrollStats: " + __instance.name + " hit (" + hit.m_hitType + ") " +
                          total.ToString("F1") + " damage by " + (a != null ? a.name : "nothing")
                          + ", health now " + __instance.GetHealth().ToString("F0") + " / " +
                          __instance.GetMaxHealth().ToString("F0") + " at " +
                          __instance.transform.position.ToString("F1");
            // a console kill (the lab's killall / killenemies, damage 1e10, no attacker, the test cleanup) is no real
            // big hit: an info line, not a warning
            bool consoleKill = a == null && total >= 1e9f;
            if (consoleKill)
            {
                ModLog.Info(line + " (killed by a console command)");
            }
            else if (__instance.GetHealth() <= 0f || total >= __instance.GetMaxHealth() * 0.25f)
            {
                ModLog.Warn(line + " (big hit / death)");
            }
            else
            {
                ModLog.Verbose(line);
            }

            // D-048: the owner is told when an enemy hits its troll (the troll fights back on its own)
            if (a != null && !a.IsPlayer() && !a.IsTamed() && !__instance.IsDead() && Player.m_localPlayer != null &&
                TrollTaming.Owner(__instance) == Player.m_localPlayer.GetPlayerID())
            {
                Tameable tame = __instance.GetComponent<Tameable>();
                TrollDefend.UnderAttack(tame != null && !string.IsNullOrEmpty(tame.GetText())
                    ? tame.GetText()
                    : __instance.name);
                TrollCounter.OnHit(__instance,
                    a); // D-084: slams first, then 15 s of farming on, then it goes for the attacker
            }
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollStats_DamageFactor (MIGRATION_DECISIONS
    // A5)
    internal static class DamageFactor
    {
        internal static void Postfix(Attack __instance, ref float __result)
        {
            Humanoid owner = __instance != null ? AttackOwner(__instance) : null;
            if (!IsTamedTroll(owner))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("DamageFactor.Postfix:181", 2d))
                    {
                        ModLog.Every("DamageFactor.Postfix:181", 2d,
                            $"DamageFactor.Postfix: returns (line 181) - inputs (__instance={__instance}, " +
                            $"__result={__result})");
                    }

                    return;
                }
            }

            float before = __result;
            __result *= ModSettings.TamedDamageFactor.Value;
            if (_damageLogs < 6)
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
        internal static void Postfix(Character __instance, ref HitData.DamageModifiers __result)
        {
            if (!IsTamedTroll(__instance))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Resistances.Postfix:204", 2d))
                    {
                        ModLog.Every("Resistances.Postfix:204", 2d,
                            $"Resistances.Postfix: returns (line 204) - inputs (__instance={__instance}, " +
                            $"__result={__result})");
                    }

                    return;
                }
            }

            HitData.DamageModifiers r = __result;
            __result.m_pierce = Up(r.m_pierce);
            __result.m_slash = Up(r.m_slash);
            __result.m_fire = HitData.DamageModifier.Immune;
            __result.m_frost = HitData.DamageModifier.Immune;
            __result.m_lightning = HitData.DamageModifier.Immune;
            __result.m_poison = HitData.DamageModifier.Immune;
            __result.m_spirit = HitData.DamageModifier.Immune;
            if (_modLogs < 3)
            {
                _modLogs++;
                ModLog.Verbose("TamedTrollStats: " + TrollTaming.Tag(__instance) + " resistances pierce " + r.m_pierce +
                               "->" + __result.m_pierce + ", slash " + r.m_slash + "->" + __result.m_slash
                               + ", fire " + r.m_fire + ", frost " + r.m_frost + ", lightning " + r.m_lightning +
                               ", poison " + r.m_poison + ", spirit " + r.m_spirit + " -> all Immune");
                ModLog.Check("TamedTrollStats: " + TrollTaming.Tag(__instance) + " elemental types immune",
                    Immune(__result), 5, 0, "type(s)");
            }
        }

        private static HitData.DamageModifier Up(HitData.DamageModifier m)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Resistances.Up", 2d))
            {
                ModLog.Every("Resistances.Up", 2d, $"Resistances.Up(m={m})");
            }

            {
                var upResult = (HitData.DamageModifier)TamingRules.AtLeastResistant((int)m);
                if (RuleLog.IsOn() && ModLog.IsDue("Resistances.Up:230", 2d))
                {
                    ModLog.Every("Resistances.Up:230", 2d, $"Resistances.Up: returns {upResult} (line 230)");
                }

                return upResult;
            }
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollStats_NoStagger (MIGRATION_DECISIONS A5)
    internal static class NoStagger
    {
        // Prefix false = the game's stagger code does not run; __result false = "did not stagger".
        internal static bool Prefix(Character __instance, float damage, ref bool __result)
        {
            bool tamed = IsTamedTroll(__instance);
            if (!tamed)
            {
                {
                    bool prefix = !tamed;
                    if (RuleLog.IsOn() && ModLog.IsDue("NoStagger.Prefix:243", 2d))
                    {
                        ModLog.Every("NoStagger.Prefix:243", 2d,
                            $"NoStagger.Prefix: returns {prefix} (line 243)");
                    }

                    return prefix;
                }
            }

            __result = !tamed;
            if (_staggerLogs < 6)
            {
                _staggerLogs++;
                ModLog.Verbose("TamedTrollStats: " + TrollTaming.Tag(__instance) + " ignored " + damage.ToString("F1") +
                               " stagger damage (immune)");
            }

            {
                bool prefixResult = !tamed;
                if (RuleLog.IsOn() && ModLog.IsDue("NoStagger.Prefix:254", 2d))
                {
                    ModLog.Every("NoStagger.Prefix:254", 2d, $"NoStagger.Prefix: returns {prefixResult} (line 254)");
                }

                return prefixResult;
            }
        }
    }
}
