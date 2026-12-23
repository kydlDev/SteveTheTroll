// BackpackWindowTestHooks.cs - Hooks of the one-window troll backpack and of the depot spread (user 2026-12-11)

using System;
using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;
using UnityEngine.UI;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>Hooks of the one-window troll backpack and of the depot spread (user 2026-12-11).</summary>
internal static partial class TestHooks
{
    private static readonly Action<Container> SaveNow =
        AccessTools.MethodDelegate<Action<Container>>(AccessTools.Method(typeof(Container), "Save"));

    /// E on the troll's backpack as the player does (the real BackpackStore.Open). Expected outcome: whether the open
    /// request was sent.
    [TestHook("stt.openBackpack")]
    private static bool OpenBackpack(GameObject troll)
    {
        return BackpackStore.Open(troll.GetComponent<Character>(), Player.m_localPlayer);
    }

    /// Closes the container window of the player. Expected outcome: whether the window is shut afterwards.
    [TestHook("stt.closeBackpack")]
    private static bool CloseBackpack()
    {
        InventoryGui.instance.Hide();
        return !InventoryGui.IsVisible();
    }

    /// The window's inventory: "rows|stacks" (16 rows for the 4 chests of 4 rows).
    [TestHook("stt.backpackWindow")]
    private static string BackpackWindow(GameObject troll)
    {
        Container store = BackpackStore.Store(troll.GetComponent<Character>());
        Inventory inv = store != null ? store.GetInventory() : null;
        return inv == null ? "no window" : inv.GetHeight() + "|" + inv.NrOfItems();
    }

    /// Moves the stack at row `fromRow` of the open window to row `toRow` (column 0) and saves, as a drag in the window
    /// does. Expected outcome: true when moved.
    [TestHook("stt.backpackWindowMove")]
    private static bool BackpackWindowMove(GameObject troll, int fromRow, int toRow)
    {
        Container store = BackpackStore.Store(troll.GetComponent<Character>());
        Inventory inv = store.GetInventory();
        ItemDrop.ItemData item = null;
        foreach (ItemDrop.ItemData it in inv.GetAllItems())
        {
            if (it.m_gridPos.y == fromRow)
            {
                item = it;
                break;
            }
        }

        if (item == null || inv.GetItemAt(0, toRow) != null)
        {
            return false;
        }

        item.m_gridPos = new Vector2i(0, toRow);
        SaveNow(store);
        return true;
    }

    /// Stacks in saved chest `chest` of the troll's backpack (read from its ZDO).
    [TestHook("stt.backpackChestStacks")]
    private static int BackpackChestStacks(GameObject troll, int chest)
    {
        return BackpackStore.Read(TrollTaming.Zdo(troll.GetComponent<Character>()), chest).NrOfItems();
    }

    /// Scrolls the open window's grid (1 = top, 0 = bottom). Expected outcome: the scrollbar value now.
    [TestHook("stt.scrollBackpack")]
    private static float ScrollBackpack(float value)
    {
        Scrollbar bar = InventoryGui.instance.ContainerGrid.m_scrollbar;
        if (bar == null)
        {
            return -1f;
        }

        bar.value = value;
        return bar.value;
    }

    /// The real unload of the troll into the depots round the player (TrollDepot.Unload). Expected outcome:
    /// "moved|left".
    [TestHook("stt.depotUnload")]
    private static string DepotUnload(GameObject troll)
    {
        int left;
        int moved = TrollDepot.Unload(troll.GetComponent<Character>(), Player.m_localPlayer.transform.position, Me,
            out left);
        return moved + "|" + left;
    }

    /// Stacks in each of the depot's chests, e.g. "3|3|3|3".
    [TestHook("stt.depotSpread")]
    private static string DepotSpreadOf(GameObject frame)
    {
        var parts = new List<string>();
        foreach (Container c in TrollDepotBuild.ChestsOf(frame))
        {
            parts.Add(c.GetInventory().NrOfItems().ToString());
        }

        return string.Join("|", parts.ToArray());
    }
}
