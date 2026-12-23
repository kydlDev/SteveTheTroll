// TrollCensus.cs - D-085 (TEST-037: 11 trolls spawned around the bed while the cap was 6 - the game's max ...

using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

/// <summary>
///     D-085 (TEST-037: 11 trolls spawned around the bed while the cap was 6 - the game's max spawned counts only the
///     trolls near ONE spawn zone, and each zone around the bed could fill up to 6): how many trolls (wild + tamed,
///     loaded or not) stand within SpawnBedRadius of the local player's bed. Counted from the world's troll ZDOs in
///     slices (GetAllZDOsWithPrefabIterative, a little each frame), a fresh count every RecountSeconds; a troll spawned
///     in between is added at once (Spawned), so a burst cannot pass the cap.
/// </summary>
internal static class TrollCensus
{
    private const float RecountSeconds = 5f;
    private static readonly List<ZDO> Scan = new();
    private static int _index;
    private static int _count = -1;
    private static int _extra;
    private static float _nextStart;
    private static bool _scanning;
    private static ZDOMan _for;

    /// Trolls within the bed radius at the last full count + those spawned since (-1 = not counted yet / no bed).
    internal static int Count => _count < 0 ? -1 : _count + _extra;

    /// A troll was just spawned near the bed (TrollSpawnBoost.SpawnOne). Expected outcome: the new count.
    internal static int Spawned()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollCensus.Spawned", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCensus.Spawned", RuleLog.StatusSeconds, $"TrollCensus.Spawned: entered (tick {Environment.TickCount})");
        }

        if (_count >= 0)
        {
            _extra++;
        }

        int spawnedResult = Count;
        if (RuleLog.IsOn() && RuleLog.Due("TrollCensus.Spawned:50", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCensus.Spawned:50", RuleLog.StatusSeconds, $"TrollCensus.Spawned: returns {spawnedResult}");
        }

        return spawnedResult;
    }

    /// Plugin.Update: one slice of the world scan. Expected outcome: whether a count finished this frame.
    internal static bool Tick()
    {
        ZDOMan zm = ZDOMan.instance;
        Player p = Player.m_localPlayer;
        PlayerProfile profile = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
        bool counted = false;
        if (zm == null || p == null || profile == null || !profile.HaveCustomSpawnPoint())
        {
            _count = -1;
            _scanning = false;
        }
        else
        {
            counted = Step(zm, profile);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollCensus.Tick:76", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCensus.Tick:76", RuleLog.StatusSeconds,
                $"TrollCensus.Tick: returns {counted} (tick {Environment.TickCount})");
        }

        return counted;
    }

    // One slice of the census scan. Expected outcome: true when the scan finished and the count is new.
    private static bool Step(ZDOMan zm, PlayerProfile profile)
    {
        if (zm != _for)
        {
            _for = zm;
            _scanning = false;
            _count = -1;
            _nextStart = 0f;
        }

        bool counted = false;
        if (_scanning || Time.time >= _nextStart)
        {
            if (!_scanning)
            {
                _scanning = true;
                _index = 0;
                Scan.Clear();
            }

            if (zm.GetAllZDOsWithPrefabIterative(TrollTaming.TrollPrefab, Scan, ref _index))
            {
                Tally(profile.GetCustomSpawnPoint());
                counted = true;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollCensus.Step:112", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCensus.Step:112", RuleLog.StatusSeconds,
                $"TrollCensus.Step: returns {counted} - scanning {_scanning}");
        }

        return counted;
    }

    // The scan is complete: counts the trolls within the spawn bed radius and starts the wait for the next scan.
    private static void Tally(Vector3 bed)
    {
        float r2 = ModSettings.SpawnBedRadius.Value * ModSettings.SpawnBedRadius.Value;
        int n = 0;
        foreach (ZDO z in Scan)
        {
            if (z != null)
            {
                Vector3 d = z.GetPosition() - bed;
                d.y = 0f;
                if (d.sqrMagnitude <= r2)
                {
                    n++;
                }
            }
        }

        if (n != _count + _extra)
        {
            ModLog.Verbose("TrollCensus: " + n + " troll(s) within " + ModSettings.SpawnBedRadius.Value +
                           " m of the bed (" + Scan.Count + " in the world)");
        }

        _count = n;
        _extra = 0;
        _scanning = false;
        _nextStart = Time.time + RecountSeconds;
        Scan.Clear();
        if (RuleLog.IsOn() && RuleLog.Due("TrollCensus.Tally:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCensus.Tally:0", RuleLog.StatusSeconds, $"TrollCensus.Tally: done - {n} troll(s) - inputs (bed={bed})");
        }
    }
}
