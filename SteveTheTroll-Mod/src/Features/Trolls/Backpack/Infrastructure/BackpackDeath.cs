using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>
///     T-008c (D-062, user spec): when a tamed troll dies, everything in its backpack drops in the game's cargo crates
///     (CargoCrate, as from a sunk ship) next to it - as many crates as needed; without that prefab the items drop on
///     the ground. Runs on the troll's owner.
/// </summary>
// Harmony hook: src/Integrations/Harmony/TrollsBackpackPatches.cs, BackpackDeathHook (MIGRATION_DECISIONS A5)
internal static class BackpackDeath
{
    private const string CratePrefab = "CargoCrate";

    internal static void Prefix(Tameable __instance)
    {
        Character troll = __instance != null ? __instance.GetComponent<Character>() : null;
        if (troll == null || !troll.IsTamed() || !TrollTaming.IsTroll(troll))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackDeath.Prefix:26", 2d))
                {
                    ModLog.Every("BackpackDeath.Prefix:26", 2d,
                        $"BackpackDeath.Prefix: returns (line 26) - inputs (__instance={__instance})");
                }

                return;
            }
        }

        ZNetView view = troll.GetComponent<ZNetView>();
        if (view == null || !view.IsValid() || !view.IsOwner())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackDeath.Prefix:32", 2d))
                {
                    ModLog.Every("BackpackDeath.Prefix:32", 2d,
                        $"BackpackDeath.Prefix: returns (line 32) - inputs (__instance={__instance})");
                }

                return;
            }
        }

        ZDO zdo = view.GetZDO();
        var items = new List<ItemDrop.ItemData>();
        for (int i = 0; i < BackpackStore.ChestCount; i++)
        {
            Inventory inv = BackpackStore.Read(zdo, i);
            items.AddRange(inv.GetAllItems());
            BackpackStore.Write(zdo, i, new Inventory("", null, 1, 1));
        }

        if (items.Count == 0)
        {
            ModLog.Verbose("BackpackDeath: " + TrollTaming.Tag(troll) + " died with an empty backpack");
            return;
        }

        int crates = Drop(items, troll.transform.position + Vector3.up);
        ModLog.Info("BackpackDeath: " + TrollTaming.Tag(troll) + " died - " + items.Count + " stack(s) dropped in " +
                    crates + " cargo crate(s)");
        if (TrollTaming.Owner(troll) == (Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : -1L))
        {
            Notify.Show(Loc.T("stevethetroll_backpack_dropped", __instance.GetHoverName(), crates.ToString()),
                Notify.Kind.Death);
        }
    }

    // Expected outcome: the number of crates used (0 = dropped on the ground).
    private static int Drop(List<ItemDrop.ItemData> items, Vector3 at)
    {
        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(CratePrefab) : null;
        if (prefab == null)
        {
            ModLog.Warn("BackpackDeath: no '" + CratePrefab + "' prefab - the items drop on the ground");
            foreach (ItemDrop.ItemData it in items)
            {
                ItemDrop.DropItem(it, it.m_stack, at + Random.insideUnitSphere, Quaternion.identity);
            }

            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackDeath.Drop:72", 2d))
                {
                    ModLog.Every("BackpackDeath.Drop:72", 2d,
                        $"BackpackDeath.Drop: returns 0 (line 72) - inputs (items={items}, at={at})");
                }

                return 0;
            }
        }

        int crates = 0;
        Inventory inv = null;
        foreach (ItemDrop.ItemData it in items)
        {
            if (inv == null || !inv.CanAddItem(it))
            {
                GameObject go = Object.Instantiate(prefab, at + new Vector3(crates * 1.2f, 0.5f, 0f),
                    Quaternion.identity);
                Container c = go.GetComponent<Container>();
                if (c == null)
                {
                    ModLog.Warn("BackpackDeath: '" + CratePrefab + "' has no Container");
                    return crates;
                }

                inv = c.GetInventory();
                crates++;
            }

            inv.AddItem(it);
        }

        {
            int dropResult = crates;
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackDeath.Drop:97", 2d))
            {
                ModLog.Every("BackpackDeath.Drop:97", 2d, $"BackpackDeath.Drop: returns {dropResult} (line 97)");
            }

            return dropResult;
        }
    }
}
