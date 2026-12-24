// TestHooks.Part2.cs - Part 2 of TestHooks (split out so the class stays under the size limit)

using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>Part 2 of TestHooks (split out so the class stays under the size limit).</summary>
internal static partial class TestHooks
{
    internal const int MaxScanSteps = 10000;

    /// D-174 (review): the hub exists and is the troll's, and the troll stands `min` .. `max` flat metres from it - a
    /// missing hub fails the setup at once.
    [TestHook("stt.hubDistanceInRange")]
    private static bool HubDistanceInRange(GameObject troll, float min, float max)
    {
        HubRegistry.All(true);
        HubInfo hub = HubRegistry.For(troll.GetComponent<Character>());
        if (hub == null)
        {
            ModLog.Info("TestHooks: hubDistanceInRange - the troll has no hub");
            return hub != null;
        }

        float d = HubGeometry.Flat(hub.Pos - troll.transform.position);
        ModLog.Info("TestHooks: hubDistanceInRange - " + d.ToString("F0", CultureInfo.InvariantCulture) + " m from "
                    + hub.Name + " (want " +
                    min.ToString("F0", CultureInfo.InvariantCulture) + " .. "
                    + max.ToString("F0", CultureInfo.InvariantCulture) + ")");
        return d >= min && d <= max;
    }

    /// D-174 (review: manual hub precedence): the owner sends the troll to hub `number` (0 = automatic), as the Troll
    /// page does.
    [TestHook("stt.assignHub")]
    private static int AssignHub(GameObject troll, int number)
    {
        ZDO z = TrollTaming.Zdo(troll.GetComponent<Character>());
        z.Set(HubRegistry.AssignKey, number);
        return z.GetInt(HubRegistry.AssignKey);
    }

    /// D-174: removes this player's test hub `number` (its ZDO). Expected outcome: how many were removed.
    [TestHook("stt.removeHub")]
    private static int RemoveHub(int number)
    {
        int n = 0;
        foreach (ZDO z in new List<ZDO>(FakeHubs))
        {
            if (z == null || !z.IsValid() || z.GetInt(HubRegistry.NumberKey) != number ||
                z.GetLong(HubRegistry.OwnerKey) != Me)
            {
                continue;
            }

            z.SetOwner(ZDOMan.GetSessionID());
            ZDOMan.instance.DestroyZDO(z);
            FakeHubs.Remove(z);
            n++;
        }

        HubRegistry.All(true);
        return n;
    }

    /// D-174 (review: far-search can pass on a nearer real tree): the long-range search finds THIS synthetic tree -
    /// every other source is skipped, so a hit is the ZDO-only tree `dx`,`dz` from the player. Expected outcome: its
    /// flat distance, -1 when the search did not find it.
    [TestHook("stt.farFindsSynthetic")]
    private static int FarFindsSynthetic(float dx, float dz)
    {
        Player p = Player.m_localPlayer;
        Vector3 at = p.transform.position + new Vector3(dx, 0f, dz);
        Vector3 pos;
        string item;
        bool found = FarSources.FindFar(p.transform.position,
            new TrollFarming.SearchRange(ModSettings.FarmLongRange.Value, ModSettings.FarmMaxRange.Value), 10,
            new[] { new TrollFocus.Goal("Wood") }, q => HubGeometry.Flat(q - at) > 3f, out pos, out item);
        int d = found ? Mathf.RoundToInt(HubGeometry.Flat(pos - p.transform.position)) : -1;
        ModLog.Info("TestHooks: far search for the synthetic tree at " + at.ToString("F0", CultureInfo.InvariantCulture)
                                                                       + " - " +
                                                                       (found
                                                                           ? "found " + item + " at " + d + " m"
                                                                           : "not found"));
        return d;
    }

    /// D-174: the elemental immunity of a tamed troll (TamedTrollStats): how many of fire / frost / lightning / poison
    /// / spirit are Immune. Expected outcome: 5.
    [TestHook("stt.elementalImmune")]
    private static int ElementalImmune(GameObject troll)
    {
        HitData.DamageModifiers m = troll.GetComponent<Character>().GetDamageModifiers();
        int n = 0;
        if (m.m_fire == HitData.DamageModifier.Immune)
        {
            n++;
        }

        if (m.m_frost == HitData.DamageModifier.Immune)
        {
            n++;
        }

        if (m.m_lightning == HitData.DamageModifier.Immune)
        {
            n++;
        }

        if (m.m_poison == HitData.DamageModifier.Immune)
        {
            n++;
        }

        if (m.m_spirit == HitData.DamageModifier.Immune)
        {
            n++;
        }

        return n;
    }

    /// D-174 (review: reset isolation): tamed trolls within `radius` m of the player right now (after stt.reset this
    /// must be 0).
    [TestHook("stt.tamedTrollsNear")]
    private static int TamedTrollsNear(float radius)
    {
        Player p = Player.m_localPlayer;
        int n = 0;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (TrollIs.Tamed(c) && HubGeometry.Flat(c.transform.position - p.transform.position) <= radius)
            {
                n++;
            }
        }

        return n;
    }

    /// D-174: the static tracking state a test can leave behind (followed id, marks, fill counts) - "" after stt.reset.
    [TestHook("stt.trackingState")]
    private static string TrackingState()
    {
        return (FollowedTroll.Length > 0 ? "follow " + FollowedTroll + " " : "") +
               (Marks.Count > 0 ? "marks " + Marks.Count + " " : "") +
               (Filled.Count > 0 ? "filled " + Filled.Count : "");
    }

    /// What the troll is doing now: farming / unloading / free, its hub and the distance to it.
    [TestHook("stt.state")]
    private static string State(GameObject troll)
    {
        Character c = troll.GetComponent<Character>();
        TrollFarmer f = troll.GetComponent<TrollFarmer>();
        HubInfo hub = HubRegistry.For(c);
        string job = "farming";
        if (f == null)
        {
            job = "free";
        }
        else if (f.Unloading)
        {
            job = "unloading";
        }
        else
        {
            // nothing else to do for this case
        }

        return job + ", hub " +
               (hub != null ? hub.Number.ToString() : "none")
               + (hub != null
                   ? " " + HubGeometry.Flat(hub.Pos - troll.transform.position).ToString("F0",
                       CultureInfo.InvariantCulture) + " m"
                   : "") +
               ", full " + BackpackStore.IsFull(TrollTaming.Zdo(c));
    }

    /// The troll starts farming on its own (an active TrollFarmer: with nothing to farm it stays active and waits).
    [TestHook("stt.startFarm")]
    private static bool StartFarm(GameObject troll)
    {
        return TrollOrderService.Send(new FarmFocusCommand(troll.GetComponent<Character>(), "", true));
    }

    /// D-174 (review: "Unloading" = home trip because the backpack is full, NOT proof of an unload): the troll is on
    /// its way to unload.
    [TestHook("stt.returningToUnload")]
    private static bool ReturningToUnload(GameObject troll)
    {
        TrollFarmer f = troll.GetComponent<TrollFarmer>();
        return f != null && f.Unloading;
    }

    /// A tree that exists only as a ZDO (like a source in a zone nobody loads) `dx`,`dz` metres from the player.
    /// Returns the number of fake trees.
    [TestHook("stt.addFarTree")]
    private static int AddFarTree(float dx, float dz)
    {
        Player p = Player.m_localPlayer;
        Vector3 at = p.transform.position + new Vector3(dx, 0f, dz);
        at.y = ZoneSystem.instance.GetGroundHeight(at);
        int hash = "Beech1".GetStableHashCode();
        ZDO z = ZDOMan.instance.CreateNewZDO(at, hash);
        z.SetPrefab(hash);
        z.Persistent = false;
        FakeTrees.Add(z);
        return FakeTrees.Count;
    }

    [TestHook("stt.clearFarTrees")]
    internal static int ClearFarTrees()
    {
        int n = FakeTrees.Count;
        foreach (ZDO z in FakeTrees)
        {
            z.SetOwner(ZDOMan.GetSessionID());
            ZDOMan.instance.DestroyZDO(z);
        }

        FakeTrees.Clear();
        return n;
    }
}
