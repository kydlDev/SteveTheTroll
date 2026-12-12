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
            GameObject root = r5 != null ? r5.gameObject : r != null ? r.gameObject : des != null ? des.gameObject : null;
            if (root != null)
            {
                List<string> drops = DropsOf(r5, r, des);
                string prefab = Utils.GetPrefabName(root);
                plain = StuckRules.IsPlainRock(prefab, r5 != null || r != null, drops);
                what = prefab + (drops.Count > 0 ? " (drops " + string.Join(", ", drops.ToArray()) + ")" : " (no drops known)");
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("PlainRocks.Is:43", 2d))
        {
            ModLog.Every("PlainRocks.Is:43", 2d, $"PlainRocks.Is: returns {plain} (line 43) - inputs (c={c}) - {what}");
        }

        return plain;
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
            if (des.m_spawnWhenDestroyed != null)
            {
                DropOnDestroyed next = des.m_spawnWhenDestroyed.GetComponent<DropOnDestroyed>();
                Collect(next != null ? next.m_dropWhenDestroyed : null, drops);
                MineRock5 nextRock = des.m_spawnWhenDestroyed.GetComponent<MineRock5>();
                Collect(nextRock != null ? nextRock.m_dropItems : null, drops);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("PlainRocks.DropsOf:71", 2d))
        {
            ModLog.Every("PlainRocks.DropsOf:71", 2d, $"PlainRocks.DropsOf: returns {drops.Count} drop(s) (line 71)");
        }

        return drops;
    }

    private static void Collect(DropTable table, List<string> into)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("PlainRocks.Collect", 2d))
        {
            ModLog.Every("PlainRocks.Collect", 2d, $"PlainRocks.Collect(table={table}, into={into})");
        }

        if (table == null || table.m_drops == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("PlainRocks.Collect:90", 2d))
                {
                    ModLog.Every("PlainRocks.Collect:61", 2d,
                        $"PlainRocks.Collect: returns (line 90) - inputs (table={table}, into={into})");
                }

                return;
            }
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
