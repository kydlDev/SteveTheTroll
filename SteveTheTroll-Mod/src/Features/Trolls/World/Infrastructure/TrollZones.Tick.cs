using System;
using System.Collections.Generic;
using System.Diagnostics;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.World.Infrastructure;

// The one-second tick (T-220, S3776: TickInner was one method of cognitive complexity 112): which zones to keep, then which
// objects of them to claim. One result variable and one log line per method; the per-tick facts travel in a Pass struct.
internal static partial class TrollZones
{
    /// What one tick works with: the game's view of the world, the radius, and the counters of the claim pass.
    private struct Pass
    {
        internal ZDOMan Zm;
        internal ZoneSystem Zs;
        internal Sim Sim;
        internal Vector2s Centre;
        internal Vector3 RefPos;
        internal float Radius, ClaimReach2;
        internal long Session;
        internal bool Debug, ClaimNear, ZoneLog;
        internal int Claimed, Scanned, Reclaimed;
    }

    /// What one zone found: objects without an owner and how many of them this client claimed.
    private struct ZoneTally
    {
        internal int Unowned, Claimed;
    }

    private static int TickInner()
    {
        int result = Time.time < _next ? -1 : TickNow();
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.TickInner:45", 2d))
        {
            ModLog.Every("TrollZones.TickInner:45", 2d, $"TrollZones.TickInner: returns {result} (line 45) (tick {Environment.TickCount})");
        }

        return result;
    }

    private static int TickNow()
    {
        _next = Time.time + TickSeconds;
        Clock.Reset();
        Clock.Start(); // D-141: the whole tick is measured, the clean-up included
        Kept.Clear();
        KeptSet.Clear();
        Cached.Clear();
        Centres.Clear();
        Player p = Player.m_localPlayer;
        ZDOMan zm = ZDOMan.instance;
        ZoneSystem zs = ZoneSystem.instance;
        int result = IsOff(p, zm, zs) ? SwitchOff(p, zm, zs) : KeepAndClaim(p, zm, zs);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.TickNow:66", 2d))
        {
            ModLog.Every("TrollZones.TickNow:66", 2d, $"TrollZones.TickNow: returns {result} (line 66)");
        }

        return result;
    }

    private static bool IsOff(Player p, ZDOMan zm, ZoneSystem zs)
    {
        bool off = p == null || zm == null || zs == null || ZNetScene.instance == null || ZNet.instance == null ||
                   !ModSettings.On || ModSettings.TrollZoneRadius.Value <= 0f || !TrollTaming.Wears(p);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.IsOff:78", 2d))
        {
            ModLog.Every("TrollZones.IsOff:78", 2d, $"TrollZones.IsOff: returns {off} (line 78)");
        }

        return off;
    }

    private static int SwitchOff(Player p, ZDOMan zm, ZoneSystem zs)
    {
        LogOff(p, zm, zs);
        if (CachePool.Count > 0)
        {
            CachePool.Clear();
        }

        int log = Log(0);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.SwitchOff:95", 2d))
        {
            ModLog.Every("TrollZones.SwitchOff:95", 2d, $"TrollZones.SwitchOff: returns {log} (line 95)");
        }

        return log;
    }

    private static int KeepAndClaim(Player p, ZDOMan zm, ZoneSystem zs)
    {
        Track(p, zm);
        Pass pass = StartPass(p, zm, zs);
        CollectKept(p.GetPlayerID(), in pass);
        PruneCache();
        ClaimSetup(ref pass);
        foreach (Vector2s zone in Kept)
        {
            ClaimZone(zone, ref pass);
        }

        Finish(in pass);
        int kept = Log(Kept.Count);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.KeepAndClaim:117", 2d))
        {
            ModLog.Every("TrollZones.KeepAndClaim:117", 2d, $"TrollZones.KeepAndClaim: returns {kept} (line 117)");
        }

        return kept;
    }

    private static Pass StartPass(Player p, ZDOMan zm, ZoneSystem zs)
    {
        Vector3 refPos = ZNet.instance != null ? ZNet.instance.GetReferencePosition() : p.transform.position;
        Pass pass = new Pass
        {
            Zm = zm,
            Zs = zs,
            RefPos = refPos,
            Radius = ModSettings.TrollZoneRadius.Value,
            // Item 1: the game's ACTUAL simulation band decides what it runs (low graphics: near 1 instead of 2)
            Sim = ReadSim(),
            Centre = ZoneSystem.GetZone(refPos)
        };
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.StartPass:138", 2d))
        {
            ModLog.Every("TrollZones.StartPass:138", 2d, $"TrollZones.StartPass: returns radius {pass.Radius} (line 138)");
        }

        return pass;
    }

    /// The own trolls decide which zones are kept; a troll that is gone (dead, not ours any more) leaves the list.
    private static void CollectKept(long me, in Pass pass)
    {
        var gone = new List<ZDOID>();
        foreach (ZDOID id in Trolls)
        {
            ZDO z = pass.Zm.GetZDO(id);
            if (z == null || z.GetFloat(ZDOVars.s_health, 1f) <= 0f || z.GetLong(TrollTaming.OwnerKey) != me)
            {
                LogGone(id, z, me);
                gone.Add(id);
            }
            else
            {
                KeepAround(id, z, in pass);
            }
        }

        foreach (ZDOID id in gone)
        {
            Trolls.Remove(id);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.CollectKept", 2d))
        {
            ModLog.Every("TrollZones.CollectKept", 2d, $"TrollZones.CollectKept: {Trolls.Count} troll(s), {gone.Count} gone");
        }
    }

    private static void KeepAround(ZDOID id, ZDO z, in Pass pass)
    {
        Vector3 pos = z.GetPosition();
        LastKnown[id] = pos.ToString("F0") + ", owner " + z.GetOwner() + ", health " +
                        z.GetFloat(ZDOVars.s_health, 1f).ToString("F0");
        // 2026-11-06 (diagnostics review): an own troll NOBODY owns is claimed here, before the zone decision. The
        // zone test below judges a whole 64 m zone and could skip a troll the game had already released; the claim
        // loop further down then never saw it.
        bool released = ZoneKeepRules.ShouldClaimOwnTroll(z.Persistent, z.HasOwner());
        if (released)
        {
            z.SetOwner(ZDOMan.GetSessionID());
            OwnTrollClaims++;
        }

        bool native = GameRuns(ZoneSystem.GetZone(pos), pass.RefPos, pass.Centre, pass.Sim);
        LogTroll(z, pos, pass.RefPos, pass.Centre, pass.Sim, Verdict(released, native));
        if (!native)
        {
            KeepSurrounding(pos, in pass);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.KeepAround", 2d))
        {
            ModLog.Every("TrollZones.KeepAround", 2d, $"TrollZones.KeepAround: troll {id} at {pos}, released {released}, native {native}");
        }
    }

    private static string Verdict(bool released, bool native)
    {
        string verdict = native
            ? "skip-native (the game runs its zone)"
            : "keep-zone (the game does not run its zone)";
        if (released)
        {
            verdict = "claimed-own-troll (it had no owner)";
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.Verdict:213", 2d))
        {
            ModLog.Every("TrollZones.Verdict:213", 2d, $"TrollZones.Verdict: returns {verdict} (line 213)");
        }

        return verdict;
    }

    /// A troll the game does not run: the 3 x 3 zones around it that reach into the farming radius are kept.
    private static void KeepSurrounding(Vector3 pos, in Pass pass)
    {
        Centres.Add(pos);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                KeepZone(pos, new Vector3(dx * ZoneSize, 0f, dz * ZoneSize), in pass);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.KeepSurrounding", 2d))
        {
            ModLog.Every("TrollZones.KeepSurrounding", 2d, $"TrollZones.KeepSurrounding: troll at {pos}, {Kept.Count} zone(s) kept so far");
        }
    }

    private static void KeepZone(Vector3 pos, Vector3 step, in Pass pass)
    {
        Vector2s zone = ZoneSystem.GetZone(pos + step);
        Vector3 c = ZoneSystem.GetZonePos(zone);
        float ex = Mathf.Max(Mathf.Abs(pos.x - c.x) - ZoneSize / 2f, 0f),
            ez = Mathf.Max(Mathf.Abs(pos.z - c.z) - ZoneSize / 2f, 0f);
        bool skip = ex * ex + ez * ez > pass.Radius * pass.Radius || KeptSet.Contains(zone) ||
                    GameRuns(zone, pass.RefPos, pass.Centre, pass.Sim);
        if (!skip)
        {
            KeptSet.Add(zone);
            Kept.Add(zone);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.KeepZone", 2d))
        {
            ModLog.Every("TrollZones.KeepZone", 2d, $"TrollZones.KeepZone: zone {zone.x}/{zone.y}, skipped {skip}");
        }
    }

    // D-141 (review): the pool kept an entry (and its ZDO lists) for every zone a troll ever visited and the tick
    // walked them all; only the kept zones stay
    private static void PruneCache()
    {
        if (CachePool.Count > Kept.Count)
        {
            Stale.Clear();
            foreach (Vector2s key in CachePool.Keys)
            {
                if (!KeptSet.Contains(key))
                {
                    Stale.Add(key);
                }
            }

            foreach (Vector2s key in Stale)
            {
                CachePool.Remove(key);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.PruneCache", 2d))
        {
            ModLog.Every("TrollZones.PruneCache", 2d, $"TrollZones.PruneCache: pool {CachePool.Count}, kept {Kept.Count}, stale {Stale.Count}");
        }
    }

    private static void ClaimSetup(ref Pass pass)
    {
        pass.Session = ZDOMan.GetSessionID();
        pass.Debug = ModLog.DebugOn;
        if (pass.Debug)
        {
            NowClaimed.Clear();
        }

        CacheSeen.Clear();
        pass.ClaimNear = ModSettings.ZoneClaimNearBand.Value;
        float claimReach = pass.Radius + ClaimMargin;
        pass.ClaimReach2 = claimReach * claimReach;
        pass.ZoneLog = pass.Debug && Time.time >= _nextZoneLog;
        if (pass.ZoneLog)
        {
            _nextZoneLog = Time.time + 5f;
            _zoneLines.Length = 0;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.ClaimSetup", 2d))
        {
            ModLog.Every("TrollZones.ClaimSetup", 2d, $"TrollZones.ClaimSetup: session {pass.Session}, reach {claimReach}, claim near band {pass.ClaimNear}");
        }
    }

    private static void ClaimZone(Vector2s zone, ref Pass pass)
    {
        string band = ZoneBand(zone, in pass);
        if (Poke != null)
        {
            PokeArgs[0] = zone;
            Poke.Invoke(pass.Zs, PokeArgs);
        }

        Temp.Clear();
        if (FindObjects != null)
        {
            Cached.Add(FillZone(zone, band, ref pass));
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.ClaimZone", 2d))
        {
            ModLog.Every("TrollZones.ClaimZone", 2d, $"TrollZones.ClaimZone: zone {zone.x}/{zone.y} band {band}, {Cached.Count} cached");
        }
    }

    /// The game's simulation band of a zone ("near" / "far" / "beyond"); only worked out when the answer is used.
    private static string ZoneBand(Vector2s zone, in Pass pass)
    {
        string band = null;
        if (pass.Debug || !pass.ClaimNear)
        {
            band = "beyond";
            if (Within(pass.Centre, zone, pass.Sim.Near, pass.Sim.Classic, false))
            {
                band = "near";
            }
            else if (Within(pass.Centre, zone, pass.Sim.Total, pass.Sim.Classic, true))
            {
                band = "far";
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.ZoneBand:350", 2d))
        {
            ModLog.Every("TrollZones.ZoneBand:350", 2d, $"TrollZones.ZoneBand: returns {band ?? "unused"} (line 350)");
        }

        return band;
    }

    private static ZoneObjects FillZone(Vector2s zone, string band, ref Pass pass)
    {
        long t0 = Stopwatch.GetTimestamp();
        Find(pass.Zm, zone, Temp);
        _findTicks += Stopwatch.GetTimestamp() - t0;
        pass.Scanned += Temp.Count;
        ZoneObjects zo = PoolFor(zone);
        bool mayClaim = pass.ClaimNear || band != "near";
        ZoneTally tally = default;
        t0 = Stopwatch.GetTimestamp();
        foreach (ZDO z in Temp)
        {
            VisitObject(z, zo, mayClaim, ref pass, ref tally);
        }

        _claimTicks += Stopwatch.GetTimestamp() - t0;
        if (pass.ZoneLog)
        {
            _zoneLines.Append("\n    zone ").Append(zone.x).Append('/').Append(zone.y).Append(' ').Append(band)
                .Append(": ").Append(Temp.Count).Append(" object(s), ").Append(tally.Unowned)
                .Append(" unowned persistent, ").Append(tally.Claimed).Append(" claimed");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.FillZone:381", 2d))
        {
            ModLog.Every("TrollZones.FillZone:381", 2d, $"TrollZones.FillZone: returns {zo.All.Count} object(s), {tally.Claimed} claimed (line 381)");
        }

        return zo;
    }

    private static ZoneObjects PoolFor(Vector2s zone)
    {
        ZoneObjects zo;
        if (!CachePool.TryGetValue(zone, out zo))
        {
            zo = new ZoneObjects { Zone = zone };
            CachePool[zone] = zo;
        }

        zo.All.Clear();
        zo.NotDistant.Clear();
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.PoolFor:400", 2d))
        {
            ModLog.Every("TrollZones.PoolFor:400", 2d, $"TrollZones.PoolFor: returns zone {zone.x}/{zone.y} (line 400)");
        }

        return zo;
    }

    private static void VisitObject(ZDO z, ZoneObjects zo, bool mayClaim, ref Pass pass, ref ZoneTally tally)
    {
        if (z != null)
        {
            if (z.Persistent && !z.HasOwner())
            {
                tally.Unowned++;
                if (TryClaim(z, mayClaim, ref pass))
                {
                    tally.Claimed++;
                }
            }

            // portal objects can come once per sector call
            if (CacheSeen.Add(z))
            {
                zo.All.Add(z);
                if (!z.Distant)
                {
                    zo.NotDistant.Add(z);
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.VisitObject", 2d))
        {
            ModLog.Every("TrollZones.VisitObject", 2d, $"TrollZones.VisitObject: {tally.Unowned} unowned, {tally.Claimed} claimed so far");
        }
    }

    // D-139: only what a troll can reach. The kept zones are whole 64 m squares (3 x 3 around each troll, ~5 000
    // objects), the troll works within TrollZoneRadius (50 m): the rest was claimed every second for nothing (thousands
    // of SetOwner calls a second, each a ZDO update for the network).
    // T-211 (run 20261103-124703): the game releases an object its peer owns once it leaves the peer's ACTIVE area, and
    // claims unowned ones only inside it. A far troll that walks through a zone the game still lists as NEAR was
    // therefore released and, with ClaimNearBand off, never claimed again (it stopped, spot-return / far-troll-goes-home
    // never arrived). The own tracked trolls (a handful of ZDOs) are claimed in every band; ClaimNearBand only governs
    // the other objects.
    private static bool TryClaim(ZDO z, bool mayClaim, ref Pass pass)
    {
        bool ownTroll = Trolls.Contains(z.m_uid);
        bool claim = (mayClaim || ownTroll) && pass.Claimed < MaxClaimsPerTick &&
                     NearTroll(z.GetPosition(), pass.ClaimReach2);
        if (claim)
        {
            z.SetOwner(pass.Session);
            pass.Claimed++;
            NoteClaim(z, ownTroll && !mayClaim, ref pass);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.TryClaim:458", 2d))
        {
            ModLog.Every("TrollZones.TryClaim:458", 2d, $"TrollZones.TryClaim: returns {claim} (line 458) - own troll {ownTroll}");
        }

        return claim;
    }

    private static void NoteClaim(ZDO z, bool ownTrollInNearBand, ref Pass pass)
    {
        if (pass.Debug)
        {
            if (ownTrollInNearBand)
            {
                ModLog.Verbose("TrollZones: own troll " + z.m_uid +
                               " claimed in a zone of the game's near band (the game had released it " +
                               "outside the active area)");
            }

            if (LastClaimed.Contains(z.m_uid))
            {
                pass.Reclaimed++;
            }

            NowClaimed.Add(z.m_uid);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.NoteClaim", 2d))
        {
            ModLog.Every("TrollZones.NoteClaim", 2d, $"TrollZones.NoteClaim: {z.m_uid}, {pass.Reclaimed} reclaimed so far");
        }
    }

    /// The pass is over: what was claimed is remembered, the time of the tick counted and, in debug, reported.
    private static void Finish(in Pass pass)
    {
        if (pass.Debug)
        {
            LastClaimed.Clear();
            foreach (ZDOID id in NowClaimed)
            {
                LastClaimed.Add(id);
            }
        }

        _scanned += pass.Scanned;
        _claimedTotal += pass.Claimed;
        _reclaimed += pass.Reclaimed;
        Clock.Stop();
        double ms = Clock.Elapsed.TotalMilliseconds;
        _tickMs += ms;
        _tickCount++;
        if (ms > _tickMaxMs)
        {
            _tickMaxMs = ms;
        }

        Report(in pass);
        Stats();
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.Finish", 2d))
        {
            ModLog.Every("TrollZones.Finish", 2d, $"TrollZones.Finish: tick {ms:F2} ms, {pass.Scanned} scanned, {pass.Claimed} claimed");
        }
    }

    private static void Report(in Pass pass)
    {
        if (pass.ZoneLog)
        {
            ModLog.Verbose("TrollZones: per kept zone (band = the game's simulation band; near " +
                           pass.Sim.Near + ", total " + pass.Sim.Total +
                           " zones; claim in the near band " + (pass.ClaimNear ? "ON" : "OFF (test)") + ")" +
                           _zoneLines);
        }

        if (pass.Claimed > 0 && pass.Debug)
        {
            ModLog.Verbose("TrollZones: " + pass.Claimed + " unowned object(s) claimed in " + Kept.Count +
                           " kept zone(s), " + pass.Reclaimed +
                           " of them were already claimed by this client in the pass before (the game gave them back)");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.Report", 2d))
        {
            ModLog.Every("TrollZones.Report", 2d, $"TrollZones.Report: zone log {pass.ZoneLog}, claimed {pass.Claimed}");
        }
    }
}
