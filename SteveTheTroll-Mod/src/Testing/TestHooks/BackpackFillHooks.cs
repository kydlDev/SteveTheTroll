// BackpackFillHooks.cs - Test hooks: puts things into a backpack

using System.Linq;
using SteveTheTroll.Core;
using System.Collections.Generic;
using System.Globalization;
using System;
using HarmonyLib;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Presentation.Hub.Registration;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>Test hooks: puts things into a backpack.</summary>
internal static class BackpackFillHooks
{
    private const int MostWoodStacks = 500;
    private const int WoodPerStack = 20;

    internal static ItemDrop.ItemData Item(string prefab, int count)
    {
        GameObject p = ObjectDB.instance.GetItemPrefab(prefab);
        if (p == null)
        {
            throw new InvalidOperationException("item " + prefab + " not found");
        }

        ItemDrop.ItemData it = p.GetComponent<ItemDrop>().m_itemData.Clone();
        it.m_dropPrefab =
            p; // a prefab's template item has none; without it Inventory.Save writes "" and Load drops the stack
        it.m_stack = count;
        it.m_quality = 1;
        it.m_durability = it.GetMaxDurability();
        return it;
    }

    /// Puts one stack into the first backpack chest with room, through the real store. Returns the chest index (-1 =
    /// full).
    [TestHook("stt.pack")]
    internal static int Pack(GameObject troll, string prefab, int count)
    {
        ZDO z = TrollTaming.Zdo(troll.GetComponent<Character>());
        return BackpackStore.TryAdd(z, Item(prefab, count), null);
    }

    /// Fills every slot of the backpack with Wood stacks. Returns the number of stacks.
    [TestHook("stt.fillBackpack")]
    internal static int FillBackpack(GameObject troll)
    {
        ZDO z = TrollTaming.Zdo(troll.GetComponent<Character>());
        int n = 0;
        while (n < MostWoodStacks && BackpackStore.TryAdd(z, Item("Wood", WoodPerStack), null) >= 0)
        {
            n++;
        }

        int had;
        TestHooks.Filled.TryGetValue(z.m_uid, out had);
        TestHooks.Filled[z.m_uid] = had + n * WoodPerStack; // D-174: item conservation (stt.followedConserved)
        // 2026-11-08 (agent24-w1: "240 stack(s) filled" - n counts the ADDS of 20 Wood, a stack holds 50, so the 96
        // slots took 240 adds): the stacks the pack really holds after the fill are what an unload must deliver (the
        // ledger counts stacks moved)
        int usedAfter;
        int slotsAfter;
        BackpackStore.Fill(z, out usedAfter, out slotsAfter);
        TestHooks.FilledStacks[z.m_uid] = usedAfter;
        return n;
    }

    [TestHook("stt.backpackStacks")]
    internal static int BackpackStacks(GameObject troll)
    {
        int used;
        int slots;
        BackpackStore.Fill(TrollTaming.Zdo(troll.GetComponent<Character>()), out used, out slots);
        return used;
    }

    /// True when the backpack holds at most the given number of stacks. A troll that has unloaded goes back to farming
    /// and fills the pack again, so "exactly 0" is a race; "emptied to a few stacks" is what the scenario means.
    [TestHook("stt.backpackAtMost")]
    internal static bool BackpackAtMost(GameObject troll, int stacks)
    {
        return BackpackStacks(troll) <= stacks;
    }
}
