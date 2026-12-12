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
        bool active = h != 0 && OwnerHas(owner, h);
        if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.SetActiveFor:41", 2d))
        {
            ModLog.Every("HubSpeed.SetActiveFor:0", 2d,
                $"HubSpeed.SetActiveFor: returns {active} (line 41) - inputs (owner={owner}, hash={h})");
        }

        return active;
    }

    // Whether the player with this id wears the set bonus (status effect hash h).
    private static bool OwnerHas(long owner, int h)
    {
        bool has = false;
        foreach (Player p in Player.GetAllPlayers())
        {
            if (p != null && p.GetPlayerID() == owner)
            {
                has = p.GetSEMan() != null && p.GetSEMan().HaveStatusEffect(h);
                break;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.OwnerHas:62", 2d))
        {
            ModLog.Every("HubSpeed.OwnerHas:62", 2d,
                $"HubSpeed.OwnerHas: returns {has} (line 62) - inputs (owner={owner})");
        }

        return has;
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
            if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Nearest:95", 2d))
            {
                ModLog.Every("HubSpeed.Nearest:95", 2d, $"HubSpeed.Nearest: returns {nearestResult} (line 95)");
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
                if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Factor:117", 2d))
                {
                    ModLog.Every("HubSpeed.Factor:117", 2d, $"HubSpeed.Factor: returns {factorResult} (line 117)");
                }

                return factorResult;
            }
        }

        long owner = TrollTaming.Owner(c);
        if (owner == 0L || !SetActiveFor(owner))
        {
            {
                float tamedResult = tamed;
                if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Factor:131", 2d))
                {
                    ModLog.Every("HubSpeed.Factor:131", 2d, $"HubSpeed.Factor: returns {tamedResult} (line 131)");
                }

                return tamedResult;
            }
        }

        {
            float speedFactor = HubRules.SpeedFactor(tamed, true, true, Nearest(c));
            if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Factor:142", 2d))
            {
                ModLog.Every("HubSpeed.Factor:142", 2d, $"HubSpeed.Factor: returns {speedFactor} (line 142)");
            }

            return speedFactor;
        }
    }

    /// Plugin.Update (every 5 s): tells the player once in a while when own trolls work at half speed for lack of a
    /// hub.
    internal static int Tick()
    {
        Notify.TickTimed();
        Player p = Player.m_localPlayer;
        int slow = 0;
        if (Time.time >= _nextTick && ModSettings.HubsOn)
        {
            _nextTick = Time.time + 2f;
            if (p != null)
            {
                slow = CountSlow(p.GetPlayerID());
                Warn(slow);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Tick:168", 2d))
        {
            ModLog.Every("HubSpeed.Tick:168", 2d,
                $"HubSpeed.Tick: returns {slow} (line 168) (tick {Environment.TickCount})");
        }

        return slow;
    }

    // How many tamed trolls of this owner work at the reduced speed (no hub in reach).
    private static int CountSlow(long me)
    {
        int slow = 0;
        foreach (Character c in Character.GetAllCharacters())
        {
            bool own = c != null && !c.IsDead() && c.IsTamed() && TrollTaming.IsTroll(c) && TrollTaming.Owner(c) == me;
            if (own && Factor(c, ModSettings.TamedSpeedFactor.Value) < ModSettings.TamedSpeedFactor.Value - 0.001f)
            {
                slow++;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.CountSlow:189", 2d))
        {
            ModLog.Every("HubSpeed.CountSlow:189", 2d,
                $"HubSpeed.CountSlow: returns {slow} (line 189) - inputs (me={me})");
        }

        return slow;
    }

    // Tells the player at most every 30 s that `slow` own trolls work at half speed; resets the timer at none.
    private static void Warn(int slow)
    {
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

        if (RuleLog.IsOn() && ModLog.IsDue("HubSpeed.Warn:0", 2d))
        {
            ModLog.Every("HubSpeed.Warn:0", 2d, $"HubSpeed.Warn: slow {slow}");
        }
    }

    private sealed class Seen
    {
        public float At, NearestM;
    }
}
