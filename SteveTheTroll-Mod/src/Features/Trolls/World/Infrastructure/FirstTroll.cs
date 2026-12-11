using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.World.Infrastructure;

/// <summary>
///     D-237 (user 2026-12-11): a player with no tamed troll gets one WILD troll 50 m in front of them as soon as they cross 200 m from their bed
///     (no slippers needed). Once per crossing: the rule re-arms when the player is back inside the circle (FirstTrollRules.Step).
///     Ticked once a second from Plugin.Update (rule 38: cheap, throttled). Only the local player's own bed is known, so every client does its own.
/// </summary>
internal static class FirstTroll
{
    private const float TickSeconds = 1f;
    private const string Prefab = "Troll";

    private static float _next;
    private static bool _armed = true;

    /// <summary>Expected outcome: one wild troll appears ahead of the player when the rule fires; nothing otherwise.</summary>
    internal static bool Tick()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FirstTroll.Tick", 2d)) ModLog.Every("FirstTroll.Tick", 2d, $"FirstTroll.Tick: entered (tick {System.Environment.TickCount})");
        if (Time.time < _next)
        {
            return false;
        }

        _next = Time.time + TickSeconds;
        Player p = Player.m_localPlayer;
        PlayerProfile profile = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
        if (p == null || p.IsDead() || ZNetScene.instance == null || ZoneSystem.instance == null)
        {
            return false;
        }

        float bedDistance = -1f;
        if (profile != null && profile.HaveCustomSpawnPoint())
        {
            Vector3 flat = p.transform.position - profile.GetCustomSpawnPoint();
            flat.y = 0f;
            bedDistance = flat.magnitude;
        }

        bool fire = FirstTrollRules.Step(_armed, TrollRegistry.LivingCount(), bedDistance, FirstTrollRules.BedRadius, out _armed);
        if (!fire)
        {
            return false;
        }

        bool spawned = SpawnAhead(p);
        if (!spawned)
        {
            _armed = true; // no usable spot yet (water, zone not loaded): try again next second
        }

        ModLog.Verbose("FirstTroll: " + (spawned ? "wild troll spawned" : "no usable spot ahead, will retry") + " at " + bedDistance.ToString("0") + " m from the bed");
        return spawned;
    }

    private static bool SpawnAhead(Player p)
    {
        GameObject prefab = ZNetScene.instance.GetPrefab(Prefab);
        if (prefab == null)
        {
            ModLog.Warn("FirstTroll: the '" + Prefab + "' prefab is not known - no first troll");
            return false;
        }

        Vector3 pos = p.transform.position;
        Vector3 fwd = p.transform.forward;
        foreach (float turn in FirstTrollRules.HeadingTurns)
        {
            FirstTrollRules.AheadPoint(pos.x, pos.z, fwd.x, fwd.z, FirstTrollRules.Ahead, turn, out float x, out float z);
            var spot = new Vector3(x, 0f, z);
            if (!ZoneSystem.instance.IsZoneLoaded(spot) || !ZoneSystem.instance.GetSolidHeight(spot, out float h) || h <= ZoneSystem.instance.m_waterLevel)
            {
                continue;
            }

            spot.y = h + 0.5f;
            Quaternion face = Quaternion.LookRotation(new Vector3(pos.x - x, 0f, pos.z - z));
            Object.Instantiate(prefab, spot, face);
            return true;
        }

        return false;
    }
}
