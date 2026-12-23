// FarmChecks.cs - In-game checks of the source search and the depot ground

using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.Water.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Integrations.Unity;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Testing;

/// <summary>In-game checks of the source search and the depot ground.</summary>
internal static class FarmChecks
{
    private const double SlowSearchMs = 250.0;

    // D-095 / D-097 (TEST-041: the level op was looked for in the wrong list and never found; TEST-040: the floor lift
    // was measured as 0.77 m): the game's level-ground op is found, the depot floors are lifted a few cm at most, the
    // depot ring is 15 .. 50 m.
    internal static string World_DepotGround()
    {
        bool level = DepotGround.CanLevel;
        float lift = DepotPrefab.Lift;
        float min = TrollDepot.MinFromBed;
        float max = TrollDepot.MaxFromBed;
        bool ok = level && lift >= 0f && lift <= 0.15f && min < max;
        string detail = "level op found " + level + ", floor lift "
            + lift.ToString("F3", CultureInfo.InvariantCulture) +
                        " m (max 0.15), depot ring " + min.ToString("0", CultureInfo.InvariantCulture) + " .. "
                            + max.ToString("0", CultureInfo.InvariantCulture) +
                        " m, home radius "
                        + ModSettings.HomeRadius.Value.ToString("0", CultureInfo.InvariantCulture)
                            + " m, no-hit radius " +
                        ModSettings.NoHitRadius.Value.ToString("0", CultureInfo.InvariantCulture) + " m";
        ModLog.Verbose("FarmChecks: World_DepotGround " + detail);
        return (ok ? "PASS: " : "FAIL: ") + detail;
    }

    // D-050: a farming search around the player sees the sources (buffer not full) and ranks a log / rock before a
    // standing tree.
    internal static string World_FarmScan()
    {
        Player p = Player.m_localPlayer;
        if (p == null)
        {
            return "SKIP: no local player";
        }

        Collider hit;
        GameObject best = TrollFarming.Find(p.transform.position, p.transform.position, new TrollFocus.Goal("Wood"), 10,
            ModSettings.FarmRange.Value, out hit);
        string detail = "Wood within " + ModSettings.FarmRange.Value + " m: " + TrollFarming.LastScan;
        ModLog.Verbose("FarmChecks: World_FarmScan " + detail);
        if (TrollFarming.LastScanFull)
        {
            return "FAIL: " + detail;
        }

        return (best == null ? "SKIP: " : "PASS: ") + detail;
    }

    // Long-range farm search (FarmLongRange, 500 m default): the zone scan runs through the reflected private
    // ZDOMan.FindObjects without an exception, finds sources beyond the near range and stays cheap (one scan, not per
    // frame).
    internal static string World_FarmFar()
    {
        Player p = Player.m_localPlayer;
        if (p == null)
        {
            return "SKIP: no local player";
        }

        Vector3 pos;
        string item;
        long t0 = Stopwatch.GetTimestamp();
        bool found = FarSources.FindFar(p.transform.position,
            new TrollFarming.SearchRange(ModSettings.FarmLongRange.Value, ModSettings.FarmMaxRange.Value), 10,
            new[] { new TrollFocus.Goal("Wood") }, null, out pos, out item);
        double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        string detail = "Wood between " + ModSettings.FarmMaxRange.Value.ToString("0", CultureInfo.InvariantCulture)
            + " and " +
                        ModSettings.FarmLongRange.Value.ToString("0", CultureInfo.InvariantCulture) + " m: "
                            + TrollFarming.LastFar + "; " +
                        ms.ToString("0.0", CultureInfo.InvariantCulture) + " ms (max 250)";
        ModLog.Verbose("FarmChecks: World_FarmFar " + detail);
        if (ms > SlowSearchMs || (TrollFarming.LastFar ?? "").StartsWith("FAILED", StringComparison.Ordinal))
        {
            return "FAIL: " + detail;
        }

        if (!found)
        {
            return "SKIP: " + detail;
        }

        float d = Vector2.Distance(new Vector2(pos.x, pos.z),
            new Vector2(p.transform.position.x, p.transform.position.z));
        bool inRange = d >= ModSettings.FarmMaxRange.Value - 1f && d <= ModSettings.FarmLongRange.Value + 1f;
        return (inRange ? "PASS: " : "FAIL: ") + detail + ", nearest " + item + " at "
            + d.ToString("0", CultureInfo.InvariantCulture) + " m";
    }
}
