// DepotTestHooks.cs - Test hooks: makes, fills and reads depots

using System.Collections.Generic;
using System.Globalization;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>Test hooks: makes, fills and reads depots.</summary>
internal static class DepotTestHooks
{
    private const int WoodStack = 50;
    private const int MostStacks = 1000;

    [TestHook("stt.spawnDepot")]
    internal static GameObject SpawnDepot(Vector3 position)
    {
        GameObject frame = TrollDepotBuild.Place(position, Quaternion.identity, TestHooks.Me);
        if (frame == null)
        {
            throw new InvalidOperationException("depot prefab missing");
        }

        return frame;
    }

    [TestHook("stt.depotChests")]
    internal static int DepotChests(GameObject frame)
    {
        return TrollDepotBuild.ChestsOf(frame).Count;
    }

    /// Items in chest `index` of the depot (the chests are the real Containers).
    [TestHook("stt.depotPut")]
    internal static bool DepotPut(GameObject frame, int index, string prefab, int count)
    {
        List<Container> c = TrollDepotBuild.ChestsOf(frame);
        return index < c.Count && c[index].GetInventory().AddItem(BackpackFillHooks.Item(prefab, count));
    }

    /// D-174 (review: depot fallback in a live world): every chest of the depot filled to the last slot with Wood.
    /// Expected outcome: stacks added.
    [TestHook("stt.depotFill")]
    internal static int DepotFill(GameObject frame)
    {
        int n = 0;
        foreach (Container c in TrollDepotBuild.ChestsOf(frame))
        {
            ZNetView v = c.GetComponent<ZNetView>();
            if (v != null && !v.IsOwner())
            {
                v.ClaimOwnership();
            }

            while (c.GetInventory().HaveEmptySlot() && n < MostStacks)
            {
                c.GetInventory().AddItem(BackpackFillHooks.Item("Wood", WoodStack));
                n++;
            }
        }

        return n;
    }

    [TestHook("stt.depotItems")]
    internal static int DepotItems(GameObject frame)
    {
        int n = 0;
        foreach (Container c in TrollDepotBuild.ChestsOf(frame))
        {
            n += c.GetInventory().NrOfItems();
        }

        return n;
    }

    /// A player's chest window opening / closing (Container.SetInUse, the same call the game makes).
    [TestHook("stt.depotWindow")]
    internal static string DepotWindow(GameObject frame, bool open)
    {
        List<Container> c = TrollDepotBuild.ChestsOf(frame);
        if (c.Count == 0)
        {
            throw new InvalidOperationException("no chests");
        }

        AccessTools.Method(typeof(Container), "SetInUse").Invoke(c[0], new object[] { open });
        return open ? "open" : "closed";
    }

    [TestHook("stt.depotReserve")]
    internal static string DepotReserve(GameObject frame)
    {
        foreach (Container c in TrollDepotBuild.ChestsOf(frame))
        {
            DepotReservations.ReserveForTest(c);
        }

        return "reserved";
    }

    [TestHook("stt.depotAlive")]
    internal static bool DepotAlive(GameObject frame)
    {
        return frame != null;
    }

    /// Frames of troll depots in the world (flagged chests are counted too).
    [TestHook("stt.depotCount")]
    internal static int DepotCount()
    {
        int n = 0;
        foreach (ZNetView v in Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
        {
            if (v != null && v.IsValid() && Utils.GetPrefabName(v.gameObject) == DepotPrefab.Name)
            {
                n++;
            }
        }

        return n;
    }
}
