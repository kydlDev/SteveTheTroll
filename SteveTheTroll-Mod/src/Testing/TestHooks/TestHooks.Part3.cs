// TestHooks.Part3.cs - Part 3 of TestHooks (split out so the class stays under the size limit)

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

/// <summary>Part 3 of TestHooks (split out so the class stays under the size limit).</summary>
internal static partial class TestHooks
{
    private const float SameHeightMetres = 15f;
    private const int WoodStack = 50;
    private const int MostStacks = 1000;

    /// The long-range search from the player for wood: "none" or "&lt;flat metres&gt; m &lt;item&gt;".
    [TestHook("stt.farSearch")]
    private static string FarSearch()
    {
        Player p = Player.m_localPlayer;
        Vector3 pos;
        string item;
        bool found = TrollFarming.FindFar(p.transform.position,
            new TrollFarming.SearchRange(ModSettings.FarmLongRange.Value, ModSettings.FarmMaxRange.Value), 10,
            new[] { new TrollFocus.Goal("Wood") }, null, out pos, out item);
        return found ? Mathf.RoundToInt(HubGeometry.Flat(pos - p.transform.position)) + " m " + item : "none";
    }

    /// Flat metres to the nearest long-range wood source (-1 = none). The lab world has real trees, so suites assert
    /// limits, not exact values.
    [TestHook("stt.farMetres")]
    private static int FarMetres()
    {
        Player p = Player.m_localPlayer;
        Vector3 pos;
        string item;
        bool found = TrollFarming.FindFar(p.transform.position,
            new TrollFarming.SearchRange(ModSettings.FarmLongRange.Value, ModSettings.FarmMaxRange.Value), 10,
            new[] { new TrollFocus.Goal("Wood") }, null, out pos, out item);
        return found ? Mathf.RoundToInt(HubGeometry.Flat(pos - p.transform.position)) : -1;
    }

    /// D-176 (far-search: `max` on a wait-until is not a documented comparison): true when no long-range wood source is
    /// found, or the nearest is at most `maxMetres` away.
    [TestHook("stt.farMetresWithin")]
    private static bool FarMetresWithin(int maxMetres)
    {
        int m = FarMetres();
        return m < 0 || m <= maxMetres;
    }

    /// The troll remembers a farm spot `dx`,`dz` metres from the player, as if it had broken a tree there.
    [TestHook("stt.rememberSpot")]
    private static bool RememberSpot(GameObject troll, float dx, float dz)
    {
        TrollFarmer f = troll.GetComponent<TrollFarmer>();
        if (f == null)
        {
            return false;
        }

        Vector3 at = Player.m_localPlayer.transform.position + new Vector3(dx, 0f, dz);
        _spotTarget = at;
        return f.Spots.Remember(at);
    }

    /// 2026-11-09 (agent24-y2: the troll swung at a fresh log 0.1 s after stt.rememberSpot - each NEW source it works
    /// on is remembered, so the injected place was overwritten and it walked to the log): the spot is injected and the
    /// backpack filled IN ONE CALL (one frame), and only while the troll works on a source it already remembered
    /// (SpotSettled; y4: a swing at a NEW source replaced it anyway) - the test polls it with a wait, as
    /// stt.fillAndKill does, so no swing can come between the two. Expected outcome: the stacks in the pack (0 = not
    /// filled or not written).
    [TestHook("stt.rememberSpotAndFill")]
    private static int RememberSpotAndFill(GameObject troll, float dx, float dz)
    {
        TrollFarmer farmer = troll.GetComponent<TrollFarmer>();
        if (farmer == null || !farmer.SpotSettled)
        {
            return 0; // not between two sources: nothing is written, the test polls again
        }

        if (!RememberSpot(troll, dx, dz))
        {
            return 0;
        }

        FillBackpack(troll);
        int stacks = BackpackStacks(troll);
        ModLog.Info("TestHooks: stt.rememberSpotAndFill spot " + _spotTarget.ToString("F0", CultureInfo.InvariantCulture) + ", player at " +
                    Player.m_localPlayer.transform.position.ToString("F0", CultureInfo.InvariantCulture) + ", " + stacks + " stack(s) in the pack");
        return stacks;
    }

    /// Flat metres from the troll to its remembered spot (-1 = none).
    [TestHook("stt.spotDistance")]
    private static int SpotDistance(GameObject troll)
    {
        TrollFarmer f = troll.GetComponent<TrollFarmer>();
        if (f == null)
        {
            return -NoTroll;
        }

        Vector3 s;
        if (!f.Spots.Spot(out s))
        {
            return -1;
        }

        s.y = troll.transform.position.y;
        return Mathf.RoundToInt(Vector3.Distance(s, troll.transform.position));
    }

    [TestHook("stt.travelling")]
    private static bool Travelling(GameObject troll)
    {
        TrollFarmer f = troll.GetComponent<TrollFarmer>();
        return f != null && f.Travelling;
    }

    // ---- depot
    // -----------------------------------------------------------------------------------------------------------------

    [TestHook("stt.spawnDepot")]
    private static GameObject SpawnDepot(Vector3 position)
    {
        GameObject frame = TrollDepotBuild.Place(position, Quaternion.identity, Me);
        if (frame == null)
        {
            throw new InvalidOperationException("depot prefab missing");
        }

        return frame;
    }

    [TestHook("stt.depotChests")]
    private static int DepotChests(GameObject frame)
    {
        return TrollDepotBuild.ChestsOf(frame).Count;
    }

    /// Items in chest `index` of the depot (the chests are the real Containers).
    [TestHook("stt.depotPut")]
    private static bool DepotPut(GameObject frame, int index, string prefab, int count)
    {
        List<Container> c = TrollDepotBuild.ChestsOf(frame);
        return index < c.Count && c[index].GetInventory().AddItem(Item(prefab, count));
    }

    [TestHook("stt.depotTake")]
    private static int DepotTake(GameObject frame, int index = -1)
    {
        int n = 0;
        int i = -1;
        foreach (Container c in TrollDepotBuild.ChestsOf(frame))
        {
            i++;
            if (index >= 0 && i != index)
            {
                continue;
            }

            Inventory inv = c.GetInventory();
            foreach (ItemDrop.ItemData it in new List<ItemDrop.ItemData>(inv.GetAllItems()))
            {
                inv.RemoveItem(it);
                n++;
            }
        }

        return n;
    }

    /// D-174 (review: depot fallback in a live world): every chest of the depot filled to the last slot with Wood.
    /// Expected outcome: stacks added.
    [TestHook("stt.depotFill")]
    private static int DepotFill(GameObject frame)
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
                c.GetInventory().AddItem(Item("Wood", WoodStack));
                n++;
            }
        }

        return n;
    }

    /// D-174 (review: spot-return must COMPLETE): the troll stands within `metres` of its remembered farm spot.
    /// Expected outcome: false without a farmer / spot.
    [TestHook("stt.reachedSpot")]
    private static bool ReachedSpot(GameObject troll, float metres)
    {
        if (_spotTarget == Vector3.zero)
        {
            return _spotTarget != Vector3.zero;
        }

        float d = HubGeometry.Flat(_spotTarget - troll.transform.position);
        if (d <= metres)
        {
            ModLog.Info("TestHooks: the troll reached its remembered spot (" + d.ToString("F1", CultureInfo.InvariantCulture) + " m)");
        }

        return d <= metres;
    }

    [TestHook("stt.depotItems")]
    private static int DepotItems(GameObject frame)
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
    private static string DepotWindow(GameObject frame, bool open)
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
    private static string DepotReserve(GameObject frame)
    {
        foreach (Container c in TrollDepotBuild.ChestsOf(frame))
        {
            TrollDepot.ReserveForTest(c);
        }

        return "reserved";
    }

    [TestHook("stt.depotAlive")]
    private static bool DepotAlive(GameObject frame)
    {
        return frame != null;
    }

    /// Frames of troll depots in the world (flagged chests are counted too).
    [TestHook("stt.depotCount")]
    private static int DepotCount()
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

    // ---- hubs
    // -----------------------------------------------------------------------------------------------------------------

    /// A hub of the player at a place relative to the player (no building: only its ZDO, which is all the registry
    /// reads).
    [TestHook("stt.addHub")]
    internal static int AddHub(int number, float dx, float dz, string owner)
    {
        Player p = Player.m_localPlayer;
        long who = owner == "other" ? Me + 777 : Me;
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
        FakeHubs.Add(z);
        int known = HubRegistry.All(true).Count;
        var scan = new List<ZDO>();
        int idx = 0;
        int guard = 0;
        bool scanDone;
        do
        {
            scanDone = ZDOMan.instance.GetAllZDOsWithPrefabIterative(HubData.PrefabName, scan, ref idx);
        } while (!scanDone && guard++ < MaxScanSteps);

        ModLog.Info("TestHooks: addHub " + number + " owner " + who + " prefab " + z.GetPrefab() + " (want " +
                    HubData.PrefabName.GetStableHashCode() + "), no " + z.GetInt(HubRegistry.NumberKey, -1) +
                    ", sector " + z.GetSector() + ", registry knows " + known + ", raw scan finds " + scan.Count +
                    ", ZDOMan.GetZDO " + (ZDOMan.instance.GetZDO(z.m_uid) != null));
        return known;
    }

    [TestHook("stt.clearHubs")]
    private static int ClearHubs()
    {
        int n = FakeHubs.Count;
        foreach (ZDO z in FakeHubs)
        {
            z.SetOwner(ZDOMan.GetSessionID());
            ZDOMan.instance.DestroyZDO(z);
        }

        FakeHubs.Clear();
        HubRegistry.All(true);
        return n;
    }

    /// The hub number the troll would use now (0 = the bed).
    [TestHook("stt.hubFor")]
    private static int HubFor(GameObject troll)
    {
        HubRegistry.All(true);
        HubInfo h = HubRegistry.For(troll.GetComponent<Character>());
        return h != null ? h.Number : 0;
    }

    // ---- walk back to the hub (D-162)
    // --------------------------------------------------------------------------------------------------------------

    /// The idle check's walk-back decision now: 1 = the troll walks back (already or newly), 0 = not.
    [TestHook("stt.returnCheck")]
    private static int ReturnCheck(GameObject troll)
    {
        HubRegistry.All(true);
        Character c = troll.GetComponent<Character>();
        return TrollReturn.Check(c, troll.GetComponent<MonsterAI>()) ? 1 : 0;
    }

    [TestHook("stt.returning")]
    private static bool Returning(GameObject troll)
    {
        return troll != null && troll.GetComponent<TrollReturn>() != null;
    }

    /// Flat metres from the troll to the hub it would walk back to (-1 = none).
    [TestHook("stt.returnDistance")]
    private static int ReturnDistance(GameObject troll)
    {
        float d;
        HubRegistry.All(true);
        return TrollReturn.Target(troll.GetComponent<Character>(), out d) != null ? Mathf.RoundToInt(d) : -1;
    }

    /// A follow order for the local player (on) or none (off).
    [TestHook("stt.follow")]
    private static bool Follow(GameObject troll, bool on)
    {
        MonsterAI ai = troll.GetComponent<MonsterAI>();
        ai.SetFollowTarget(on ? Player.m_localPlayer.gameObject : null);
        return ai.GetFollowTarget() != null;
    }

    /// D-239: "following" while the troll has a follow target, else "free".
    [TestHook("stt.followState")]
    private static string FollowState(GameObject troll)
    {
        MonsterAI ai = troll.GetComponent<MonsterAI>();
        return ai != null && ai.GetFollowTarget() != null ? "following" : "free";
    }

    // ---- health / figures
    // -----------------------------------------------------------------------------------------------------------------

    /// One pass of the runtime health monitor now; returns the number of problems it found.
    [TestHook("stt.health")]
    private static int Health()
    {
        RuntimeHealth.RunNow();
        return RuntimeHealth.LastProblems;
    }

    [TestHook("stt.healthText")]
    private static string HealthText()
    {
        return RuntimeHealth.LastText;
    }

    /// D-176 (instruction-latency, fix8: 12 m of 15 m in 5 s with no way to see why): one timeline sample - flat metres
    /// moved since stt.mark, net metres gained towards the hub, real speed and the order of the troll (the test calls
    /// it once a second). Expected outcome: the text.
    [TestHook("stt.moveSample")]
    private static string MoveSample(GameObject troll)
    {
        Vector3 was;
        if (!Marks.TryGetValue(troll.GetInstanceID(), out was))
        {
            throw new InvalidOperationException("stt.mark was not called");
        }

        Character c = troll.GetComponent<Character>();
        HubRegistry.All(true);
        HubInfo hub = HubRegistry.For(c);
        float gained = hub != null
            ? HubGeometry.Flat(hub.Pos - was) - HubGeometry.Flat(hub.Pos - troll.transform.position)
            : float.NaN;
        string s = "moved " + HubGeometry.Flat(troll.transform.position - was).ToString("F1", CultureInfo.InvariantCulture) + " m, " +
                   gained.ToString("F1", CultureInfo.InvariantCulture) + " m closer to the hub, real speed " +
                   c.GetVelocity().magnitude.ToString("F1", CultureInfo.InvariantCulture) + " m/s";
        ModLog.Info("TestHooks: moveSample - " + s);
        return s;
    }

    /// D-176 (far-troll-goes-home-clear-route: "moved >= 30" did not say whether it moved TOWARD home): flat metres the
    /// troll is closer to its hub than it was at stt.mark (negative = further away). Query only - safe to poll in `wait
    /// until` with `min`. Throws when stt.mark was not called or the troll has no hub.
    [TestHook("stt.progressTowardHub")]
    private static float ProgressTowardHub(GameObject troll)
    {
        Vector3 was;
        if (!Marks.TryGetValue(troll.GetInstanceID(), out was))
        {
            throw new InvalidOperationException("stt.mark was not called");
        }

        HubRegistry.All(true);
        HubInfo hub = HubRegistry.For(troll.GetComponent<Character>());
        if (hub == null)
        {
            throw new InvalidOperationException("the troll has no hub");
        }

        // 2026-11-07 (review of full runs 1-3): the metres were rounded to whole numbers, so 0.7 m passed "min 1" and
        // 9.9 m passed "min 10" - the exact distance is compared now
        return HubGeometry.Flat(hub.Pos - was) - HubGeometry.Flat(hub.Pos - troll.transform.position);
    }
}
