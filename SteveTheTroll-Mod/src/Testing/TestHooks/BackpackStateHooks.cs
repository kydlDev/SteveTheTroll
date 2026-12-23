// BackpackStateHooks.cs - Test hooks: what a backpack holds

using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>Test hooks: what a backpack holds.</summary>
internal static class BackpackStateHooks
{
    [TestHook("stt.backpackSlots")]
    internal static int BackpackSlots(GameObject troll)
    {
        int used;
        int slots;
        BackpackStore.Fill(TrollTaming.Zdo(troll.GetComponent<Character>()), out used, out slots);
        return slots;
    }

    [TestHook("stt.backpackAllUsed")]
    internal static bool BackpackAllUsed(GameObject troll)
    {
        int used;
        int slots;
        BackpackStore.Fill(TrollTaming.Zdo(troll.GetComponent<Character>()), out used, out slots);
        ModLog.Info("BackpackStateHooks: backpack of " + troll.name + " - " + used + " of " + slots +
                    " slot(s) used"); // D-172: the failing run said only 'False'
        return slots > 0 && used == slots;
    }

    /// Total quantity of an item over all four chests, read back from the ZDO.
    [TestHook("stt.backpackCount")]
    internal static int BackpackCount(GameObject troll, string prefab)
    {
        ZDO z = TrollTaming.Zdo(troll.GetComponent<Character>());
        string shared = ObjectDB.instance.GetItemPrefab(prefab).GetComponent<ItemDrop>().m_itemData.m_shared.m_name;
        int n = 0;
        for (int i = 0; i < BackpackStore.ChestCount; i++)
        {
            foreach (ItemDrop.ItemData it in BackpackStore.Read(z, i).GetAllItems())
            {
                if (it.m_shared.m_name == shared)
                {
                    n += it.m_stack;
                }
            }
        }

        return n;
    }

    /// The (uncached) full state and the cached one - they must agree right after a change.
    [TestHook("stt.backpackFull")]
    internal static bool BackpackFull(GameObject troll)
    {
        return BackpackStore.IsFull(TrollTaming.Zdo(troll.GetComponent<Character>()));
    }

    [TestHook("stt.backpackFullCached")]
    internal static bool BackpackFullCached(GameObject troll)
    {
        return BackpackStore.IsFullCached(TrollTaming.Zdo(troll.GetComponent<Character>()));
    }

    /// Takes everything out of chest 0 through the real store (Read / Write).
    [TestHook("stt.unpackChest0")]
    internal static int UnpackChest0(GameObject troll)
    {
        ZDO z = TrollTaming.Zdo(troll.GetComponent<Character>());
        Inventory inv = BackpackStore.Read(z, 0);
        int n = inv.NrOfItems();
        foreach (ItemDrop.ItemData it in new List<ItemDrop.ItemData>(inv.GetAllItems()))
        {
            inv.RemoveItem(it);
        }

        BackpackStore.Write(z, 0, inv);
        return n;
    }

    /// D-173: the whole storage / cache cycle of backpack-full-cache IN ONE FRAME - fill, full, cached full, every slot
    /// used, a write through the real store, cache dropped. Between separate lab steps the troll's own AI may unload
    /// (D-173: a full troll near home unloads there), which is the plugin working, not a storage fault - so the storage
    /// test does not leave it a frame. Expected outcome: "ok", else the first check that failed with its numbers.
    [TestHook("stt.backpackCacheCycle")]
    internal static string BackpackCacheCycle(GameObject troll)
    {
        ZDO z = TrollTaming.Zdo(troll.GetComponent<Character>());
        if (z == null)
        {
            return "no ZDO";
        }

        if (BackpackStore.IsFullCached(z))
        {
            return "cached full before the fill";
        }

        int added = BackpackFillHooks.FillBackpack(troll);
        if (!BackpackStore.IsFull(z))
        {
            return "not full after " + added + " stack(s)";
        }

        if (!BackpackStore.IsFullCached(z))
        {
            return "cache says not full right after the fill";
        }

        int used;
        int slots;
        BackpackStore.Fill(z, out used, out slots);
        if (slots <= 0 || used != slots)
        {
            return "slots used " + used + " of " + slots;
        }

        int moved = UnpackChest0(troll);
        if (moved <= 0)
        {
            return "chest 0 was empty";
        }

        if (BackpackStore.IsFullCached(z))
        {
            return "cache not dropped by the write";
        }

        ModLog.Info("BackpackStateHooks: backpack cache cycle ok - " + added + " stack(s) added, " + used + " of "
            + slots +
                    " slots, " + moved + " taken out of chest 1, cache dropped");
        return "ok";
    }
}
