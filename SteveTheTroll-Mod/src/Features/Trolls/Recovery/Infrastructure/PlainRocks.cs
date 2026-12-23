// PlainRocks.cs - D-214 (user 2026-11-10: in the log trolls stuck behind boulders smashed them - "they ...

using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Recovery.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Recovery.Infrastructure;

/// <summary>
///     D-214 (user 2026-11-10: in the log trolls stuck behind boulders smashed them - "they should only attack copper
///     rocks / tin rocks, not any normal rock"): reads the game object a troll is blocked by and says whether it is a
///     PLAIN rock (StuckRules.IsPlainRock). Only the facts come from the game here: the prefab name, MineRock /
///     MineRock5, the drop tables.
/// </summary>
internal static class PlainRocks
{
    /// Expected outcome: true when the collider belongs to a rock that gives only Stone / Flint (never attacked by the
    /// stuck rage); `what` names it for the log.
    internal static bool Is(Collider c, out string what)
    {
        what = "";
        bool plain = false;
        if (c != null)
        {
            MineRock5 r5 = c.GetComponentInParent<MineRock5>();
            MineRock r = c.GetComponentInParent<MineRock>();
            Destructible des = c.GetComponentInParent<Destructible>();
            GameObject root = RootOf(r5, r, des);
            if (root != null)
            {
                List<string> drops = DropsOf(r5, r, des);
                string prefab = Utils.GetPrefabName(root);
                plain = StuckRules.IsPlainRock(prefab, r5 != null || r != null, drops);
                what = Describe(prefab, drops);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("PlainRocks.Is:43", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PlainRocks.Is:43", RuleLog.StatusSeconds, $"PlainRocks.Is: returns {plain} - inputs (c={c}) - {what}");
        }

        return plain;
    }

    // "prefab (drops a, b)" or "prefab (no drops known)".
    private static string Describe(string prefab, List<string> drops)
    {
        string text = prefab + " (no drops known)";
        if (drops.Count > 0)
        {
            text = prefab + " (drops " + string.Join(", ", drops.ToArray()) + ")";
        }

        if (RuleLog.IsOn() && RuleLog.Due("PlainRocks.Describe:60", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PlainRocks.Describe:60", RuleLog.StatusSeconds,
                $"PlainRocks.Describe: returns {text} - inputs (prefab={prefab})");
        }

        return text;
    }

    // What the rock drops: a mine rock's items, a destructible's items and (for a boulder that breaks into smaller
    // rocks) what those drop too.
    private static List<string> DropsOf(MineRock5 r5, MineRock r, Destructible des)
    {
        var drops = new List<string>();
        Collect(r5 != null ? r5.m_dropItems : null, drops);
        Collect(r != null ? r.m_dropItems : null, drops);
        if (des != null)
        {
            DropOnDestroyed dod = des.GetComponent<DropOnDestroyed>();
            Collect(dod != null ? dod.m_dropWhenDestroyed : null, drops);
            AddSpawned(des, drops);
        }

        if (RuleLog.IsOn() && RuleLog.Due("PlainRocks.DropsOf:82", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PlainRocks.DropsOf:82", RuleLog.StatusSeconds, $"PlainRocks.DropsOf: returns {drops.Count} drop(s)");
        }

        return drops;
    }

    // A boulder that breaks into smaller rocks: what those drop counts too.
    private static void AddSpawned(Destructible des, List<string> drops)
    {
        if (des.m_spawnWhenDestroyed != null)
        {
            DropOnDestroyed next = des.m_spawnWhenDestroyed.GetComponent<DropOnDestroyed>();
            Collect(next != null ? next.m_dropWhenDestroyed : null, drops);
            MineRock5 nextRock = des.m_spawnWhenDestroyed.GetComponent<MineRock5>();
            Collect(nextRock != null ? nextRock.m_dropItems : null, drops);
        }

        if (RuleLog.IsOn() && RuleLog.Due("PlainRocks.AddSpawned:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PlainRocks.AddSpawned:0", RuleLog.StatusSeconds,
                $"PlainRocks.AddSpawned: done - {drops.Count} drop(s) - inputs (des={des})");
        }
    }

    // The object that owns the collider: a big mine rock, a mine rock or a destructible (null when none).
    private static GameObject RootOf(MineRock5 r5, MineRock r, Destructible des)
    {
        GameObject root = null;
        if (r5 != null)
        {
            root = r5.gameObject;
        }
        else if (r != null)
        {
            root = r.gameObject;
        }
        else if (des != null)
        {
            root = des.gameObject;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && RuleLog.Due("PlainRocks.RootOf:124", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PlainRocks.RootOf:124", RuleLog.StatusSeconds, $"PlainRocks.RootOf: returns {root}");
        }

        return root;
    }

    private static void Collect(DropTable table, List<string> into)
    {
        if (RuleLog.IsOn() && RuleLog.Due("PlainRocks.Collect", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PlainRocks.Collect", RuleLog.StatusSeconds, $"PlainRocks.Collect(table={table}, into={into})");
        }

        if (table == null || table.m_drops == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("PlainRocks.Collect:143", RuleLog.StatusSeconds))
            {
                RuleLog.Every("PlainRocks.Collect:143", RuleLog.StatusSeconds,
                    $"PlainRocks.Collect: returns - inputs (table={table}, into={into})");
            }

            return;
        }

        foreach (DropTable.DropData d in table.m_drops)
        {
            if (d.m_item != null && !into.Contains(d.m_item.name))
            {
                into.Add(d.m_item.name);
            }
        }
    }
}
