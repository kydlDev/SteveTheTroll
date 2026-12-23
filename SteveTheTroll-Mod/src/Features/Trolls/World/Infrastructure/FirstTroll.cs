// FirstTroll.cs - D-237 (user 2026-12-11): a player with no tamed troll gets one WILD troll 50 m in ...

using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Domain;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Trolls.World.Infrastructure;

/// <summary>
///     D-237 (user 2026-12-11): a player with no tamed troll gets one WILD troll 50 m in front of them as soon as they
///     cross 200 m from their bed (no slippers needed). Once per crossing: the rule re-arms when the player is back
///     inside the circle (FirstTrollRules.Step). Ticked once a second from Plugin.Update (rule 38: cheap, throttled).
///     Only the local player's own bed is known, so every client does its own.
/// </summary>
internal static class FirstTroll
{
    private const float AboveGround = 0.5f;

    private const float TickSeconds = 1f;
    private const string Prefab = "Troll";

    private static float _next;
    private static bool _armed = true;

    /// <summary>
    ///     Expected outcome: one wild troll appears ahead of the player when the rule fires; nothing otherwise.
    /// </summary>
    internal static bool Tick()
    {
        if (RuleLog.Due("FirstTroll.Tick", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FirstTroll.Tick", RuleLog.StatusSeconds,
                $"FirstTroll.Tick: entered (tick {Environment.TickCount})");
        }

        // Called every frame from Plugin.Update: the not-due path logs only through the 2 s throttle (rule 38).
        bool due = Time.time >= _next;
        bool spawned = false;
        if (due)
        {
            _next = Time.time + TickSeconds;
            spawned = Attempt();
        }

        if (RuleLog.IsOn() && (due || ModLog.IsDue("FirstTroll.Tick:wait", RuleLog.StatusSeconds)))
        {
            // Every records the time of the line; IsDue alone never does, so Verbose here wrote one line per frame
            ModLog.Every("FirstTroll.Tick:wait", RuleLog.StatusSeconds,
                $"FirstTroll.Tick: returns {spawned} - due {due}, next check in {_next - Time.time} s");
        }

        return spawned;
    }

    // One check: spawns the first wild troll ahead of the player when the rules say so. Expected outcome: true when a
    // troll spawned.
    private static bool Attempt()
    {
        Player p = Player.m_localPlayer;
        bool spawned = false;
        float bedDistance = -1f;
        if (p != null && !p.IsDead() && ZNetScene.instance != null && ZoneSystem.instance != null)
        {
            bedDistance = BedDistance(p);

            bool fire = FirstTrollRules.Step(_armed, TrollRegistry.LivingCount(), bedDistance,
                FirstTrollRules.BedRadius, out _armed);
            if (fire)
            {
                spawned = SpawnAhead(p);
                if (!spawned)
                {
                    _armed = true; // no usable spot yet (water, zone not loaded): try again next second
                }

                ModLog.Verbose("FirstTroll: " + (spawned ? "wild troll spawned" : "no usable spot ahead, will retry") +
                               " at " + bedDistance.ToString("0", CultureInfo.InvariantCulture) + " m from the bed");
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"FirstTroll.Attempt: returns {spawned} - player {p}, bed {bedDistance} m, armed {_armed}");
        }

        return spawned;
    }

    /// Metres to the player's own bed over the ground, -1 without one.
    private static float BedDistance(Player p)
    {
        PlayerProfile profile = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
        float metres = -1f;
        if (profile != null && profile.HaveCustomSpawnPoint())
        {
            Vector3 flat = p.transform.position - profile.GetCustomSpawnPoint();
            flat.y = 0f;
            metres = flat.magnitude;
        }

        return RuleLog.Decision("FirstTroll.BedDistance", metres);
    }

    private static bool SpawnAhead(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"FirstTroll.SpawnAhead(p={p})");
        }

        GameObject prefab = ZNetScene.instance.GetPrefab(Prefab);
        if (prefab == null)
        {
            ModLog.Warn("FirstTroll: the '" + Prefab + "' prefab is not known - no first troll");
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"FirstTroll.SpawnAhead: returns false - no prefab {prefab}");
            }

            return false;
        }

        Vector3 pos = p.transform.position;
        Vector3 fwd = p.transform.forward;
        foreach (float turn in FirstTrollRules.HeadingTurns)
        {
            FirstTrollRules.AheadPoint(new AheadStart(pos.x, pos.z, fwd.x, fwd.z), FirstTrollRules.Ahead, turn,
                out float x,
                out float z);
            var spot = new Vector3(x, 0f, z);
            if (!ZoneSystem.instance.IsZoneLoaded(spot) || !ZoneSystem.instance.GetSolidHeight(spot, out float h) ||
                h <= ZoneSystem.instance.m_waterLevel)
            {
                continue;
            }

            spot.y = h + AboveGround;
            var face = Quaternion.LookRotation(new Vector3(pos.x - x, 0f, pos.z - z));
            Object.Instantiate(prefab, spot, face);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"FirstTroll.SpawnAhead: returns true - troll at {spot} (turn {turn} degrees)");
            }

            return true;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"FirstTroll.SpawnAhead: returns false - no usable spot ahead of {pos}");
        }

        return false;
    }
}
