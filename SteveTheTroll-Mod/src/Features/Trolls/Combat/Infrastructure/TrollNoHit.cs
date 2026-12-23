// TrollNoHit.cs - D-097 (user: "set no hit zone 15m from bed"): the local player's own tamed trolls ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     D-097 (user: "set no hit zone 15m from bed"): the local player's own tamed trolls never swing within NoHitRadius
///     of the player's bed (flat distance) - no farming, slams, rage or the game's own attacks there - and nothing
///     within that circle is picked as a farm source. D-214 (user 2026-11-10: "isn't he supposed to not attack within
///     15 m of the hub?"): the same circle around every Troll Hub (the bed alone was checked before - a troll farmed a
///     log 15 m from HUB 1). Wild trolls are not touched.
/// </summary>
internal static class TrollNoHit
{
    private static float _nextLog;
    private static int _blocked;

    private static readonly List<NoHitCircle> CircleBuffer = new();

    /// Lab only (D-214): stt.reset switches the hub circles off, because most lab tests put HUB 1 25 m in front of the
    /// player as a place to walk to, and their trees and trolls stand inside its 15 m circle. The test hub-no-hit-ring
    /// switches them on (stt.hubRing). The game never sets this.
    internal static bool HubRingsOffForTests { get; set; }

    /// The local player's bed (false when none is set).
    internal static bool Bed(out Vector3 bed)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.Bed", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit.Bed", RuleLog.StatusSeconds, $"TrollNoHit.Bed: entered (tick {Environment.TickCount})");
        }

        bed = Vector3.zero;
        PlayerProfile profile = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
        if (profile == null || !profile.HaveCustomSpawnPoint())
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.Bed:35", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollNoHit.Bed:35", RuleLog.StatusSeconds,
                    $"TrollNoHit.Bed: returns false (tick {Environment.TickCount})");
            }

            return false;
        }

        bed = profile.GetCustomSpawnPoint();
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.Bed:39", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit.Bed:39", RuleLog.StatusSeconds,
                $"TrollNoHit.Bed: returns true (tick {Environment.TickCount})");
        }

        return true;
    }

    /// D-214: the no-hit circles - the player's bed (NoHitRadius around it, when set) and every Troll Hub (NoHitRadius
    /// beyond its walls). Empty when the mod or the radius is off. The list is shared (rebuilt on every call): read it
    /// at once, copy it to keep it.
    internal static List<NoHitCircle> Circles()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.Circles", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit.Circles", RuleLog.StatusSeconds, $"TrollNoHit.Circles: entered (tick {Environment.TickCount})");
        }

        CircleBuffer.Clear();
        float ring = ModSettings.NoHitRadius.Value;
        if (!ModSettings.On || ring <= 0f)
        {
            List<NoHitCircle> circleBuffer = CircleBuffer;
            if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.Circles:57", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollNoHit.Circles:57", RuleLog.StatusSeconds, $"TrollNoHit.Circles: returns {circleBuffer}");
            }

            return circleBuffer;
        }

        Vector3 bed;
        if (Bed(out bed))
        {
            CircleBuffer.Add(new NoHitCircle(bed.x, bed.z, ring));
        }

        if (HubRingsOffForTests)
        {
            List<NoHitCircle> circlesResult = CircleBuffer;
            if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.Circles:68", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollNoHit.Circles:68", RuleLog.StatusSeconds, $"TrollNoHit.Circles: returns {circlesResult}");
            }

            return circlesResult;
        }

        float hubRadius = NoHitRules.HubCircleRadius(ring, HubData.OuterRadius);
        foreach (HubInfo hub in HubRegistry.All())
        {
            CircleBuffer.Add(new NoHitCircle(hub.Pos.x, hub.Pos.z, hubRadius));
        }

        List<NoHitCircle> circleBufferResult = CircleBuffer;
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.Circles:77", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit.Circles:77", RuleLog.StatusSeconds,
                $"TrollNoHit.Circles: returns {circleBufferResult}");
        }

        return circleBufferResult;
    }

    /// D-214: the position lies inside one of `circles` (see Circles).
    internal static bool InsideAny(IReadOnlyList<NoHitCircle> circles, Vector3 pos)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.InsideAny", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit.InsideAny", RuleLog.StatusSeconds, $"TrollNoHit.InsideAny(circles={circles}, pos={pos})");
        }

        bool insideAny = NoHitRules.InsideAny(circles, pos.x, pos.z);
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.InsideAny:84", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit.InsideAny:84", RuleLog.StatusSeconds, $"TrollNoHit.InsideAny: returns {insideAny}");
        }

        return insideAny;
    }

    /// Pure: inside the no-hit circle around the bed (flat, inclusive). Expected outcome: false for radius 0 (off).
    internal static bool Inside(Vector3 bed, Vector3 pos, float radius)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.Inside", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit.Inside", RuleLog.StatusSeconds, $"TrollNoHit.Inside(bed={bed}, pos={pos}, radius={radius})");
        }

        // D-171: the rule is game-free
        bool insideResult = NoHitRules.Inside(bed.x, bed.z, pos.x, pos.z, radius);
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.Inside:91", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit.Inside:91", RuleLog.StatusSeconds, $"TrollNoHit.Inside: returns {insideResult}");
        }

        return insideResult;
    }

    /// The position lies in one of the local player's no-hit circles (bed or any Troll Hub, D-214).
    internal static bool InZone(Vector3 pos)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.InZone", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit.InZone", RuleLog.StatusSeconds, $"TrollNoHit.InZone(pos={pos})");
        }

        bool insideAny = InsideAny(Circles(), pos);
        if (RuleLog.IsOn() && RuleLog.Due("TrollNoHit.InZone:98", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollNoHit.InZone:98", RuleLog.StatusSeconds, $"TrollNoHit.InZone: returns {insideAny}");
        }

        return insideAny;
    }

    // Harmony hook: src/Integrations/Harmony/TrollsCombatPatches.cs, TrollNoHit_NoSwing (MIGRATION_DECISIONS A5)
    internal static class NoSwing
    {
        private const float LogPause = 10f;

        internal static bool Prefix(Humanoid __instance, ref bool __result)
        {
            if (__instance == null || !__instance.IsTamed() || !TrollTaming.IsTroll(__instance))
            {
                if (RuleLog.IsOn() && RuleLog.Due("NoSwing.Prefix:108", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("NoSwing.Prefix:108", RuleLog.StatusSeconds,
                        $"NoSwing.Prefix: returns true - inputs (__instance={__instance}, " +
                        $"__result={__result})");
                }

                return true;
            }

            Player p = Player.m_localPlayer;
            if (p == null || TrollTaming.Owner(__instance) != p.GetPlayerID() || !InZone(__instance.transform.position))
            {
                if (RuleLog.IsOn() && RuleLog.Due("NoSwing.Prefix:114", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("NoSwing.Prefix:114", RuleLog.StatusSeconds,
                        $"NoSwing.Prefix: returns true - inputs (__instance={__instance}, " +
                        $"__result={__result})");
                }

                return true;
            }

            __result = false;
            _blocked++;
            if (Time.time >= _nextLog)
            {
                _nextLog = Time.time + LogPause;
                ModLog.Verbose("TrollNoHit: " + TrollTaming.Tag(__instance) + " is within " +
                               ModSettings.NoHitRadius.Value.ToString("0", CultureInfo.InvariantCulture) + " m of the bed or " +
                               ModSettings.NoHitRadius.Value.ToString("0", CultureInfo.InvariantCulture) + " m of a hub's walls - no swing (" +
                               _blocked +
                               " swing(s) stopped so far)");
            }

            if (RuleLog.IsOn() && RuleLog.Due("NoSwing.Prefix:127", RuleLog.StatusSeconds))
            {
                RuleLog.Every("NoSwing.Prefix:127", RuleLog.StatusSeconds,
                    $"NoSwing.Prefix: returns false - inputs (__instance={__instance}, " +
                    $"__result={__result})");
            }

            return false;
        }
    }
}
