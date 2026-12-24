// TestHooks.Part3.cs - Part 3 of TestHooks (split out so the class stays under the size limit)

using System;
using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>Part 3 of TestHooks (split out so the class stays under the size limit).</summary>
internal static partial class TestHooks
{
    /// The long-range search from the player for wood: "none" or "&lt;flat metres&gt; m &lt;item&gt;".
    [TestHook("stt.farSearch")]
    private static string FarSearch()
    {
        Player p = Player.m_localPlayer;
        Vector3 pos;
        string item;
        bool found = FarSources.FindFar(p.transform.position,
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
        bool found = FarSources.FindFar(p.transform.position,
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
        SpotTarget = at;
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

        BackpackFillHooks.FillBackpack(troll);
        int stacks = BackpackFillHooks.BackpackStacks(troll);
        ModLog.Info("TestHooks: stt.rememberSpotAndFill spot " + SpotTarget.ToString("F0", CultureInfo.InvariantCulture)
                                                               + ", player at " +
                                                               Player.m_localPlayer.transform.position.ToString("F0",
                                                                   CultureInfo.InvariantCulture) + ", " + stacks
                                                               + " stack(s) in the pack");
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

    /// D-174 (review: spot-return must COMPLETE): the troll stands within `metres` of its remembered farm spot.
    /// Expected outcome: false without a farmer / spot.
    [TestHook("stt.reachedSpot")]
    private static bool ReachedSpot(GameObject troll, float metres)
    {
        if (SpotTarget == Vector3.zero)
        {
            return SpotTarget != Vector3.zero;
        }

        float d = HubGeometry.Flat(SpotTarget - troll.transform.position);
        if (d <= metres)
        {
            ModLog.Info("TestHooks: the troll reached its remembered spot ("
                        + d.ToString("F1", CultureInfo.InvariantCulture) + " m)");
        }

        return d <= metres;
    }

    // ---- hubs
    // -----------------------------------------------------------------------------------------------------------------

    // ---- walk back to the hub (D-162)
    // --------------------------------------------------------------------------------------------------------------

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
        string s = "moved " + HubGeometry.Flat(troll.transform.position - was).ToString("F1",
                       CultureInfo.InvariantCulture) + " m, " +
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
