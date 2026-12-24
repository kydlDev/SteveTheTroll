// TrollZones.Part2.cs - Part 2 of TrollZones (split out so the class stays under the size limit)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.World.Infrastructure;

/// <summary>Part 2 of TrollZones (split out so the class stays under the size limit).</summary>
internal static partial class TrollZones
{
    private const int VisitedArgument = 2;
    private const double OffLogSeconds = 10d;
    private const double DecisionLogSeconds = 3d;

    private static readonly Dictionary<ZDOID, string> LastKnown = new();

    /// How many own trolls without an owner the zone tick claimed directly this session (tests read it).
    internal static int OwnTrollClaims { get; set; }

    /// Sectors kept now (for the in-game check and the log).
    internal static int KeptCount => Kept.Count;

    // Review figures (D-138): what the zone work costs, every 5 s - the numbers to compare before / after and with
    // [TrollZones] radius 0.
    private static void Stats()
    {
        if (!ModLog.DebugOn || Time.time < _nextStats)
        {
            if (RuleLog.Due("TrollZones.Stats:37", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollZones.Stats:37", RuleLog.StatusSeconds,
                    $"TrollZones.Stats: returns (tick {Environment.TickCount})");
            }

            return;
        }

        _nextStats = Time.time + LogPause;
        ModLog.Verbose("TrollZones: last 5 s - Tick " + _tickCount + "x avg " +
                       (_tickCount > 0 ? _tickMs / _tickCount : 0).ToString("F2", CultureInfo.InvariantCulture)
                       + " ms, max " +
                       _tickMaxMs.ToString("F2", CultureInfo.InvariantCulture) + " ms; CreateObjects prefix "
                       + _createCount
                       + "x avg " + (_createCount > 0 ? _createMs / _createCount : 0).ToString("F3",
                           CultureInfo.InvariantCulture) + " ms, max " +
                       _createMaxMs.ToString("F3", CultureInfo.InvariantCulture) + " ms; " + Kept.Count + " zone(s), "
                       + _scanned +
                       " object(s) scanned, "
                       + _claimedTotal + " claimed (" + _reclaimed + " of them again after the game gave them back)");
        ModLog.Verbose("TrollZones: last 5 s - the game's whole CreateObjects (with our prefix) " + _fullCount +
                       "x avg " + (_fullCount > 0 ? _fullMs / _fullCount : 0).ToString("F2",
                           CultureInfo.InvariantCulture) + " ms, max " +
                       _fullMaxMs.ToString("F2", CultureInfo.InvariantCulture) + " ms; zone cache " + CachePool.Count
                       + " entr(ies) for " +
                       Kept.Count + " kept zone(s)");
        _fullMs = _fullMaxMs = 0;
        _fullCount = 0;
        double perMs = 1000.0 / Stopwatch.Frequency;
        ModLog.Verbose("TrollZones: last 5 s - of the Tick time "
                       + (_findTicks * perMs).ToString("F1", CultureInfo.InvariantCulture) +
                       " ms went into FindObjects and " + (_claimTicks * perMs).ToString("F1",
                           CultureInfo.InvariantCulture) +
                       " ms into the claim / cache loop");
        _findTicks = _claimTicks = 0;
        _tickMs = _tickMaxMs = _createMs = _createMaxMs = 0;
        _tickCount = _createCount = _scanned = _claimedTotal = _reclaimed = 0;
    }

    /// Is `zone` inside the game's own ring of `radius` zones around `centre`? Classic distance = a square (the game's
    /// IsClassic rule), else the game's ZonesWithinRadius. Expected outcome: the game's answer for this zone.
    private static bool Within(Vector2s centre, Vector2s zone, int radius, bool classic, bool ghost)
    {
        if (RuleLog.Due("TrollZones.Within", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.Within", RuleLog.StatusSeconds,
                $"TrollZones.Within(centre={centre}, zone={zone}, radius={radius}, classic={classic}, ghost={ghost})");
        }

        if (classic)
        {
            bool withinResult = Math.Max(Math.Abs(zone.x - centre.x), Math.Abs(zone.y - centre.y)) <= radius;
            if (RuleLog.Due("TrollZones.Within:83", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollZones.Within:83", RuleLog.StatusSeconds,
                    $"TrollZones.Within: returns {withinResult}");
            }

            return withinResult;
        }

        bool zonesWithinRadius = ZoneSystem.instance.ZonesWithinRadius(centre, zone, radius, ghost);
        if (RuleLog.Due("TrollZones.Within:94", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.Within:94", RuleLog.StatusSeconds,
                $"TrollZones.Within: returns {zonesWithinRadius}");
        }

        return zonesWithinRadius;
    }

    /// Does the game itself simulate this zone: inside its active area AND inside the synced near band (smaller at low
    /// graphics settings). Expected outcome: true = leave it to the game.
    private static bool GameRuns(Vector2s zone, Vector3 refPos, Vector2s centre, Sim sim)
    {
        if (RuleLog.Due("TrollZones.GameRuns", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.GameRuns", RuleLog.StatusSeconds,
                $"TrollZones.GameRuns(zone={zone}, refPos={refPos}, centre={centre}, sim={sim})");
        }

        return ZoneKeepRules.GameRunsZone(
            ZNetScene.InActiveArea(ZoneSystem.GetZonePos(zone), refPos),
            Within(centre, zone, sim.Near, sim.Classic, false));
    }

    /// A tracked troll leaves the zone keeper's list: why (no ZDO any more / dead / no longer this player's) and where
    /// it was last seen with its owner then (hub-walk-back: "the ZDO is gone" said nothing about when or why). Expected
    /// outcome: one line.
    private static void LogGone(ZDOID id, ZDO z, long me)
    {
        string last;
        LastKnown.TryGetValue(id, out last);
        string why = z == null
            ? "its ZDO no longer exists (destroyed, or no object and no saved data left)"
            : "it no longer belongs to this player (tamed owner " + z.GetLong(TrollTaming.OwnerKey) +
              ", this player " + me + ")";
        if (z != null && z.GetFloat(ZDOVars.s_health, 1f) <= 0f)
        {
            why = "it is dead";
        }

        ModLog.Info("TrollZones: troll " + id + " dropped from the zone keeper - " + why + "; last known: " +
                    (last ?? "never seen here") +
                    (z != null
                        ? "; ZDO now at " + z.GetPosition().ToString("F0", CultureInfo.InvariantCulture)
                                          + ", owner " + z.GetOwner()
                        : ""));
        LastKnown.Remove(id);
    }

    /// One line per tracked troll every 3 s: what the zone tick decided and the facts behind it - the troll's position
    /// and distance, its zone and the zone's centre, the game's active-area answer for the troll's OWN position and for
    /// the zone centre (they can differ), the near band, the synced simulation distance and the owner. Expected
    /// outcome: a line when due, nothing otherwise.
    private static void LogTroll(ZDO z, Vector3 pos, Vector3 refPos, Vector2s centre, Sim sim, string decision)
    {
        string key = "TrollZones.troll." + z.m_uid;
        if (!ModLog.IsDue(key, DecisionLogSeconds))
        {
            if (RuleLog.Due("TrollZones.LogTroll:152", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollZones.LogTroll:152", RuleLog.StatusSeconds,
                    $"TrollZones.LogTroll: returns - inputs (z={z}, pos={pos}, refPos={refPos}, centre={centre}, " +
                    $"sim={sim}, decision={decision})");
            }

            return;
        }

        Vector2s zone = ZoneSystem.GetZone(pos);
        Vector3 zc = ZoneSystem.GetZonePos(zone);

        if (RuleLog.IsOn())
        {
            ModLog.Every(key, DecisionLogSeconds, "TrollZones: troll " + z.m_uid + " decision " + decision + " - at "
                                                  + pos.ToString("F0", CultureInfo.InvariantCulture) +
                                                  ", " +
                                                  Vector2.Distance(new Vector2(pos.x, pos.z),
                                                          new Vector2(refPos.x, refPos.z))
                                                      .ToString("F0", CultureInfo.InvariantCulture) +
                                                  " m from the player, zone "
                                                  + zone.x + "," + zone.y + " (centre " +
                                                  zc.ToString("F0", CultureInfo.InvariantCulture)
                                                  + "), inside the game's active area: troll position " +
                                                  ZNetScene.InActiveArea(pos, refPos) + " / zone centre " +
                                                  ZNetScene.InActiveArea(zc, refPos) +
                                                  ", near band " + Within(centre, zone, sim.Near, sim.Classic, false) +
                                                  ", simulation near " + sim.Near + " total " + sim.Total +
                                                  (sim.Classic ? " classic" : "") +
                                                  ", owner " + z.GetOwner() + " (this client " + ZDOMan.GetSessionID() +
                                                  ")");
        }
    }

    /// Why the zone tick does nothing (every 10 s): no player, the world is not ready, the mod is off, the radius is 0,
    /// or the player wears no slippers. Expected outcome: a line when due.
    private static void LogOff(Player p, ZDOMan zm, ZoneSystem zs)
    {
        if (!ModLog.IsDue("TrollZones.off", OffLogSeconds))
        {
            RuleLog.Decision("TrollZones.LogOff:184", "nothing to do");
            return;
        }

        string why = WhyOff(p, zm != null && zs != null);
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollZones.off", OffLogSeconds, "TrollZones: idle - " + why + ", " + Trolls.Count
                                                          + " tracked troll(s)");
        }
    }

    private static string WhyOff(Player p, bool managers)
    {
        string why = "unknown";
        if (p == null)
        {
            why = "no local player";
        }
        else if (!managers || ZNetScene.instance == null || ZNet.instance == null)
        {
            why = "the world is not ready";
        }
        else if (!ModSettings.On)
        {
            why = "the mod is switched off";
        }
        else if (ModSettings.TrollZoneRadius.Value <= 0f)
        {
            why = "TrollZoneRadius is 0";
        }
        else if (!TrollTaming.Wears(p))
        {
            why = "the player wears no slippers (skip-because-slippers-off: far trolls are left to the game)";
        }
        else
        {
            // nothing of these: "unknown"
        }

        return RuleLog.Decision("TrollZones.WhyOff", why);
    }

    /// Is `at` within sqrt(reach2) metres (flat) of a far troll of this tick? Expected outcome: true when a troll can
    /// reach it.
    private static bool NearTroll(Vector3 at, float reach2)
    {
        if (RuleLog.Due("TrollZones.NearTroll", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.NearTroll", RuleLog.StatusSeconds,
                $"TrollZones.NearTroll(at={at}, reach2={reach2})");
        }

        for (int i = 0; i < Centres.Count; i++)
        {
            float dx = at.x - Centres[i].x;
            float dz = at.z - Centres[i].z;
            if (dx * dx + dz * dz <= reach2)
            {
                if (RuleLog.Due("TrollZones.NearTroll:234", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("TrollZones.NearTroll:234", RuleLog.StatusSeconds,
                        $"TrollZones.NearTroll: returns true - inputs (at={at}, reach2={reach2})");
                }

                return true;
            }
        }

        if (RuleLog.Due("TrollZones.NearTroll:246", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.NearTroll:246", RuleLog.StatusSeconds,
                $"TrollZones.NearTroll: returns false - inputs (at={at}, reach2={reach2})");
        }

        return false;
    }

    private static int Log(int n)
    {
        if (n != _lastKept)
        {
            _lastKept = n;
            ModLog.Verbose("TrollZones: " + n + " zone(s) kept alive around " + Trolls.Count +
                           " own troll(s) outside the player's area");
        }

        int logResult = n;
        if (RuleLog.Due("TrollZones.Log:266", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.Log:266", RuleLog.StatusSeconds, $"TrollZones.Log: returns {logResult}");
        }

        return logResult;
    }

    // Own tamed trolls: the loaded ones every tick, plus one pass over the world's troll ZDOs (a slice per tick) per
    // world.
    private static void Track(Player p, ZDOMan zm)
    {
        long me = p.GetPlayerID();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (TrollIs.TamedBy(c, me))
            {
                ZDO z = TrollTaming.Zdo(c);
                if (z != null)
                {
                    Trolls.Add(z.m_uid);
                }
            }
        }

        if (_scanFor != zm)
        {
            _scanFor = zm;
            _scanDone = false;
            _scanIndex = 0;
            Scan.Clear();
            Trolls.Clear();
        }

        if (!_scanDone)
        {
            _scanDone = zm.GetAllZDOsWithPrefabIterative(TrollTaming.TrollPrefab, Scan, ref _scanIndex);
            if (_scanDone)
            {
                FinishScan(me);
            }
        }

        if (RuleLog.Due("TrollZones.Track:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.Track:0", RuleLog.StatusSeconds,
                $"TrollZones.Track: scan done {_scanDone} - inputs (p={p}, zm={zm})");
        }
    }

    // The world scan is complete: adds the player's own tamed trolls (also the unloaded ones) to Trolls.
    private static void FinishScan(long me)
    {
        int found = 0;
        foreach (ZDO z in Scan)
        {
            if (z != null && z.GetBool(ZDOVars.s_tamed) && z.GetLong(TrollTaming.OwnerKey) == me)
            {
                Trolls.Add(z.m_uid);
                found++;
            }
        }

        ModLog.Verbose(
            "TrollZones: world scan done - " + Scan.Count + " troll(s) in the world, " + found + " own tamed");
        Scan.Clear();
        if (RuleLog.Due("TrollZones.FinishScan:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.FinishScan:0", RuleLog.StatusSeconds,
                $"TrollZones.FinishScan: found {found} - inputs (me={me})");
        }
    }

    /// Item 4 (self-heal, first rung): pokes the zone at `position` and its 8 neighbours so the terrain stays loaded
    /// this second. Expected outcome: how many zones were poked.
    internal static int KeepAround(Vector3 position)
    {
        if (RuleLog.Due("Create.KeepAround", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Create.KeepAround", RuleLog.StatusSeconds, $"Create.KeepAround(position={position})");
        }

        ZoneSystem zs = ZoneSystem.instance;
        if (zs == null || Poke == null)
        {
            if (RuleLog.Due("Create.KeepAround:352", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Create.KeepAround:352", RuleLog.StatusSeconds,
                    $"Create.KeepAround: returns 0 - inputs (position={position})");
            }

            return 0;
        }

        int n = 0;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                PokeArgs[0] = ZoneSystem.GetZone(position + new Vector3(dx * ZoneSize, 0f, dz * ZoneSize));
                Poke.Invoke(zs, PokeArgs);
                n++;
            }
        }

        int keepAround = n;
        if (RuleLog.Due("Create.KeepAround:374", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Create.KeepAround:374", RuleLog.StatusSeconds, $"Create.KeepAround: returns {keepAround}");
        }

        return keepAround;
    }

    /// Is the zone at `position` one of the sectors kept now? Expected outcome: true when TrollZones pokes and
    /// simulates it.
    internal static bool IsZoneKept(Vector3 position)
    {
        if (RuleLog.Due("Create.IsZoneKept", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Create.IsZoneKept", RuleLog.StatusSeconds, $"Create.IsZoneKept(position={position})");
        }

        bool contains = KeptSet.Contains(ZoneSystem.GetZone(position));
        if (RuleLog.Due("Create.IsZoneKept:394", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Create.IsZoneKept:394", RuleLog.StatusSeconds, $"Create.IsZoneKept: returns {contains}");
        }

        return contains;
    }

    /// One FindObjects call with reused arguments and a cleared (so equal to fresh) visited set. Expected outcome:
    /// `into` holds the zone's ZDOs.
    private static void Find(ZDOMan zm, Vector2s zone, List<ZDO> into)
    {
        if (RuleLog.Due("Create.Find", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Create.Find", RuleLog.StatusSeconds, $"Create.Find(zm={zm}, zone={zone}, into={into})");
        }

        if (_visited == null)
        {
            _visited = NewVisited();
        }

        if (VisitedClear != null)
        {
            VisitedClear.Invoke(_visited, null);
        }
        else
        {
            _visited = NewVisited();
        }

        FindArgs[0] = zone;
        FindArgs[1] = into;
        FindArgs[VisitedArgument] = _visited;
        FindObjects.Invoke(zm, FindArgs);
    }

    /// A fresh "visited sectors" set of the type the game's FindObjects wants. Expected outcome: the set, or null when
    /// it cannot be made.
    internal static object NewVisited()
    {
        if (RuleLog.Due("Create.NewVisited", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Create.NewVisited", RuleLog.StatusSeconds,
                $"Create.NewVisited: entered (tick {Environment.TickCount})");
        }

        object newVisited = VisitedType != null ? Activator.CreateInstance(VisitedType) : null;
        if (RuleLog.Due("Create.NewVisited:443", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Create.NewVisited:443", RuleLog.StatusSeconds, $"Create.NewVisited: returns {newVisited}");
        }

        return newVisited;
    }
}
