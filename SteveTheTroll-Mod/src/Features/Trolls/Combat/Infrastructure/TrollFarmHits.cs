// TrollFarmHits.cs - D-059 (user: "with the current damage of the troll, he should be able to break them ...

using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     D-059 (user: "with the current damage of the troll, he should be able to break them easily"): a hit of a TAMED
///     troll on a tree, log, rock / ore vein or other destructible counts as tool tier 100 (TamingRules.TamedToolTier)
///     and carries the higher of its chop / pickaxe damage as both, so Yggdrasil shoots, ancient trees, silver veins
///     and the like take its full damage. Prefix on the receivers' Damage (runs on the attacking client, before the hit
///     is sent to the object's owner). Wild trolls and players are not touched.
/// </summary>
// Harmony hook: src/Integrations/Harmony/TrollsCombatPatches.cs, TrollFarmHitsHook (MIGRATION_DECISIONS A5)
internal static class TrollFarmHits
{
    private const float LogPause = 5f;

    private static float _nextLog;

    internal static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (Type t in new[]
                     { typeof(TreeBase), typeof(TreeLog), typeof(MineRock), typeof(MineRock5), typeof(Destructible) })
        {
            MethodInfo m = AccessTools.Method(t, "Damage", new[] { typeof(HitData) });
            if (m != null)
            {
                yield return m;
            }
            else
            {
                ModLog.Warn("TrollFarmHits: " + t.Name +
                            ".Damage(HitData) not found - tamed trolls hit it with their own tool tier");
            }
        }
    }

    internal static void Prefix(object __instance, HitData hit)
    {
        Character attacker = hit != null ? hit.GetAttacker() : null;
        var target = __instance as Component;
        bool tamedTroll = attacker != null && TrollTaming.IsTroll(attacker) && attacker.IsTamed();
        // user 2026-11-15: "Trolls mine Petrified Gammeltroll" is off - the hit stays an ordinary hit
        bool petrifiedOff = !ModSettings.GammeltrollOn && target != null &&
                            BreakRules.PetrifiedGammeltroll(target.name);
        if (tamedTroll && !petrifiedOff)
        {
            Boost(attacker, hit, target);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmHits.Prefix:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmHits.Prefix:0", RuleLog.StatusSeconds,
                $"TrollFarmHits.Prefix: done - inputs (__instance={__instance}, hit={hit}), " +
                $"boosted {tamedTroll && !petrifiedOff}");
        }
    }

    // The tamed troll's hit counts as a tamed-tier tool with the farm damage as chop and pickaxe damage.
    private static void Boost(Character attacker, HitData hit, Component c)
    {
        short before = hit.m_toolTier;
        float dmg = TamingRules.FarmDamage(hit.m_damage.m_chop, hit.m_damage.m_pickaxe);
        hit.m_toolTier = TamingRules.TamedToolTier;
        hit.m_damage.m_chop = dmg;
        hit.m_damage.m_pickaxe = dmg;
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogPause;
            ModLog.Verbose("TrollFarmHits: " + attacker.name + " hits " + (c != null ? TrollTaming.Tag(c) : "?") +
                           ": tool tier " + before + " -> " + hit.m_toolTier + ", chop / pickaxe " + dmg.ToString("0", CultureInfo.InvariantCulture));
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmHits.Boost:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmHits.Boost:0", RuleLog.StatusSeconds,
                $"TrollFarmHits.Boost: tier {before} -> {hit.m_toolTier}, damage {dmg}");
        }
    }
}
