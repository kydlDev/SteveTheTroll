// TrollZones.Tick.cs - The one-second tick (T-220, S3776: TickInner was one method of cognitive complexity ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.World.Infrastructure;

// The one-second tick (T-220, S3776: TickInner was one method of cognitive complexity 112): which zones to keep, then
// which objects of them to claim. One result variable and one log line per method; the per-tick facts travel in a Pass
// struct.
internal static partial class TrollZones
{
    private static int TickInner()
    {
        int result = Time.time < _next ? -1 : TickNow();
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.TickInner:45", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.TickInner:45", RuleLog.StatusSeconds,
                $"TrollZones.TickInner: returns {result} (tick {Environment.TickCount})");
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.TickNow:66", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.TickNow:66", RuleLog.StatusSeconds, $"TrollZones.TickNow: returns {result}");
        }

        return result;
    }

    private static bool IsOff(Player p, ZDOMan zm, ZoneSystem zs)
    {
        bool off = p == null || zm == null || zs == null || ZNetScene.instance == null || ZNet.instance == null ||
                   !ModSettings.On || ModSettings.TrollZoneRadius.Value <= 0f || !TrollTaming.Wears(p);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.IsOff:78", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.IsOff:78", RuleLog.StatusSeconds, $"TrollZones.IsOff: returns {off}");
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.SwitchOff:95", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.SwitchOff:95", RuleLog.StatusSeconds, $"TrollZones.SwitchOff: returns {log}");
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.KeepAndClaim:117", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.KeepAndClaim:117", RuleLog.StatusSeconds, $"TrollZones.KeepAndClaim: returns {kept}");
        }

        return kept;
    }

    private static Pass StartPass(Player p, ZDOMan zm, ZoneSystem zs)
    {
        Vector3 refPos = ZNet.instance != null ? ZNet.instance.GetReferencePosition() : p.transform.position;
        var pass = new Pass
        {
            Zm = zm,
            Zs = zs,
            RefPos = refPos,
            Radius = ModSettings.TrollZoneRadius.Value,
            // Item 1: the game's ACTUAL simulation band decides what it runs (low graphics: near 1 instead of 2)
            Sim = ReadSim(),
            Centre = ZoneSystem.GetZone(refPos)
        };
        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.StartPass:138", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.StartPass:138", RuleLog.StatusSeconds,
                $"TrollZones.StartPass: returns radius {pass.Radius}");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.CollectKept", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.CollectKept", RuleLog.StatusSeconds,
                $"TrollZones.CollectKept: {Trolls.Count} troll(s), {gone.Count} gone");
        }
    }

    private static void KeepAround(ZDOID id, ZDO z, in Pass pass)
    {
        Vector3 pos = z.GetPosition();
        LastKnown[id] = pos.ToString("F0", CultureInfo.InvariantCulture) + ", owner " + z.GetOwner() + ", health " +
                        z.GetFloat(ZDOVars.s_health, 1f).ToString("F0", CultureInfo.InvariantCulture);
        // 2026-11-06 (diagnostics review): an own troll NOBODY owns is claimed here, before the zone decision. The zone
        // test below judges a whole 64 m zone and could skip a troll the game had already released; the claim loop
        // further down then never saw it.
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.KeepAround", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.KeepAround", RuleLog.StatusSeconds,
                $"TrollZones.KeepAround: troll {id} at {pos}, released {released}, native {native}");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.Verdict:213", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.Verdict:213", RuleLog.StatusSeconds, $"TrollZones.Verdict: returns {verdict}");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.KeepSurrounding", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.KeepSurrounding", RuleLog.StatusSeconds,
                $"TrollZones.KeepSurrounding: troll at {pos}, {Kept.Count} zone(s) kept so far");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.KeepZone", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.KeepZone", RuleLog.StatusSeconds, $"TrollZones.KeepZone: zone {zone.x}/{zone.y}, skipped {skip}");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollZones.PruneCache", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollZones.PruneCache", RuleLog.StatusSeconds,
                $"TrollZones.PruneCache: pool {CachePool.Count}, kept {Kept.Count}, stale {Stale.Count}");
        }
    }

    /// What one tick works with: the game's view of the world, the radius, and the counters of the claim pass.
    private record struct Pass
    {
        internal ZDOMan Zm;
        internal ZoneSystem Zs;
        internal Sim Sim;
        internal Vector2s Centre;
        internal Vector3 RefPos;
        internal float Radius;
        internal float ClaimReach2;
        internal long Session;
        internal bool Debug;
        internal bool ClaimNear;
        internal bool ZoneLog;
        internal int Claimed;
        internal int Scanned;
        internal int Reclaimed;
    }

    /// What one zone found: objects without an owner and how many of them this client claimed.
    private record struct ZoneTally
    {
        internal int Unowned;
        internal int Claimed;
    }
}
