// ClubBreaks.cs - D-120 (user 2026-10-28: "Troll Club (even at higher levels) can chop / pickaxe: ...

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
using UnityEngine;

namespace SteveTheTroll.Features.Costume.Infrastructure;

/// <summary>
///     D-120 (user 2026-10-28: "Troll Club (even at higher levels) can chop / pickaxe: yggdrasil shoot, scorched trees,
///     timberwood trees, Giant Remains, Petrified Gammeltroll"): a hit of a player holding the Troll Club on one of
///     those (BreakRules.ClubTarget; Timberwood trees by their drops) counts as tool tier TamingRules.TamedToolTier and
///     carries the highest of its blunt / chop / pickaxe damage as chop and pickaxe. Every other target keeps the
///     club's own tool tier (fortress walls stay out of its reach: WearNTear is not patched). Prefix on the receivers'
///     Damage (runs on the attacking client before the hit is sent to the owner).
/// </summary>
// Harmony hook: src/Integrations/Harmony/CostumePatches.cs, ClubBreaksHook (MIGRATION_DECISIONS A5)
internal static class ClubBreaks
{
    private const float LogPause = 3f;
    private const int MaxDepth = 4;

    private static readonly Dictionary<string, bool> Timber = new(); // prefab name -> drops timber (a few per session)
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
                ModLog.Warn("ClubBreaks: " + t.Name +
                            ".Damage(HitData) not found - the Troll Club keeps its own tool tier there");
            }
        }
    }

    /// The local / remote player's current weapon is the Troll Club. Expected outcome: true only for STT_TrollClub.
    internal static bool HoldsClub(Character attacker)
    {
        if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.HoldsClub", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ClubBreaks.HoldsClub", RuleLog.StatusSeconds, $"ClubBreaks.HoldsClub(attacker={attacker})");
        }

        var p = attacker as Humanoid;
        if (p == null || !(attacker is Player))
        {
            if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.HoldsClub:64", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ClubBreaks.HoldsClub:64", RuleLog.StatusSeconds,
                    $"ClubBreaks.HoldsClub: returns false - inputs (attacker={attacker})");
            }

            return false;
        }

        ItemDrop.ItemData w = p.GetCurrentWeapon();
        bool holdsClub = w != null && w.m_dropPrefab != null && w.m_dropPrefab.name == CostumeItems.ClubName;
        if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.HoldsClub:76", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ClubBreaks.HoldsClub:76", RuleLog.StatusSeconds, $"ClubBreaks.HoldsClub: returns {holdsClub}");
        }

        return holdsClub;
    }

    /// The object (a tree, its log pieces) drops a timber material, 4 levels deep; cached per prefab name.
    internal static bool DropsTimber(GameObject g)
    {
        if (g == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.DropsTimber:92", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ClubBreaks.DropsTimber:92", RuleLog.StatusSeconds,
                    $"ClubBreaks.DropsTimber: returns false - inputs (g={g})");
            }

            return false;
        }

        string key = BreakRules.PrefabName(g.name);
        bool v;
        if (Timber.TryGetValue(key, out v))
        {
            bool dropsTimber = v;
            if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.DropsTimber:108", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ClubBreaks.DropsTimber:108", RuleLog.StatusSeconds,
                    $"ClubBreaks.DropsTimber: returns {dropsTimber}");
            }

            return dropsTimber;
        }

        v = Walk(g, 0);
        Timber[key] = v;
        if (v)
        {
            ModLog.Info("ClubBreaks: " + key + " drops timber - the Troll Club breaks it");
        }

        bool dropsTimberResult = v;
        if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.DropsTimber:127", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ClubBreaks.DropsTimber:127", RuleLog.StatusSeconds,
                $"ClubBreaks.DropsTimber: returns {dropsTimberResult}");
        }

        return dropsTimberResult;
    }

    private static bool Walk(GameObject g, int depth)
    {
        if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.Walk", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ClubBreaks.Walk", RuleLog.StatusSeconds, $"ClubBreaks.Walk(g={g}, depth={depth})");
        }

        bool has = false;
        if (g != null && depth <= MaxDepth)
        {
            TreeBase tree = g.GetComponent<TreeBase>();
            TreeLog log = tree != null ? null : g.GetComponent<TreeLog>();
            if (tree != null)
            {
                has = Has(tree.m_dropWhenDestroyed) || Walk(tree.m_logPrefab, depth + 1);
            }
            else if (log != null)
            {
                has = Has(log.m_dropWhenDestroyed) || Walk(log.m_subLogPrefab, depth + 1);
            }
            else
            {
                // nothing else to do for this case
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.Walk:158", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ClubBreaks.Walk:158", RuleLog.StatusSeconds,
                $"ClubBreaks.Walk: returns {has} - inputs (g={g}, depth={depth})");
        }

        return has;
    }

    private static bool Has(DropTable t)
    {
        if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.Has", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ClubBreaks.Has", RuleLog.StatusSeconds, $"ClubBreaks.Has(t={t})");
        }

        bool found = false;
        if (t != null && t.m_drops != null)
        {
            foreach (DropTable.DropData d in t.m_drops)
            {
                if (d.m_item != null && BreakRules.TimberDrop(d.m_item.name))
                {
                    found = true;
                    break;
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.Has:186", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ClubBreaks.Has:186", RuleLog.StatusSeconds, $"ClubBreaks.Has: returns {found} - inputs (t={t})");
        }

        return found;
    }

    internal static void Prefix(object __instance, HitData hit)
    {
        Character attacker = hit != null && ModSettings.On ? hit.GetAttacker() : null;
        Component c = attacker != null && HoldsClub(attacker) ? __instance as Component : null;
        if (c != null)
        {
            Boost(c, hit);
        }

        if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.Prefix:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ClubBreaks.Prefix:0", RuleLog.StatusSeconds,
                $"ClubBreaks.Prefix: done - inputs (__instance={__instance}, hit={hit})");
        }
    }

    // A club hit on a breakable target: the hit counts as a tamed-tier tool with the club's blunt damage as chop and
    // pickaxe damage. Expected outcome: nothing changes when the target is not a club target.
    private static void Boost(Component c, HitData hit)
    {
        bool timber = (c is TreeBase || c is TreeLog) && DropsTimber(c.gameObject);
        if (BreakRules.ClubTarget(c.name, timber))
        {
            short before = hit.m_toolTier;
            float dmg = BreakRules.BreakDamage(hit.m_damage.m_blunt, hit.m_damage.m_chop, hit.m_damage.m_pickaxe);
            hit.m_toolTier = TamingRules.TamedToolTier;
            hit.m_damage.m_chop = dmg;
            hit.m_damage.m_pickaxe = dmg;
            if (Time.time >= _nextLog)
            {
                _nextLog = Time.time + LogPause;
                ModLog.Info("ClubBreaks: Troll Club hits " + c.name + " (" + c.GetType().Name +
                            (timber ? ", timber" : "") + "): tool tier " + before + " -> " + hit.m_toolTier +
                            ", chop / pickaxe " + dmg.ToString("0", CultureInfo.InvariantCulture));
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("ClubBreaks.Boost:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ClubBreaks.Boost:0", RuleLog.StatusSeconds, $"ClubBreaks.Boost: done - inputs (c={c}, timber={timber})");
        }
    }
}
