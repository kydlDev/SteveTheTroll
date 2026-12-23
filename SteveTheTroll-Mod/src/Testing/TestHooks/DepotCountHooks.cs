// DepotCountHooks.cs - Test hooks: how much lies in the depots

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

/// <summary>Test hooks: how much lies in the depots.</summary>
internal static class DepotCountHooks
{
    /// Quantity of `prefab` in every depot chest of this player (from the chests' ZDOs: works where the depot area is
    /// not loaded).
    internal static int DepotQuantity(string prefab)
    {
        GameObject drop = ObjectDB.instance.GetItemPrefab(prefab);
        string shared = drop != null ? drop.GetComponent<ItemDrop>().m_itemData.m_shared.m_name : prefab;
        int loaded;
        int chests;
        int mine;
        int fromZdo;
        var seen = new HashSet<ZDOID>();
        int n = CountLoaded(shared, seen, out loaded);
        n += CountSaved(shared, seen, out chests, out mine, out fromZdo);
        ModLog.Info("DepotCountHooks: depot " + prefab + " " + n + " (chest ZDOs " + chests +
                    ", this player's depot chests " + mine + ", loaded " + loaded + ", read from ZDO " + fromZdo + ")");
        return n;
    }

    internal static int StackOf(Inventory inv, string shared)
    {
        int n = 0;
        foreach (ItemDrop.ItemData it in inv.GetAllItems())
        {
            if (it.m_shared.m_name == shared)
            {
                n += it.m_stack;
            }
        }

        return n;
    }

    internal static bool IsMyDepot(ZDO z)
    {
        return z.GetBool(TrollDepot.FlagKey) && z.GetLong(TrollDepot.OwnerKey) == TestHooks.Me;
    }

    // Loaded depot chests: their live inventory (what TrollDepot.Unload wrote, saved or not).
    internal static int CountLoaded(string shared, HashSet<ZDOID> seen, out int loaded)
    {
        int n = 0;
        loaded = 0;
        foreach (Container c in Object.FindObjectsByType<Container>(FindObjectsSortMode.None))
        {
            ZNetView v = c != null ? c.GetComponent<ZNetView>() : null;
            if (v != null && v.IsValid() && IsMyDepot(v.GetZDO()))
            {
                seen.Add(v.GetZDO().m_uid);
                loaded++;
                n += StackOf(c.GetInventory(), shared);
            }
        }

        return n;
    }

    // Unloaded ones: the inventory the game saved in the chest's ZDO.
    internal static int CountSaved(string shared, HashSet<ZDOID> seen, out int chests, out int mine, out int fromZdo)
    {
        int n = 0;
        chests = 0;
        mine = 0;
        fromZdo = 0;
        var list = new List<ZDO>();
        int idx = 0;
        int guard = 0;
        bool scanDone;
        do
        {
            scanDone = ZDOMan.instance.GetAllZDOsWithPrefabIterative(DepotData.ChestPrefab, list, ref idx);
        } while (!scanDone && guard++ < TestHooks.MaxScanSteps);

        foreach (ZDO z in list)
        {
            chests++;
            if (IsMyDepot(z))
            {
                mine++;
                if (!seen.Contains(z.m_uid))
                {
                    n += CountOne(z, shared, ref fromZdo);
                }
            }
        }

        return n;
    }

    // 2026-11-06 (run 144859: 8 chests, all read 0 while the next test found 4800 Wood in them): one line per chest
    // says whether it is empty because nothing was saved, or because it was never read.
    internal static int CountOne(ZDO z, string shared, ref int fromZdo)
    {
        int n = 0;
        string data = z.GetString(ZDOVars.s_items);
        ZNetView inst = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(z) : null;
        Container inner = inst != null ? inst.GetComponentInChildren<Container>() : null;
        string containerText = "none on it/children";
        if (inner != null)
        {
            containerText = inner.GetInventory().GetAllItems().Count + " stack(s), " +
                            inner.GetInventory().CountItems(shared) + " of it";
        }

        string sceneText = inst != null ? "yes, Container " + containerText : "no";
        ModLog.Info("DepotCountHooks: depot chest ZDO " + z.m_uid + " at "
            + z.GetPosition().ToString("F1", CultureInfo.InvariantCulture) +
                    ", saved items string " + data.Length + " chars, object loaded false, owner " + z.GetOwner() +
                    ", persistent " + z.Persistent + ", scene instance " + sceneText + ", ZDO keys: items " +
                    data.Length + " / ZDO owner sector " + z.GetSector());
        if (data.Length > 0)
        {
            var inv = new Inventory("depot", null, 8, 8);
            inv.Load(new ZPackage(data));
            fromZdo++;
            n = StackOf(inv, shared);
        }
        else if (inner != null)
        {
            n = inner.GetInventory()
                .CountItems(shared); // a live chest the scan above missed (Container below the ZNetView)
        }
        else
        {
            // nothing else to do for this case
        }

        return n;
    }
}
