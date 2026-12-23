// TrollZones.cs - D-084 (user: "small area around the trolls that are active so they farm all the time ...

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.World.Infrastructure;

/// <summary>
///     D-084 (user: "small area around the trolls that are active so they farm all the time ... not follow the game
///     rendering areas setting, something like 50m around them at any time"): while the local player wears the
///     slippers, every own tamed troll outside the player's active area keeps the zones within TrollZoneRadius (50 m)
///     of it loaded and simulated on this client:
///     - ZoneSystem.PokeLocalZone keeps the terrain of those zones (the game drops a zone that is not poked within its
///     TTL);
///     - the ZDOs of those sectors are added to the list ZNetScene.CreateObjects / RemoveObjects work on (so the troll
///     and its trees / rocks
///     exist and are not removed);
///     - unowned ZDOs there are claimed by this client (the game only claims inside a peer's own area), so the troll's
///     AI runs and the trees / veins it hits take damage. The own trolls are tracked by ZDOID (seen loaded, or found
///     once per world in the ZDO list), so a far troll is kept even when it was never near the player. Only zones
///     outside the player's active area are touched; nothing at all happens without slippers.
/// </summary>
internal static partial class TrollZones
{
    private const float TickSeconds = 1f;
    private const float ZoneSize = 64f;

    private const int
        MaxClaimsPerTick =
            // D-142: test run 235053 had single ticks of 26 - 35 ms when new zones came in; claims are repeated every
            // second, so the rest follows
            500;

    private const float ClaimMargin = 10f; // m beyond the farming radius: the troll walks, trees fall, drops roll
    private static readonly HashSet<ZDOID> Trolls = new();
    private static readonly List<Vector2s> Kept = new();
    private static readonly HashSet<Vector2s> KeptSet = new();
    private static readonly List<ZDO> Temp = new();
    private static readonly List<Vector2s> Stale = new();

    private static readonly List<Vector3>
        Centres = new(); // the far trolls of this tick: objects are claimed only within the farming radius of one

    private static readonly List<ZDO> Scan = new();
    private static readonly MethodInfo Poke = AccessTools.Method(typeof(ZoneSystem), "PokeLocalZone");

    private static readonly MethodInfo FindObjects = AccessTools.Method(typeof(ZDOMan), "FindObjects");

    // TEST-037: the 3rd parameter is HashSet<ZoneSystem.SectorIndex> in 1.0.20, not HashSet<int> - made from the real
    // parameter type
    private static readonly Type VisitedType = FindObjects != null && FindObjects.GetParameters().Length == 3
        ? FindObjects.GetParameters()[2].ParameterType
        : null;

    private static bool _broken;

    private static readonly List<ZoneObjects> Cached = new();
    private static readonly Dictionary<Vector2s, ZoneObjects> CachePool = new();
    private static readonly HashSet<ZDO> CacheSeen = new();
    private static readonly HashSet<ZDOID> LastClaimed = new();
    private static readonly HashSet<ZDOID> NowClaimed = new();
    private static readonly object[] FindArgs = new object[3];
    private static readonly object[] PokeArgs = new object[1];
    private static object _visited;

    private static readonly MethodInfo VisitedClear =
        VisitedType != null ? VisitedType.GetMethod("Clear", Type.EmptyTypes) : null;

    private static readonly Stopwatch Clock = new();
    private static double _tickMs;
    private static double _tickMaxMs;
    private static double _createMs;
    private static double _createMaxMs;
    private static int _tickCount;
    private static int _createCount;
    private static int _scanned;
    private static int _claimedTotal;
    private static int _reclaimed;
    private static float _nextStats;
    private static float _nextZoneLog;
    private static double _fullMs;
    private static double _fullMaxMs;
    private static int _fullCount;
    private static long _findTicks;
    private static long _claimTicks;
    private static readonly StringBuilder _zoneLines = new();

    private static int _scanIndex;
    private static bool _scanDone;
    private static ZDOMan _scanFor;
    private static float _next;
    private static int _lastKept = -1;

    /// Test override (stt.zonesSimulation): the game's simulation distance as a small graphics setting would make it
    /// (-1 = the game's real values). Applies to this class's view only - the lab never changes the graphics settings.
    internal static int TestNear { get; set; } = -1;

    internal static int TestTotal { get; set; } = -1;

    /// The own trolls TrollZones tracks (seen loaded or found in the ZDO list), loaded or not. Expected outcome: never
    /// null.
    internal static IEnumerable<ZDOID> TrackedTrolls => Trolls;

    /// The game's synced simulation distance (or the test override, as a classic square band). Expected outcome: near /
    /// total in zones.
    private static Sim ReadSim()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.ReadSim", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.ReadSim", RuleLog.StatusSeconds, $"TrollZones.ReadSim: entered (tick {Environment.TickCount})");
        }

        if (TestNear >= 0)
        {
            var readSim = new Sim(TestNear, TestTotal >= TestNear ? TestTotal : TestNear + 2, true);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.ReadSim:99", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollZones.ReadSim:99", RuleLog.StatusSeconds, $"TrollZones.ReadSim: returns {readSim}");
            }

            return readSim;
        }

        SimulationDistance g = ZNet.instance.GetSyncedSimulationDistance();
        var readSimResult = new Sim(g.NearSimulationDistance, g.TotalSimulationDistance, g.IsClassic);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.ReadSim:103", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.ReadSim:103", RuleLog.StatusSeconds, $"TrollZones.ReadSim: returns {readSimResult}");
        }

        return readSimResult;
    }

    /// Plugin.Update. Expected outcome: how many zones are kept alive this second (-1 = nothing done this frame).
    internal static int Tick()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("Sim.Tick", RuleLog.StatusSeconds))
        {
            ModLog.Every("Sim.Tick", RuleLog.StatusSeconds, $"Sim.Tick: entered (tick {Environment.TickCount})");
        }

        if (_broken || Time.time < _next)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Sim.Tick:129", RuleLog.StatusSeconds))
            {
                ModLog.Every("Sim.Tick:129", RuleLog.StatusSeconds, $"Sim.Tick: returns -1 (tick {Environment.TickCount})");
            }

            return -1;
        }

        try
        {
            int tickInner = TickInner();
            if (RuleLog.IsOn() && ModLog.IsDue("Sim.Tick:134", RuleLog.StatusSeconds))
            {
                ModLog.Every("Sim.Tick:134", RuleLog.StatusSeconds, $"Sim.Tick: returns {tickInner}");
            }

            return tickInner;
        }
        catch (Exception e)
        {
            Break("Tick", e);
            if (RuleLog.IsOn() && ModLog.IsDue("Sim.Tick:139", RuleLog.StatusSeconds))
            {
                ModLog.Every("Sim.Tick:139", RuleLog.StatusSeconds, $"Sim.Tick: returns -1 (tick {Environment.TickCount})");
            }

            return -1;
        }
    }

    // TEST-037: an exception here ran every frame and stopped the mod's later ticks - now it switches the zones off
    // once, with one error line.
    private static void Break(string where, Exception e)
    {
        _broken = true;
        Kept.Clear();
        KeptSet.Clear();
        Exception inner = e.InnerException ?? e;
        ModLog.Error("TrollZones: " + where + " failed - kept zones switched OFF for this session: " +
                     inner.GetType().Name + ": " + inner.Message);
    }

    private readonly record struct Sim
    {
        internal readonly int Near;
        internal readonly int Total;
        internal readonly bool Classic;

        internal Sim(int near, int total, bool classic)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Sim.Sim", RuleLog.StatusSeconds))
            {
                ModLog.Every("Sim.Sim", RuleLog.StatusSeconds, $"Sim.Sim(near={near}, total={total}, classic={classic})");
            }

            Near = near;
            Total = total;
            Classic = classic;
        }
    }
}
