// TestHooks.cs - D-160: hooks for DrakesTestLab suites (Tests/suites/SteveTheTroll). Actions call the ...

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

/// <summary>
///     D-160: hooks for DrakesTestLab suites (Tests/suites/SteveTheTroll). Actions call the REAL mod code
///     (TrollDepotBuild.Place, BackpackStore, HubRegistry, RuntimeHealth); reads return short, stable strings /
///     numbers. They only exist so that the suites can set up a world; nothing here runs unless a test calls it.
/// </summary>
internal static partial class TestHooks
{
    internal static readonly List<ZDO> FakeHubs = new();

    internal static readonly Dictionary<int, Vector3> Marks = new();

    // D-173 / D-174 (review): the far troll crosses zones TrollZones keeps; its GameObject is re-created on the way, so
    // the test follows it by its ZDOID (stable while the object comes and goes) and reads its backpack from that ZDO -
    // loaded or not. Item conservation: what the fill put in = what is still in the backpack + what the owner's depots
    // gained since stt.followTroll (read from the depot chests' ZDOs, so it works with the depot area unloaded too).
    internal static string FollowedTroll { get; set; } = "";
    internal static ZDOID FollowedZdoId { get; set; } = ZDOID.None;
    internal static int DepotWoodAtFollow { get; set; }
    internal static readonly Dictionary<ZDOID, int> Filled = new();

    internal static readonly Dictionary<ZDOID, int>
        FilledStacks =
            // 2026-11-08: the stacks stt.fillBackpack put in (stt.followedUnloadedAll compares the unload ledger with
            // it)
            new();

    // ---- long-range farming and the remembered spot (user 2026-10-31)
    // -------------------------------------------------------------------------------

    private static readonly List<ZDO> FakeTrees = new();
    internal static Vector3 SpotTarget { get; set; }
    internal static long Me => Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L;

    // ---- world setup
    // -----------------------------------------------------------------------------------------------------------------

    internal static bool IsDepot(ZNetView v)
    {
        string name = v.IsValid() ? Utils.GetPrefabName(v.gameObject) : "";
        bool chest = name == DepotData.ChestPrefab && v.GetZDO().GetBool(TrollDepot.FlagKey);
        return RuleLog.Decision("TestHooks.IsDepot", chest || name == DepotPrefab.Name);
    }

    /// The player teleports `dx`,`dz` metres from where they stand (the game's own TeleportTo: zones load around the
    /// new place). A troll made far from the player is removed by the game, so "a troll 400 m from its hub" is made by
    /// taking the player there and spawning the troll next to them.
    [TestHook("stt.teleport")]
    private static string Teleport(float dx, float dz)
    {
        Player p = Player.m_localPlayer;
        Vector3 at = p.transform.position + new Vector3(dx, 0f, dz);
        at.y = Mathf.Max(ZoneSystem.instance.GetGroundHeight(at), p.transform.position.y) + 1f;
        // D-173 (run 154147: far-troll-goes-home spawned its troll at the BED): the target 400 m away is not loaded, so
        // its ground height read 0, the player arrived inside the ground and the game put it back at the spawn point.
        // distantTeleport = true: the game finds the floor itself once the area is loaded.
        p.TeleportTo(at, p.transform.rotation, true);
        ModLog.Info("TestHooks: teleport " + dx.ToString("F0", CultureInfo.InvariantCulture) + ", "
            + dz.ToString("F0", CultureInfo.InvariantCulture) + " m to " +
                    at.ToString("F0", CultureInfo.InvariantCulture) + " (the game finds the floor there)");
        return at.ToString("F0", CultureInfo.InvariantCulture);
    }

    /// Remembers where the troll stands now (see stt.moved).
    [TestHook("stt.mark")]
    private static string Mark(GameObject troll)
    {
        Marks[troll.GetInstanceID()] = troll.transform.position;
        return troll.transform.position.ToString("F0", CultureInfo.InvariantCulture);
    }

    /// Flat metres the troll has moved since stt.mark.
    [TestHook("stt.moved")]
    private static float Moved(GameObject troll)
    {
        Vector3 was;
        if (!Marks.TryGetValue(troll.GetInstanceID(), out was))
        {
            throw new InvalidOperationException("stt.mark was not called");
        }

        // 2026-11-07 (review of full runs 1-3): exact metres, not rounded to whole numbers (1.4 m passed "max 1")
        return HubGeometry.Flat(troll.transform.position - was);
    }

    /// Flat metres from the troll to the hub it would use (-1 = none).
    [TestHook("stt.hubDistance")]
    private static int HubDistance(GameObject troll)
    {
        HubRegistry.All(true);
        HubInfo hub = HubRegistry.For(troll.GetComponent<Character>());
        return hub != null ? Mathf.RoundToInt(HubGeometry.Flat(hub.Pos - troll.transform.position)) : -1;
    }

    /// The "walk to the owner's bed" order (the Trolls page / E menu command).
    [TestHook("stt.sendHome")]
    private static bool SendHomeOrder(GameObject troll)
    {
        return TrollOrderService.Send(new SendHomeCommand(troll.GetComponent<Character>()));
    }

    // ---- backpack
    // -----------------------------------------------------------------------------------------------------------------

    /// Follows the troll by its ZDOID (and registry id for the log). Call it after stt.fillBackpack... or before - the
    /// depot baseline is taken here. Expected outcome: the id.
    [TestHook("stt.followTroll")]
    private static string FollowTroll(GameObject troll)
    {
        Character c = troll.GetComponent<Character>();
        FollowedTroll = TrollRegistry.IdOf(c);
        ZDO z = TrollTaming.Zdo(c);
        FollowedZdoId = z != null ? z.m_uid : ZDOID.None;
        DepotWoodAtFollow = DepotCountHooks.DepotQuantity("Wood");
        ModLog.Info("TestHooks: following troll " + FollowedTroll + " (ZDO " + FollowedZdoId + "), depots hold " +
                    DepotWoodAtFollow + " Wood now");
        return FollowedTroll;
    }

    /// The registry id of the followed troll (stt.followTroll). Expected outcome: "" when none is followed.
    internal static string FollowedId()
    {
        return FollowedTroll ?? "";
    }

    internal static ZDO FollowedZdo()
    {
        return FollowedZdoId != ZDOID.None ? ZDOMan.instance.GetZDO(FollowedZdoId) : null;
    }

    /// Forgets the troll a test followed and what was written down about it.
    internal static void ForgetFollowed()
    {
        ModLog.Verbose($"TestHooks.ForgetFollowed: was {FollowedTroll}, {Marks.Count} mark(s)");
        Marks.Clear();
        SpotTarget = Vector3.zero;
        FollowedTroll = "";
        FollowedZdoId = ZDOID.None;
        Filled.Clear();
        FilledStacks.Clear();
        FarmUnloadLedger.Clear();
        TrollJournal.Clear();
        DepotWoodAtFollow = 0;
    }
}
