// CliffTestHooks.cs - Item 5: hooks for the ledge walk over a cliff. Every hook calls the mod's real code ...

using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     Item 5: hooks for the ledge walk over a cliff. Every hook calls the mod's real code (TrollFarmer.StartTravel ->
///     TrollRecovery) on a real troll and the real terrain.
/// </summary>
internal static partial class CliffTestHooks
{
    private const float RunSteps = 3f;

    private const float AboveGround = 0.5f;
    private const float ShortRun = 3f;
    private const int Directions = 8;
    private const float ProbeStep = 1.2f;
    private const float LowRise = 4f;
    private const float WideRun = 12f;
    private const float NearRun = 6f;
    private const float TallRise = 15f;
    private const float WideGrid = 8f;
    private const float GentleSlope = 0.6f;
    private const float MountainWidth = 45f;
    private const float MountainHeight = 40f;
    private const float HighLowest = 9f;
    private const float SmallLowest = 2.5f;

    /// The hub stands this far BEYOND the cliff's far side: a full troll within 50 m of its hub (TrollDepot.MaxFromBed)
    /// counts as home and unloads without walking (run 143626: the 6 - 12 m cliffs were never crossed).
    private const float HubBeyond = 70f;

    private static Vector3 _bottom;
    private static Vector3 _top;
    private static Vector3 _goal;
    private static Vector3 _dir;

    /// The hub of the player at the far side of the cliff (a ZDO, like stt.addHub): the full troll walks home to it,
    /// which is a walk of the shared recovery with a hub goal. Expected outcome: how many hubs are known now.
    [TestHook("stt.addHubAtCliff")]
    private static int AddHubAtCliff()
    {
        Vector3 d = _goal + _dir * HubBeyond - Player.m_localPlayer.transform.position;
        ModLog.Info("CliffTestHooks: hub " + HubBeyond.ToString("F0", CultureInfo.InvariantCulture)
                                           + " m beyond the cliff's far side (cliff goal " +
                                           _goal.ToString("F0", CultureInfo.InvariantCulture) + ")");
        return HubReturnHooks.AddHub(1, d.x, d.z, "");
    }

    /// Looks for a cliff in the loaded terrain within `radius` m of the player: two points 6 - 12 m apart whose ground
    /// differs by 4 - 15 m, both on dry flat ground (the goal side too). Expected outcome: "bottom x,z | top x,z |
    /// height m" or "none".
    [TestHook("stt.findCliff")]
    private static string FindCliff(float radius)
    {
        return Search(radius,
            new CliffShape
            {
                MinRise = LowRise,
                MaxRise = TallRise,
                MinRun = NearRun,
                MaxRun = WideRun,
                FlatEnds = true,
                MinSlope = 0f,
                GridStep = LowRise
            });
    }

    /// Like stt.findCliff for a KIND of cliff: "small" (2.5 - 4 m step), "medium" (4 - 15 m), "high" (9 - 15 m, steep),
    /// "mountain" (15 - 40 m rise over 15 - 45 m, a slope of at least 0.6, no flat ends). Expected outcome: "bottom x,z
    /// | top x,z | height m" or "none ..." (the loaded terrain has no such cliff).
    [TestHook("stt.findCliffKind")]
    private static string FindCliffKind(float radius, string kind)
    {
        switch (kind)
        {
            case "small":
                return Search(radius,
                    new CliffShape
                    {
                        MinRise = SmallLowest,
                        MaxRise = LowRise,
                        MinRun = ShortRun,
                        MaxRun = NearRun,
                        FlatEnds = true,
                        MinSlope = 0f,
                        GridStep = LowRise
                    });
            case "high":
                return Search(radius,
                    new CliffShape
                    {
                        MinRise = HighLowest,
                        MaxRise = TallRise,
                        MinRun = NearRun,
                        MaxRun = WideRun,
                        FlatEnds = true,
                        MinSlope = 0f,
                        GridStep = LowRise
                    });
            case "mountain":
                return Search(radius,
                    new CliffShape
                    {
                        MinRise = TallRise,
                        MaxRise = MountainHeight,
                        MinRun = TallRise,
                        MaxRun = MountainWidth,
                        FlatEnds = false,
                        MinSlope = GentleSlope,
                        GridStep = WideGrid
                    });
            default:
                return Search(radius,
                    new CliffShape
                    {
                        MinRise = LowRise,
                        MaxRise = TallRise,
                        MinRun = NearRun,
                        MaxRun = WideRun,
                        FlatEnds = true,
                        MinSlope = 0f,
                        GridStep = LowRise
                    });
        }
    }

    /// The troll followed by stt.followTroll walks its next walk over the LEDGE WALK at once
    /// (TrollRecovery.TestForceLedge), so the walk itself is tested on any cliff. Expected outcome: true when it has a
    /// recovery to force.
    [TestHook("stt.forceLedge")]
    private static bool ForceLedge()
    {
        ZDO z = TestHooks.FollowedZdo();
        if (z == null)
        {
            ModLog.Info(
                "TestHooks: forceLedge refused - no followed troll ZDO (stt.followTroll was not called or the troll " +
                "is gone)");
            return false;
        }

        ZNetView view = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(z) : null;
        if (view == null || !view.IsValid())
        {
            ModLog.Info("TestHooks: forceLedge refused - the followed troll " + z.m_uid +
                        " has no loaded instance (owner " + z.GetOwner() + ", here " + z.IsOwner() + ")");
            return false;
        }

        var rec = TrollRecovery
            .Of(view); // the same way the production walks get their recovery (TrollRecovery.Of creates it)
        rec.TestForceLedge();
        ModLog.Info("TestHooks: forceLedge armed for " + z.m_uid + " (owner here " + z.IsOwner() +
                    ") - the walk starts with the next Tick of the troll's walk; started so far: " +
                    TrollRecovery.LedgeStats());
        return true;
    }

    /// Have at least `min` ledge walks STARTED this session (reset by stt.resetLedgeStats)? Expected outcome: true once
    /// they have.
    [TestHook("stt.ledgeStarted")]
    private static bool LedgeStartedAtLeast(int min)
    {
        return TrollRecovery.LedgeStarted >= min;
    }

    /// Have at least `min` ledge walks arrived at their goal this session? Expected outcome: true once they have.
    [TestHook("stt.ledgeArrived")]
    private static bool LedgeArrivedAtLeast(int min)
    {
        return TrollRecovery.LedgeArrived >= min;
    }

    /// The ledge walk counters as text (diagnosis), e.g. "started 1, arrived 1, stalled 0, timed out 0". Expected
    /// outcome: the line.
    [TestHook("stt.ledgeStats")]
    private static string LedgeStatsText()
    {
        return TrollRecovery.LedgeStats();
    }

    /// Zeroes the ledge walk counters (a test starts with no walks counted). Expected outcome: true.
    [TestHook("stt.resetLedgeStats")]
    private static bool ResetLedgeStats()
    {
        TrollRecovery.LedgeStarted = TrollRecovery.LedgeArrived =
            TrollRecovery.LedgeStalledEnds = TrollRecovery.LedgeTimeouts = 0;
        return true;
    }

    // No built piece, rock or trunk at chest height along the line (the ledge walk refuses those steps, so such a cliff
    // cannot prove anything).
    private static bool ChestClear(ZoneSystem zs, Vector3 a, Vector3 b)
    {
        int mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "vehicle");
        float len = Vector3.Distance(a, b);
        for (float t = 0f; t <= len; t += ProbeStep)
        {
            var q = Vector3.Lerp(a, b, len > 0f ? t / len : 0f);
            if (Physics.CheckSphere(new Vector3(q.x, zs.GetGroundHeight(q) + ProbeStep, q.z), 1f, mask))
            {
                return false;
            }
        }

        return true;
    }

    private static string Search(float radius, CliffShape shape)
    {
        ZoneSystem zs = ZoneSystem.instance;
        Player p = Player.m_localPlayer;
        string found = zs == null || p == null
            ? "none (no world)"
            : ScanAround(zs, p.transform.position, radius, shape) ?? "none within "
            + radius.ToString("F0", CultureInfo.InvariantCulture) + " m";
        return found;
    }

    /// The grid of start points around `c`; the first one with a fitting cliff gives the text, null = none.
    private static string ScanAround(ZoneSystem zs, Vector3 c, float radius, CliffShape shape)
    {
        string found = null;
        for (float x = -radius; found == null && x <= radius; x += shape.GridStep)
        {
            for (float z = -radius; found == null && z <= radius; z += shape.GridStep)
            {
                found = ScanFrom(zs, c + new Vector3(x, 0f, z), shape);
            }
        }

        return found;
    }

    /// A start point on dry land in a loaded zone: the 8 directions are tried. Null = no cliff from here.
    private static string ScanFrom(ZoneSystem zs, Vector3 a, CliffShape shape)
    {
        string found = null;
        if (zs.IsZoneLoaded(ZoneSystem.GetZone(a)) && zs.GetGroundHeight(a) >= zs.m_waterLevel + 1f)
        {
            for (int k = 0; found == null && k < Directions; k++)
            {
                float ang = k * 45f * Mathf.Deg2Rad;
                found = ScanDirection(zs, a, new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)), shape);
            }
        }

        return found;
    }

    private static string ScanDirection(ZoneSystem zs, Vector3 a, Vector3 dir, CliffShape shape)
    {
        string found = null;
        for (float m = shape.MinRun;
             found == null && m <= shape.MaxRun;
             m += Mathf.Max(ShortRun, (shape.MaxRun - shape.MinRun) / RunSteps))
        {
            found = TryRun(zs, a, dir, m, shape);
        }

        return found;
    }

    /// The end point `m` metres along `dir`: if rise, slope, ends and the chest spot fit, the cliff is kept and
    /// described.
    private static string TryRun(ZoneSystem zs, Vector3 a, Vector3 dir, float m, CliffShape shape)
    {
        Vector3 b = a + dir * m;
        string found = null;
        if (zs.IsZoneLoaded(ZoneSystem.GetZone(b)) && Fits(zs, a, b, dir, m, shape) && ChestClear(zs, a, b))
        {
            float ha = zs.GetGroundHeight(a);
            float hb = zs.GetGroundHeight(b);
            float rise = hb - ha;
            bool upHill = rise > 0f;
            _bottom = new Vector3(upHill ? a.x : b.x, upHill ? ha : hb, upHill ? a.z : b.z);
            _top = new Vector3(upHill ? b.x : a.x, upHill ? hb : ha, upHill ? b.z : a.z);
            found = Describe(rise);
        }

        return found;
    }

    private static bool Fits(ZoneSystem zs, Vector3 a, Vector3 b, Vector3 dir, float m, CliffShape shape)
    {
        float ha = zs.GetGroundHeight(a);
        float hb = zs.GetGroundHeight(b);
        float rise = Mathf.Abs(hb - ha);
        bool steepEnough = rise >= shape.MinRise && rise <= shape.MaxRise && rise / m >= shape.MinSlope;
        bool endsFlat = !shape.FlatEnds || (Mathf.Abs(zs.GetGroundHeight(b + dir * 2f) - hb) <= 1.5f &&
                                            Mathf.Abs(zs.GetGroundHeight(a - dir * 2f) - ha) <= 1.5f);
        return steepEnough && hb >= zs.m_waterLevel + 1f && endsFlat;
    }

    private static string Describe(float rise)
    {
        return _bottom.x.ToString("F0", CultureInfo.InvariantCulture) + "," +
               _bottom.z.ToString("F0", CultureInfo.InvariantCulture) + " | " +
               _top.x.ToString("F0", CultureInfo.InvariantCulture) + "," +
               _top.z.ToString("F0", CultureInfo.InvariantCulture) + " | " +
               Mathf.Abs(rise).ToString("F1", CultureInfo.InvariantCulture) + " m";
    }

    /// The player teleports to a spot 8 m before the cliff stt.findCliff found (the game's own TeleportTo: the zones
    /// around the cliff load, so a troll spawned there stays). Expected outcome: the place as text.
    [TestHook("stt.teleportToCliff")]
    private static string TeleportToCliff(bool up)
    {
        Player p = Player.m_localPlayer;
        Vector3 from = up ? _bottom : _top;
        Vector3 to = up ? _top : _bottom;
        Vector3 dir = to - from;
        dir.y = 0f;
        Vector3 at = from - dir.normalized * 8f;
        at.y = ZoneSystem.instance.GetGroundHeight(at) + 1f;
        p.TeleportTo(at, p.transform.rotation, true);
        return at.ToString("F0", CultureInfo.InvariantCulture);
    }

    /// A tamed troll at the foot (`up` = true: it must climb) or on the top (it must go down) of the cliff
    /// stt.findCliff found. Expected outcome: the troll.
    [TestHook("stt.spawnAtCliff")]
    private static GameObject SpawnAtCliff(bool up)
    {
        Vector3 from = up ? _bottom : _top;
        _goal = up ? _top : _bottom;
        Vector3 dir = _goal - from;
        dir.y = 0f;
        _dir = dir.normalized;
        Vector3 at = from - dir.normalized * 1.5f;
        at.y = ZoneSystem.instance.GetGroundHeight(at) + AboveGround;
        return SpawnTestHooks.SpawnTrollAt(at);
    }

    /// Flat metres from the followed troll (stt.followTroll, by ZDO) to the far side of the cliff. Expected outcome:
    /// the distance (-1 = no followed troll).
    [TestHook("stt.cliffDistance")]
    private static int CliffDistance()
    {
        ZDO z = TestHooks.FollowedZdo();
        if (z == null)
        {
            return -1;
        }

        Vector3 d = z.GetPosition() - _goal;
        d.y = 0f;
        return Mathf.RoundToInt(d.magnitude);
    }

    private record struct CliffShape
    {
        internal float MinRise { get; set; }
        internal float MaxRise { get; set; }
        internal float MinRun { get; set; }
        internal float MaxRun { get; set; }
        internal bool FlatEnds { get; set; }
        internal float MinSlope { get; set; }
        internal float GridStep { get; set; }
    }
}
