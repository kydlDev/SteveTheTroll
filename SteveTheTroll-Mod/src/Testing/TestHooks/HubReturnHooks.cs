// HubReturnHooks.cs - Test hooks: Troll Hubs and the way back to them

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

/// <summary>Test hooks: Troll Hubs and the way back to them.</summary>
internal static class HubReturnHooks
{
    private const float SameHeightMetres = 15f;

    /// A hub of the player at a place relative to the player (no building: only its ZDO, which is all the registry
    /// reads).
    [TestHook("stt.addHub")]
    internal static int AddHub(int number, float dx, float dz, string owner)
    {
        Player p = Player.m_localPlayer;
        long who = owner == "other" ? TestHooks.Me + 777 : TestHooks.Me;
        // 2026-11-09 (analysis of instruction-latency): the player's height was copied, so on sloping ground the hub
        // floated up to ~1.8 m above the terrain; the troll's home goal then had no navmesh path while the ground
        // beneath had one. The hub stands on the ground like a built one. Where the zone is not loaded the game has no
        // ground height to give (-10000, or 0): an answer more than 15 m from the player's height is not taken, the
        // player's height stays as before.
        Vector3 hubAt = p.transform.position + new Vector3(dx, 0f, dz);
        float ground = ZoneSystem.instance.GetGroundHeight(hubAt);
        if (Mathf.Abs(ground - hubAt.y) < SameHeightMetres)
        {
            hubAt.y = ground;
        }

        ZDO z = ZDOMan.instance.CreateNewZDO(hubAt, HubData.PrefabName.GetStableHashCode());
        z.SetPrefab(HubData.PrefabName
            .GetStableHashCode()); // CreateNewZDO ignores its prefab argument in this game version
        z.Persistent =
            // D-173 (run 161451): a raw ZDO is not persistent - when the player went 400 m away its zone unloaded and
            // the game DELETED the test hub ("0 Troll Hub(s) known")
            true;
        z.Set(HubRegistry.OwnerKey, who);
        z.Set(HubRegistry.OwnerNameKey, owner == "other" ? "Other" : p.GetPlayerName());
        z.Set(HubRegistry.NumberKey,
            number); // D-174 (review): the old "z.Persistent = false" here undid the line above - removed
        TestHooks.FakeHubs.Add(z);
        int known = HubRegistry.All(true).Count;
        var scan = new List<ZDO>();
        int idx = 0;
        int guard = 0;
        bool scanDone;
        do
        {
            scanDone = ZDOMan.instance.GetAllZDOsWithPrefabIterative(HubData.PrefabName, scan, ref idx);
        } while (!scanDone && guard++ < TestHooks.MaxScanSteps);

        ModLog.Info("HubReturnHooks: addHub " + number + " owner " + who + " prefab " + z.GetPrefab() + " (want " +
                    HubData.PrefabName.GetStableHashCode() + "), no " + z.GetInt(HubRegistry.NumberKey, -1) +
                    ", sector " + z.GetSector() + ", registry knows " + known + ", raw scan finds " + scan.Count +
                    ", ZDOMan.GetZDO " + (ZDOMan.instance.GetZDO(z.m_uid) != null));
        return known;
    }

    [TestHook("stt.clearHubs")]
    internal static int ClearHubs()
    {
        int n = TestHooks.FakeHubs.Count;
        foreach (ZDO z in TestHooks.FakeHubs)
        {
            z.SetOwner(ZDOMan.GetSessionID());
            ZDOMan.instance.DestroyZDO(z);
        }

        TestHooks.FakeHubs.Clear();
        HubRegistry.All(true);
        return n;
    }

    /// The hub number the troll would use now (0 = the bed).
    [TestHook("stt.hubFor")]
    internal static int HubFor(GameObject troll)
    {
        HubRegistry.All(true);
        HubInfo h = HubRegistry.For(troll.GetComponent<Character>());
        return h != null ? h.Number : 0;
    }

    /// The idle check's walk-back decision now: 1 = the troll walks back (already or newly), 0 = not.
    [TestHook("stt.returnCheck")]
    internal static int ReturnCheck(GameObject troll)
    {
        HubRegistry.All(true);
        Character c = troll.GetComponent<Character>();
        return ReturnStart.Check(c, troll.GetComponent<MonsterAI>()) ? 1 : 0;
    }

    [TestHook("stt.returning")]
    internal static bool Returning(GameObject troll)
    {
        return troll != null && troll.GetComponent<TrollReturn>() != null;
    }

    /// Flat metres from the troll to the hub it would walk back to (-1 = none).
    [TestHook("stt.returnDistance")]
    internal static int ReturnDistance(GameObject troll)
    {
        float d;
        HubRegistry.All(true);
        return HubOfTroll.Target(troll.GetComponent<Character>(), out d) != null ? Mathf.RoundToInt(d) : -1;
    }
}
