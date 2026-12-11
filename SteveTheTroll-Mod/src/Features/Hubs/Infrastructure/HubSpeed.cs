using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using UnityEngine;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     D-135 (user 2026-10-30): with Troll Hubs on and the set bonus active, a tamed troll with no hub within 2250 m
///     works at half its usual tamed speed (the player is told), and inside a hub's 500 m circle it is 50 % faster than
///     vanilla instead of 25 %. The
///     numbers are HubRules.SpeedFactor;
///     this reads the world. The distance to the nearest hub is looked up once a second per troll.
/// </summary>
internal static class HubSpeed
{
    private static readonly Dictionary<int, Seen> Cache = new();
    private static float _nextNotice, _nextTick;

    private static bool SetActiveFor(long owner)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.SetActiveFor", 2d))
        {
            ModLog.Every("HubSpeed.SetActiveFor", 2d, $"HubSpeed.SetActiveFor(owner={owner})");
        }

        int h = CostumeItems.SetEffectHash;
        if (h == 0)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.SetActiveFor:31", 2d))
                {
                    ModLog.Every("HubSpeed.SetActiveFor:31", 2d,
                        $"HubSpeed.SetActiveFor: returns false (line 31) - inputs (owner={owner})");
                }

                return false;
            }
        }

        foreach (Player p in Player.GetAllPlayers())
        {
            if (p != null && p.GetPlayerID() == owner)
            {
                {
                    bool sEMan = p.GetSEMan() != null && p.GetSEMan().HaveStatusEffect(h);
                    if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.SetActiveFor:38", 2d))
                    {
                        ModLog.Every("HubSpeed.SetActiveFor:38", 2d,
                            $"HubSpeed.SetActiveFor: returns {sEMan} (line 38)");
                    }

                    return sEMan;
                }
            }
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.SetActiveFor:42", 2d))
            {
                ModLog.Every("HubSpeed.SetActiveFor:42", 2d,
                    $"HubSpeed.SetActiveFor: returns false (line 42) - inputs (owner={owner})");
            }

            return false;
        }
    }

    /// Flat metres from the troll to the nearest hub of its owner (-1 = none), refreshed once a second.
    internal static float Nearest(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Nearest", 2d))
        {
            ModLog.Every("HubSpeed.Nearest", 2d, $"HubSpeed.Nearest(c={c})");
        }

        int id = c.GetInstanceID();
        Seen s;
        if (!Cache.TryGetValue(id, out s))
        {
            s = new Seen { At = -10f, NearestM = -1f };
            Cache[id] = s;
        }

        if (Time.time - s.At >= 1f)
        {
            s.At = Time.time;
            float d;
            HubRegistry.Nearest(TrollTaming.Owner(c), c.transform.position, out d);
            s.NearestM = d;
        }

        {
            float nearestResult = s.NearestM;
            if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Nearest:65", 2d))
            {
                ModLog.Every("HubSpeed.Nearest:65", 2d, $"HubSpeed.Nearest: returns {nearestResult} (line 65)");
            }

            return nearestResult;
        }
    }

    /// The movement / animation factor of a tamed troll. Expected outcome: `tamed` unless hubs are on, the owner has
    /// the set bonus and the troll is inside a hub circle (1.5) or has no hub within 2250 m (half).
    internal static float Factor(Character c, float tamed)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Factor", 2d))
        {
            ModLog.Every("HubSpeed.Factor", 2d, $"HubSpeed.Factor(c={c}, tamed={tamed})");
        }

        if (c == null || !ModSettings.HubsOn)
        {
            {
                float factorResult = tamed;
                if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Factor:75", 2d))
                {
                    ModLog.Every("HubSpeed.Factor:75", 2d, $"HubSpeed.Factor: returns {factorResult} (line 75)");
                }

                return factorResult;
            }
        }

        long owner = TrollTaming.Owner(c);
        if (owner == 0L || !SetActiveFor(owner))
        {
            {
                float tamedResult = tamed;
                if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Factor:81", 2d))
                {
                    ModLog.Every("HubSpeed.Factor:81", 2d, $"HubSpeed.Factor: returns {tamedResult} (line 81)");
                }

                return tamedResult;
            }
        }

        {
            float speedFactor = HubRules.SpeedFactor(tamed, true, true, Nearest(c));
            if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Factor:84", 2d))
            {
                ModLog.Every("HubSpeed.Factor:84", 2d, $"HubSpeed.Factor: returns {speedFactor} (line 84)");
            }

            return speedFactor;
        }
    }

    /// Plugin.Update (every 5 s): tells the player once in a while when own trolls work at half speed for lack of a
    /// hub.
    internal static int Tick()
    {
        Notify.TickTimed();
        if (Time.time < _nextTick || !ModSettings.HubsOn)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Tick:93", 2d))
                {
                    ModLog.Every("HubSpeed.Tick:93", 2d,
                        $"HubSpeed.Tick: returns 0 (line 93) (tick {Environment.TickCount})");
                }

                return 0;
            }
        }

        _nextTick = Time.time + 2f;
        Player p = Player.m_localPlayer;
        if (p == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Tick:100", 2d))
                {
                    ModLog.Every("HubSpeed.Tick:100", 2d,
                        $"HubSpeed.Tick: returns 0 (line 100) (tick {Environment.TickCount})");
                }

                return 0;
            }
        }

        long me = p.GetPlayerID();
        int slow = 0;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c == null || c.IsDead() || !c.IsTamed() || !TrollTaming.IsTroll(c) || TrollTaming.Owner(c) != me)
            {
                continue;
            }

            if (Factor(c, ModSettings.TamedSpeedFactor.Value) < ModSettings.TamedSpeedFactor.Value - 0.001f)
            {
                slow++;
            }
        }

        if (slow > 0 && Time.time >= _nextNotice)
        {
            _nextNotice = Time.time + 30f;
            Notify.Timed(Loc.T("stevethetroll_hub_msg_half", HubRules.FarRadius.ToString("0")), Notify.Kind.Bad, 5f);
            ModLog.Info("HubSpeed: " + slow + " own troll(s) work at half speed - no Troll Hub within " +
                        HubRules.FarRadius + " m");
        }

        if (slow == 0)
        {
            _nextNotice = 0f;
        }

        {
            int tickResult = slow;
            if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Tick:131", 2d))
            {
                ModLog.Every("HubSpeed.Tick:131", 2d, $"HubSpeed.Tick: returns {tickResult} (line 131)");
            }

            return tickResult;
        }
    }

    private sealed class Seen
    {
        public float At, NearestM;
    }
}
