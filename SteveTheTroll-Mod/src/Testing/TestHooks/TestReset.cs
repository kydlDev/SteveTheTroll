// TestReset.cs - Test hook: everything a test left behind goes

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

/// <summary>Test hook: everything a test left behind goes.</summary>
internal static class TestReset
{
    /// The player is moved to the test spot (TestArena), the bed is put there (trolls and depots use it), hubs of
    /// earlier tests are gone.
    [TestHook("stt.reset")]
    internal static string Reset()
    {
        TrollOrders.ResetTestInput();
        // D-176 (fix8: kydl-spec-port failed with the KY hub open, its closing step never ran, and every later key
        // press was refused "a menu is open"): a test starts with no window of the mod open, whatever the test before
        // it left. The failing test still fails - only the next one is no longer poisoned.
        if (KyHub.IsOpen)
        {
            KyHub.Close();
            ModLog.Info("TestReset: stt.reset closed the KY hub that the test before left open");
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
            ModLog.Info("TestReset: stt.reset closed the first-time gates and took " + tabs +
                        " gated tab(s) out of the hub");
        }

        GapTestHooks
            .TakeOffCostume(); // D-177: hub-speed wears the whole set - no later test may run with the set bonus
        int ghosts = TrollRegistry.ForgetMissingForTests();
        CombatTestHooks.Unfreeze(); // 2026-11-05: frozen creatures never carry over
        if (ghosts > 0)
        {
            ModLog.Info("TestReset: stt.reset dropped " + ghosts +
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
        TestHooks.Marks.Clear();
        TestHooks._spotTarget = Vector3.zero;
        TestHooks._followId = "";
        TestHooks._follow = ZDOID.None;
        TestHooks.Filled.Clear();
        TestHooks.FilledStacks.Clear();
        FarmUnloadLedger.Clear();
        TrollJournal.Clear();
        TestHooks._depotWoodAtFollow = 0;
        Game.instance.GetPlayerProfile().SetCustomSpawnPoint(p.transform.position);
        HubReturnHooks.ClearHubs();
        TestHooks.ClearFarTrees();
        RecoveryTestHooks.ClearWalled(); // D-167: the walled tree of the recovery scenario
        FarmingTestHooks.ClearPlanted(); // D-170: the trees of farm-chops-tree
        ExploreTestHooks.Reset(); // D-189: default farm ranges, no exploration steps
        int gone = RemoveDepots();
        return "bed at " + p.transform.position.ToString("F0", CultureInfo.InvariantCulture) + ", " + gone + " depot piece(s) removed, " + trolls +
               " troll(s) removed";
    }

    internal static int RemoveDepots()
    {
        List<ZNetView> depots = Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None).Where(TestHooks.IsDepot).ToList();
        foreach (ZNetView v in depots)
        {
            v.ClaimOwnership();
            ZNetScene.instance.Destroy(v.gameObject);
        }

        return RuleLog.Decision("TestReset.RemoveDepots", depots.Count);
    }
}
