// BackpackDeath.cs - T-008c (D-062, user spec): when a tamed troll dies, everything in its backpack drops ...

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
        bool ours = TryOwnTroll(__instance, out Character troll, out ZNetView view);
        if (ours)
        {
            Spill(__instance, troll, view.GetZDO());
        }

        if (RuleLog.IsOn() && RuleLog.Due("BackpackDeath.Prefix:47", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackDeath.Prefix:47", RuleLog.StatusSeconds,
                $"BackpackDeath.Prefix: returns - ours {ours} - inputs (__instance={__instance})");
        }
    }

    // Expected outcome: true with the troll and its view when it is a tamed troll this client owns.
    private static bool TryOwnTroll(Tameable instance, out Character troll, out ZNetView view)
    {
        troll = instance != null ? instance.GetComponent<Character>() : null;
        view = troll != null && troll.IsTamed() && TrollTaming.IsTroll(troll) ? troll.GetComponent<ZNetView>() : null;
        bool ours = view != null && view.IsValid() && view.IsOwner();
        if (RuleLog.IsOn() && RuleLog.Due("BackpackDeath.TryOwnTroll:47", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackDeath.TryOwnTroll:47", RuleLog.StatusSeconds,
                $"BackpackDeath.TryOwnTroll: returns {ours} - inputs (instance={instance})");
        }

        return ours;
    }

    // The troll died: its whole backpack is emptied into cargo crates (or onto the ground) and the owner is told.
    private static void Spill(Tameable instance, Character troll, ZDO zdo)
    {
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
        }
        else
        {
            int crates = Drop(items, troll.transform.position + Vector3.up);
            ModLog.Info("BackpackDeath: " + TrollTaming.Tag(troll) + " died - " + items.Count +
                        " stack(s) dropped in " + crates + " cargo crate(s)");
            if (TrollTaming.Owner(troll) == (Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : -1L))
            {
                Notify.Show(Loc.T("stevethetroll_backpack_dropped", instance.GetHoverName(), crates.ToString()),
                    Notify.Kind.Death);
            }
        }
    }

    // Expected outcome: the number of crates used (0 = dropped on the ground).
    private static int Drop(List<ItemDrop.ItemData> items, Vector3 at)
    {
        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(CratePrefab) : null;
        int crates = prefab == null ? DropOnGround(items, at) : FillCrates(prefab, items, at);
        if (RuleLog.IsOn() && RuleLog.Due("BackpackDeath.Drop:87", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackDeath.Drop:87", RuleLog.StatusSeconds, $"BackpackDeath.Drop: returns {crates}");
        }

        return crates;
    }

    // No crate prefab: every stack falls on the ground. Expected outcome: 0 crates.
    private static int DropOnGround(List<ItemDrop.ItemData> items, Vector3 at)
    {
        ModLog.Warn("BackpackDeath: no '" + CratePrefab + "' prefab - the items drop on the ground");
        foreach (ItemDrop.ItemData it in items)
        {
            ItemDrop.DropItem(it, it.m_stack, at + Random.insideUnitSphere, Quaternion.identity);
        }

        if (RuleLog.IsOn() && RuleLog.Due("BackpackDeath.DropOnGround:105", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackDeath.DropOnGround:105", RuleLog.StatusSeconds,
                $"BackpackDeath.DropOnGround: returns 0 - inputs (items={items.Count}, at={at})");
        }

        return 0;
    }

    // The stacks go into cargo crates, a new crate (1.2 m further along) when one is full. Expected outcome: the number
    // of crates made (stops early when a crate has no Container).
    private static int FillCrates(GameObject prefab, List<ItemDrop.ItemData> items, Vector3 at)
    {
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
                    break;
                }

                inv = c.GetInventory();
                crates++;
            }

            inv.AddItem(it);
        }

        if (RuleLog.IsOn() && RuleLog.Due("BackpackDeath.FillCrates:139", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackDeath.FillCrates:139", RuleLog.StatusSeconds, $"BackpackDeath.FillCrates: returns {crates}");
        }

        return crates;
    }
}
