// TrollZones.Claim.cs - The claim half of the tick (T-220, size split of TrollZones.Tick.cs): which objects of ...

using System.Diagnostics;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.World.Infrastructure;

// The claim half of the tick (T-220, size split of TrollZones.Tick.cs): which objects of the kept zones this client
// takes over.
internal static partial class TrollZones
{
    private const float LogPause = 5f;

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
            _nextZoneLog = Time.time + LogPause;
            _zoneLines.Length = 0;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollZones.ClaimSetup", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.ClaimSetup", RuleLog.StatusSeconds,
                $"TrollZones.ClaimSetup: session {pass.Session}, reach {claimReach}, claim near band {pass.ClaimNear}");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollZones.ClaimZone", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.ClaimZone", RuleLog.StatusSeconds,
                $"TrollZones.ClaimZone: zone {zone.x}/{zone.y} band {band}, {Cached.Count} cached");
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
            else
            {
                // nothing else to do for this case
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollZones.ZoneBand:350", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.ZoneBand:350", RuleLog.StatusSeconds, $"TrollZones.ZoneBand: returns {band ?? "unused"}");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollZones.FillZone:381", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.FillZone:381", RuleLog.StatusSeconds,
                $"TrollZones.FillZone: returns {zo.All.Count} object(s), {tally.Claimed} claimed");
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
        if (RuleLog.IsOn() && RuleLog.Due("TrollZones.PoolFor:400", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.PoolFor:400", RuleLog.StatusSeconds,
                $"TrollZones.PoolFor: returns zone {zone.x}/{zone.y}");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollZones.VisitObject", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.VisitObject", RuleLog.StatusSeconds,
                $"TrollZones.VisitObject: {tally.Unowned} unowned, {tally.Claimed} claimed so far");
        }
    }

    // D-139: only what a troll can reach. The kept zones are whole 64 m squares (3 x 3 around each troll, ~5 000
    // objects), the troll works within TrollZoneRadius (50 m): the rest was claimed every second for nothing (thousands
    // of SetOwner calls a second, each a ZDO update for the network). T-211 (run 20261103-124703): the game releases an
    // object its peer owns once it leaves the peer's ACTIVE area, and claims unowned ones only inside it. A far troll
    // that walks through a zone the game still lists as NEAR was therefore released and, with ClaimNearBand off, never
    // claimed again (it stopped, spot-return / far-troll-goes-home never arrived). The own tracked trolls (a handful of
    // ZDOs) are claimed in every band; ClaimNearBand only governs the other objects.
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollZones.TryClaim:458", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.TryClaim:458", RuleLog.StatusSeconds,
                $"TrollZones.TryClaim: returns {claim} - own troll {ownTroll}");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollZones.NoteClaim", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.NoteClaim", RuleLog.StatusSeconds,
                $"TrollZones.NoteClaim: {z.m_uid}, {pass.Reclaimed} reclaimed so far");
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
        if (RuleLog.IsOn() && RuleLog.Due("TrollZones.Finish", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.Finish", RuleLog.StatusSeconds,
                $"TrollZones.Finish: tick {ms:F2} ms, {pass.Scanned} scanned, {pass.Claimed} claimed");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollZones.Report", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollZones.Report", RuleLog.StatusSeconds,
                $"TrollZones.Report: zone log {pass.ZoneLog}, claimed {pass.Claimed}");
        }
    }
}
