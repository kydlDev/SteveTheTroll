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
    private const int MostWoodStacks = 500;

    private const int WoodPerStack = 20;
    private const float HalfMetre = 0.5f;

    // D-172 (user 2026-11-02: "spawn trolls further from me (not behind me) so that they don't walk into player"): at
    // least 16 m (was 12) and in FRONT of the player (stt.reset faces the player along world +z, so a test's dz > 0 is
    // in front). A troll offset behind the player fails the step loudly instead of being moved silently.
    private const float MinFromPlayer = 16f;
    private static readonly List<ZDO> FakeHubs = new();

    private static readonly HashSet<ZDOID> Made = new();

    private static readonly Dictionary<int, Vector3> Marks = new();

    // D-173 / D-174 (review): the far troll crosses zones TrollZones keeps; its GameObject is re-created on the way, so
    // the test follows it by its ZDOID (stable while the object comes and goes) and reads its backpack from that ZDO -
    // loaded or not. Item conservation: what the fill put in = what is still in the backpack + what the owner's depots
    // gained since stt.followTroll (read from the depot chests' ZDOs, so it works with the depot area unloaded too).
    private static string _followId = "";
    private static ZDOID _follow = ZDOID.None;
    private static int _depotWoodAtFollow;
    private static readonly Dictionary<ZDOID, int> Filled = new();

    private static readonly Dictionary<ZDOID, int>
        FilledStacks =
            // 2026-11-08: the stacks stt.fillBackpack put in (stt.followedUnloadedAll compares the unload ledger with
            // it)
            new();

    // ---- long-range farming and the remembered spot (user 2026-10-31)
    // -------------------------------------------------------------------------------

    private static readonly List<ZDO> FakeTrees = new();
    private static Vector3 _spotTarget;
    private static long Me => Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L;

    // ---- world setup
    // -----------------------------------------------------------------------------------------------------------------

    /// The player is moved to the test spot (TestArena), the bed is put there (trolls and depots use it), hubs of
    /// earlier tests are gone.
    [TestHook("stt.reset")]
    private static string Reset()
    {
        TrollOrders.ResetTestInput();
        // D-176 (fix8: kydl-spec-port failed with the KY hub open, its closing step never ran, and every later key
        // press was refused "a menu is open"): a test starts with no window of the mod open, whatever the test before
        // it left. The failing test still fails - only the next one is no longer poisoned.
        if (KyHub.IsOpen)
        {
            KyHub.Close();
            ModLog.Info("TestHooks: stt.reset closed the KY hub that the test before left open");
        }

        Player p = Player.m_localPlayer;
        if (p == null)
        {
            return "no player";
        }

        // D-177 (fix10 review: the lab character's troll list held 22 "living" trolls that tests had removed - over
        // GlobalTameCap 15, so a real taming was refused and the spawn boost cap was 0): entries whose troll no longer
        // exists in this world are dropped before every test
        if (p.GetComponent<TestProximityWatch>() == null)
        {
            p.gameObject
                .AddComponent<TestProximityWatch>(); // D-178: every troll that comes within 4 m of the player is logged
        }

        TestProximityWatch.ResetCounts();
        TrollNoHit.HubRingsOffForTests =
            // D-214: the hub no-hit circles are off in the lab unless the test hub-no-hit-ring asks for them (see
            // TrollNoHit)
            true;
        RouteClearWatch.Disarm(p); // #29: a route clearing of the test before does not touch this one
        MobClearWatch.Disarm(p); // 2026-11-09: nor does the creature clearing of the test before
        MobSpawnBlock.Disarm(); // ... nor its spawn block: the next test spawns as the game does
        TrollPath.ForgetBadSpots(); // D-179: bad spots of an earlier test do not steer this one
        int tabs = HubTabs.ResetGatesForTests(p); // D-181: every test starts with a fresh character's hub tabs
        if (tabs > 0)
        {
            ModLog.Info("TestHooks: stt.reset closed the first-time gates and took " + tabs +
                        " gated tab(s) out of the hub");
        }

        GapTestHooks
            .TakeOffCostume(); // D-177: hub-speed wears the whole set - no later test may run with the set bonus
        int ghosts = TrollRegistry.ForgetMissingForTests();
        CombatTestHooks.Unfreeze(); // 2026-11-05: frozen creatures never carry over
        if (ghosts > 0)
        {
            ModLog.Info("TestHooks: stt.reset dropped " + ghosts +
                        " troll list entr(y/ies) whose troll no longer exists (removed by earlier tests)");
        }

        ArenaTestHooks
            // D-171 (user): every test starts on the same open spot, 70 m from the lab start (trophy stones, house)
            .MovePlayer(p);
        int trolls =
            CombatTestHooks
                // D-174 (review): every test starts without test / arena trolls (17 tests never called stt.clearTrolls)
                .ClearTrolls();
        TrollZones.TestNear = -1; // item 1: no simulation-distance override carries over
        TrollZones.TestTotal = -1;
        TrollFrozenWatch.TestForceTravelling = false;
        Marks.Clear();
        _spotTarget = Vector3.zero;
        _followId = "";
        _follow = ZDOID.None;
        Filled.Clear();
        FilledStacks.Clear();
        FarmUnloadLedger.Clear();
        TrollJournal.Clear();
        _depotWoodAtFollow = 0;
        Game.instance.GetPlayerProfile().SetCustomSpawnPoint(p.transform.position);
        ClearHubs();
        ClearFarTrees();
        RecoveryTestHooks.ClearWalled(); // D-167: the walled tree of the recovery scenario
        FarmingTestHooks.ClearPlanted(); // D-170: the trees of farm-chops-tree
        ExploreTestHooks.Reset(); // D-189: default farm ranges, no exploration steps
        int gone = RemoveDepots();
        return "bed at " + p.transform.position.ToString("F0", CultureInfo.InvariantCulture) + ", " + gone + " depot piece(s) removed, " + trolls +
               " troll(s) removed";
    }

    private static int RemoveDepots()
    {
        List<ZNetView> depots = Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None).Where(IsDepot).ToList();
        foreach (ZNetView v in depots)
        {
            v.ClaimOwnership();
            ZNetScene.instance.Destroy(v.gameObject);
        }

        return RuleLog.Decision("TestHooks.RemoveDepots", depots.Count);
    }

    private static bool IsDepot(ZNetView v)
    {
        string name = v.IsValid() ? Utils.GetPrefabName(v.gameObject) : "";
        bool chest = name == DepotData.ChestPrefab && v.GetZDO().GetBool(TrollDepot.FlagKey);
        return RuleLog.Decision("TestHooks.IsDepot", chest || name == DepotPrefab.Name);
    }

    /// D-171 (user: "sometimes troll walks into me ... spawn him further from player"): a tamed troll `dx`,`dz` metres
    /// from the player AS IT STANDS NOW (the lab's own position argument was relative to the test's start, so after
    /// stt.arenaFurther the troll appeared 100 m back at the bed), pushed out to at least MinFromPlayer m.
    [TestHook("stt.spawnTroll")]
    private static GameObject SpawnTroll(float dx, float dz)
    {
        return Spawn(dx, dz, MinFromPlayer);
    }

    /// Like stt.spawnTroll but as close as asked (only for tests about a troll right next to the player: hold-look,
    /// nohit-zone) - still in front.
    [TestHook("stt.spawnTrollNear")]
    private static GameObject SpawnTrollNear(float dx, float dz)
    {
        TestProximityWatch.Expected = true;
        return Spawn(dx, dz, 0f);
    }

    /// D-172: trolls a test hook made (stt.clearTrolls removes these wherever they walked). D-177: a troll another hook
    /// file made (a wild troll for the taming test) is removed by stt.clearTrolls like the others.
    internal static void MarkMade(ZDOID id)
    {
        Made.Add(id);
    }

    internal static bool MadeByTest(ZDOID id)
    {
        return Made.Contains(id);
    }

    internal static GameObject SpawnTrollAt(Vector3 position)
    {
        GameObject prefab = ZNetScene.instance.GetPrefab(TrollTaming.TrollPrefab);
        if (prefab == null)
        {
            throw new InvalidOperationException("Troll prefab missing");
        }

        GameObject go = Object.Instantiate(prefab, position, Quaternion.identity);
        Tameable tame = go.GetComponent<Tameable>();
        if (tame == null)
        {
            throw new InvalidOperationException("the troll has no Tameable (taming not installed)");
        }

        AccessTools.Method(typeof(Tameable), "Tame").Invoke(tame, null);
        Character c = go.GetComponent<Character>();
        if (!TrollTaming.SetOwner(c, Player.m_localPlayer))
        {
            throw new InvalidOperationException("owner not set");
        }

        ZNetView mv = go.GetComponent<ZNetView>();
        if (mv != null && mv.IsValid())
        {
            Made.Add(mv.GetZDO().m_uid);
        }

        return go;
    }

    /// A tamed troll `dx`,`dz` metres from the player, set on the ground there (far spawns: the player's own height may
    /// be far from the ground at that place).
    [TestHook("stt.spawnTrollFar")]
    private static GameObject SpawnTrollFar(float dx, float dz)
    {
        Player p = Player.m_localPlayer;
        Vector3 at = p.transform.position + new Vector3(dx, 0f, dz);
        at.y = ZoneSystem.instance.GetGroundHeight(at) + HalfMetre;
        return SpawnTrollAt(at);
    }

    /// Moves a troll `dx`,`dz` metres from the player onto the ground there (a troll made far away is removed by the
    /// game at once; one that is moved there is kept by TrollZones, like a real one).
    [TestHook("stt.moveTrollFar")]
    private static string MoveTrollFar(GameObject troll, float dx, float dz)
    {
        Player p = Player.m_localPlayer;
        Vector3 at = p.transform.position + new Vector3(dx, 0f, dz);
        at.y = ZoneSystem.instance.GetGroundHeight(at) + HalfMetre;
        troll.transform.position = at;
        return at.ToString("F0", CultureInfo.InvariantCulture);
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
        ModLog.Info("TestHooks: teleport " + dx.ToString("F0", CultureInfo.InvariantCulture) + ", " + dz.ToString("F0", CultureInfo.InvariantCulture) + " m to " +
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

    [TestHook("stt.moveTroll")]
    private static string MoveTroll(GameObject troll, Vector3 position)
    {
        if (troll == null)
        {
            throw new InvalidOperationException("no troll");
        }

        troll.transform.position = position;
        return position.ToString("F0", CultureInfo.InvariantCulture);
    }

    // ---- backpack
    // -----------------------------------------------------------------------------------------------------------------

    private static ItemDrop.ItemData Item(string prefab, int count)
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
    private static int Pack(GameObject troll, string prefab, int count)
    {
        ZDO z = TrollTaming.Zdo(troll.GetComponent<Character>());
        return BackpackStore.TryAdd(z, Item(prefab, count), null);
    }

    /// Fills every slot of the backpack with Wood stacks. Returns the number of stacks.
    [TestHook("stt.fillBackpack")]
    private static int FillBackpack(GameObject troll)
    {
        ZDO z = TrollTaming.Zdo(troll.GetComponent<Character>());
        int n = 0;
        while (n < MostWoodStacks && BackpackStore.TryAdd(z, Item("Wood", WoodPerStack), null) >= 0)
        {
            n++;
        }

        int had;
        Filled.TryGetValue(z.m_uid, out had);
        Filled[z.m_uid] = had + n * WoodPerStack; // D-174: item conservation (stt.followedConserved)
        // 2026-11-08 (agent24-w1: "240 stack(s) filled" - n counts the ADDS of 20 Wood, a stack holds 50, so the 96
        // slots took 240 adds): the stacks the pack really holds after the fill are what an unload must deliver (the
        // ledger counts stacks moved)
        int usedAfter;
        int slotsAfter;
        BackpackStore.Fill(z, out usedAfter, out slotsAfter);
        FilledStacks[z.m_uid] = usedAfter;
        return n;
    }

    [TestHook("stt.backpackStacks")]
    private static int BackpackStacks(GameObject troll)
    {
        int used;
        int slots;
        BackpackStore.Fill(TrollTaming.Zdo(troll.GetComponent<Character>()), out used, out slots);
        return used;
    }

    /// True when the backpack holds at most the given number of stacks. A troll that has unloaded goes back to farming
    /// and fills the pack again, so "exactly 0" is a race; "emptied to a few stacks" is what the scenario means.
    [TestHook("stt.backpackAtMost")]
    private static bool BackpackAtMost(GameObject troll, int stacks)
    {
        return BackpackStacks(troll) <= stacks;
    }

    /// Follows the troll by its ZDOID (and registry id for the log). Call it after stt.fillBackpack... or before - the
    /// depot baseline is taken here. Expected outcome: the id.
    [TestHook("stt.followTroll")]
    private static string FollowTroll(GameObject troll)
    {
        Character c = troll.GetComponent<Character>();
        _followId = TrollRegistry.IdOf(c);
        ZDO z = TrollTaming.Zdo(c);
        _follow = z != null ? z.m_uid : ZDOID.None;
        _depotWoodAtFollow = DepotQuantity("Wood");
        ModLog.Info("TestHooks: following troll " + _followId + " (ZDO " + _follow + "), depots hold " +
                    _depotWoodAtFollow + " Wood now");
        return _followId;
    }

    /// The registry id of the followed troll (stt.followTroll). Expected outcome: "" when none is followed.
    internal static string FollowedId()
    {
        return _followId ?? "";
    }

    internal static ZDO FollowedZdo()
    {
        return _follow != ZDOID.None ? ZDOMan.instance.GetZDO(_follow) : null;
    }
}
