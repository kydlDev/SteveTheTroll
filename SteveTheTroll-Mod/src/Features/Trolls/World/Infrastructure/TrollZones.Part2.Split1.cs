// TrollZones.Part2.Split1.cs - Size split of TrollZones (PROJECT_RULES 7): the members of TrollZones.Part2.cs that ...

using System;
using System.Collections.Generic;
using System.Diagnostics;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.World.Infrastructure;

// Size split of TrollZones (PROJECT_RULES 7): the members of TrollZones.Part2.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class TrollZones
{
    /// In-game test: the reflected methods exist with the parameters this class passes, and one FindObjects call on the
    /// player's zone works. Expected outcome: "PASS: ..." / "FAIL: ...".
    internal static string SelfCheck()
    {
        if (Poke == null || FindObjects == null || VisitedType == null)
        {
            return "FAIL: PokeLocalZone " + (Poke != null) + ", FindObjects " + (FindObjects != null) +
                   ", visited type " + (VisitedType != null ? VisitedType.Name : "none");
        }

        Player p = Player.m_localPlayer;
        if (p == null || ZDOMan.instance == null)
        {
            string selfCheck = "SKIP: no player / ZDOMan (methods found, visited " + VisitedType + ")";
            if (RuleLog.IsOn() && ModLog.IsDue("Create.SelfCheck:467", RuleLog.StatusSeconds))
            {
                ModLog.Every("Create.SelfCheck:467", RuleLog.StatusSeconds, $"Create.SelfCheck: returns {selfCheck}");
            }

            return selfCheck;
        }

        try
        {
            var list = new List<ZDO>();
            FindObjects.Invoke(ZDOMan.instance, new[] { ZoneSystem.GetZone(p.transform.position), list, NewVisited() });
            return "PASS: FindObjects on the player's zone -> " + list.Count + " object(s), visited set " +
                   VisitedType.Name + ", poke " + Poke.GetParameters()[0].ParameterType.Name;
        }
        catch (Exception e)
        {
            Exception inner = e.InnerException ?? e;
            ModLog.Warn($"TrollZones: FindObjects self-check threw {inner.GetType().FullName}: {inner.Message}");
            return $"FAIL: FindObjects threw {inner.GetType().FullName}: {inner.Message}";
        }
    }


    // D-138 (review of the 2026-10-30 test runs: 1 % lows of 11 - 17 fps, hitches up to 417 ms, ~5 000 unowned objects
    // scanned per kept-zone pass): the world is searched ONCE per tick (1 s) and the result is kept per zone;
    // CreateObjects (30+ times a second) only appends it - it used to run FindObjects for every kept zone, with new
    // argument arrays, new visited sets and a new de-duplication set, on every call.
    private sealed class ZoneObjects
    {
        internal readonly List<ZDO> All = new();
        internal readonly List<ZDO> NotDistant = new();
        internal Vector2s Zone;
    }


    /// The kept sectors' objects join the list the game creates / keeps (ZNetScene.CreateDestroyObjects passes the same
    /// list to RemoveObjects).
    // Harmony hook: src/Integrations/Harmony/TrollsWorldPatches.cs, TrollZones_Create (MIGRATION_DECISIONS A5)
    internal static class Create
    {

        // TEST-048 / TEST-049: 1.0.21 builds the near list from the player's SIMULATION distance (Settings > graphics;
        // 18 000+ ZDOs in TEST-049), which is larger than the active area the kept zones are chosen against. A kept
        // zone inside that near distance is already listed (adding it again made the game create the troll twice); in
        // the far band the game lists its Distant ZDOs in the distant list. So per call: near-band zones add nothing,
        // far-band zones add only non-Distant ZDOs, zones beyond add all - the lists stay disjoint without a per-frame
        // set of the whole near list (TEST-049: that set cost ~19 000 inserts 30 times a second).
        private static float _nextLog;
        private static long _started;

        // D-141 (review: "the timing covers only this mod's prefix"): the postfix closes the time of the WHOLE game
        // method (prefix + the game's own creating / removing).
        internal static void Postfix()
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Create.Postfix", RuleLog.StatusSeconds))
            {
                ModLog.Every("Create.Postfix", RuleLog.StatusSeconds, $"Create.Postfix: entered (tick {Environment.TickCount})");
            }

            if (_started == 0)
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Create.Postfix:529", RuleLog.StatusSeconds))
                {
                    ModLog.Every("Create.Postfix:232", RuleLog.StatusSeconds,
                        $"Create.Postfix: returns (tick {Environment.TickCount})");
                }

                return;
            }

            double ms = (Stopwatch.GetTimestamp() - _started) * 1000.0 / Stopwatch.Frequency;
            _started = 0;
            _fullMs += ms;
            _fullCount++;
            if (ms > _fullMaxMs)
            {
                _fullMaxMs = ms;
            }
        }

        internal static void Prefix(List<ZDO> currentNearObjects)
        {
            _started = Stopwatch.GetTimestamp();
            bool run = !(_broken || Cached.Count == 0 || currentNearObjects == null || ZNet.instance == null ||
                         ZoneSystem.instance == null);
            if (run)
            {
                try
                {
                    Hand(currentNearObjects);
                }
                catch (Exception e)
                {
                    ModLog.Warn(
                        $"TrollZones: CreateObjects threw {e.GetType().FullName}: {e.Message} - the run is broken off");
                    Break("CreateObjects", e);
                }
            }

            if (RuleLog.IsOn() && ModLog.IsDue("Create.Prefix:0", RuleLog.StatusSeconds))
            {
                ModLog.Every("Create.Prefix:0", RuleLog.StatusSeconds,
                    $"Create.Prefix: run {run} - inputs (currentNearObjects={currentNearObjects})");
            }
        }

        // Adds the cached ZDOs of the kept zones to the game's near list and logs what was done.
        private static void Hand(List<ZDO> currentNearObjects)
        {
            Clock.Reset();
            Clock.Start();
            Sim sim = ReadSim();
            Vector2s centre = ZoneSystem.GetZone(ZNet.instance.GetReferencePosition());
            int before = currentNearObjects.Count;
            var tally = new Tally();
            // the zone's band is decided on every call (the player moves between ticks); only the search is cached
            foreach (ZoneObjects zo in Cached)
            {
                Take(zo, centre, sim, tally, currentNearObjects);
            }

            Clock.Stop();
            double ms = Clock.Elapsed.TotalMilliseconds;
            _createMs += ms;
            _createCount++;
            if (ms > _createMaxMs)
            {
                _createMaxMs = ms;
            }

            if (Time.time >= _nextLog)
            {
                _nextLog = Time.time + LogPause;
                ModLog.Verbose("TrollZones: CreateObjects - simulation near " + sim.Near +
                               " / total " + sim.Total + (sim.Classic ? " classic" : "")
                               + ", game listed " + before + " ZDO(s); kept zones " + Cached.Count + ": " +
                               tally.NearZones + " already in the game's near list, " + tally.FarZones +
                               " in its far band (Distant ZDOs left to the game), "
                               + tally.OutZones + " beyond; " + tally.NotLoaded + " not loaded yet (skipped); added " +
                               tally.Added + " from the cache");
            }

            ModLog.Check("TrollZones: near list grew by the added ZDOs only", currentNearObjects.Count - before,
                tally.Added, 0f, "ZDO(s)");
        }

        // One kept zone: counts its band and hands its ZDOs over, unless the game has it near already or its terrain is
        // not loaded yet.
        private static void Take(ZoneObjects zo, Vector2s centre, Sim sim, Tally tally, List<ZDO> target)
        {
            if (Within(centre, zo.Zone, sim.Near, sim.Classic, false))
            {
                tally.NearZones++;
            }
            else
            {
                List<ZDO> list;
                if (Within(centre, zo.Zone, sim.Total, sim.Classic, true))
                {
                    tally.FarZones++;
                    list = zo.NotDistant;
                }
                else
                {
                    tally.OutZones++;
                    list = zo.All;
                }

                // D-150 (test run 014829: 134 NullReferenceExceptions in TerrainComp.Load, "Terrain compiler could not
                // find hmap"): objects of a kept zone are only handed to the game once that zone's terrain is loaded
                // (we poke it every second, it loads a moment later) - a TerrainComp created before its heightmap
                // throws every frame.
                if (ZoneSystem.instance.IsZoneLoaded(zo.Zone))
                {
                    tally.Added += AddValid(list, target);
                }
                else
                {
                    tally.NotLoaded++;
                }
            }

            if (RuleLog.IsOn() && ModLog.IsDue("Create.Take:0", RuleLog.StatusSeconds))
            {
                ModLog.Every("Create.Take:0", RuleLog.StatusSeconds,
                    $"Create.Take: done - added {tally.Added}, not loaded {tally.NotLoaded} - inputs (zone={zo.Zone})");
            }
        }

        // Adds the ZDOs that are still valid (not destroyed since the last search). Expected outcome: how many.
        private static int AddValid(List<ZDO> list, List<ZDO> target)
        {
            int added = 0;
            for (int k = 0; k < list.Count; k++)
            {
                ZDO z = list[k];
                if (z != null && z.IsValid())
                {
                    target.Add(z);
                    added++;
                }
            }

            if (RuleLog.IsOn() && ModLog.IsDue("Create.AddValid:681", RuleLog.StatusSeconds))
            {
                ModLog.Every("Create.AddValid:681", RuleLog.StatusSeconds,
                    $"Create.AddValid: returns {added} - inputs (list={list})");
            }

            return added;
        }

        // How many zones of the cache fell into each band, and how many ZDOs were handed over.
        private sealed class Tally
        {
            internal int Added;
            internal int FarZones;
            internal int NearZones;
            internal int NotLoaded;
            internal int OutZones;
        }
    }
}
