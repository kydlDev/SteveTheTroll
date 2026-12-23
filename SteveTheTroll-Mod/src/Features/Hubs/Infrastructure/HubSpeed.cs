// HubSpeed.cs - D-135 (user 2026-10-30): with Troll Hubs on and the set bonus active, a tamed troll ...

using System.Collections.Generic;
using System.Globalization;
using System;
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
    private const float NoticeSeconds = 5f;
    private const float NoticePause = 30f;
    private const float SpeedTolerance = 0.001f;
    private const float CheckSeconds = 2f;
    private const float LongAgo = 10f;

    private static readonly Dictionary<int, Seen> Cache = new();
    private static float _nextNotice;
    private static float _nextTick;

    private static bool SetActiveFor(long owner)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.SetActiveFor", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubSpeed.SetActiveFor", RuleLog.StatusSeconds, $"HubSpeed.SetActiveFor(owner={owner})");
        }

        int h = CostumeItems.SetEffectHash;
        bool active = h != 0 && OwnerHas(owner, h);
        if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.SetActiveFor:41", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubSpeed.SetActiveFor:41", RuleLog.StatusSeconds,
                $"HubSpeed.SetActiveFor: returns {active} - inputs (owner={owner}, hash={h})");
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

        if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.OwnerHas:62", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubSpeed.OwnerHas:62", RuleLog.StatusSeconds,
                $"HubSpeed.OwnerHas: returns {has} - inputs (owner={owner})");
        }

        return has;
    }

    /// Flat metres from the troll to the nearest hub of its owner (-1 = none), refreshed once a second.
    internal static float Nearest(Character c)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.Nearest", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubSpeed.Nearest", RuleLog.StatusSeconds, $"HubSpeed.Nearest(c={c})");
        }

        int id = c.GetInstanceID();
        Seen s;
        if (!Cache.TryGetValue(id, out s))
        {
            s = new Seen { At = -LongAgo, NearestM = -1f };
            Cache[id] = s;
        }

        if (Time.time - s.At >= 1f)
        {
            s.At = Time.time;
            float d;
            HubRegistry.Nearest(TrollTaming.Owner(c), c.transform.position, out d);
            s.NearestM = d;
        }

        float nearestResult = s.NearestM;
        if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.Nearest:95", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubSpeed.Nearest:95", RuleLog.StatusSeconds, $"HubSpeed.Nearest: returns {nearestResult}");
        }

        return nearestResult;
    }

    /// The movement / animation factor of a tamed troll. Expected outcome: `tamed` unless hubs are on, the owner has
    /// the set bonus and the troll is inside a hub circle (1.5) or has no hub within 2250 m (half).
    internal static float Factor(Character c, float tamed)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.Factor", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubSpeed.Factor", RuleLog.StatusSeconds, $"HubSpeed.Factor(c={c}, tamed={tamed})");
        }

        if (c == null || !ModSettings.HubsOn)
        {
            float factorResult = tamed;
            if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.Factor:117", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubSpeed.Factor:117", RuleLog.StatusSeconds, $"HubSpeed.Factor: returns {factorResult}");
            }

            return factorResult;
        }

        long owner = TrollTaming.Owner(c);
        if (owner == 0L || !SetActiveFor(owner))
        {
            float tamedResult = tamed;
            if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.Factor:131", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubSpeed.Factor:131", RuleLog.StatusSeconds, $"HubSpeed.Factor: returns {tamedResult}");
            }

            return tamedResult;
        }

        float speedFactor = HubRules.SpeedFactor(tamed, true, true, Nearest(c));
        if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.Factor:142", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubSpeed.Factor:142", RuleLog.StatusSeconds, $"HubSpeed.Factor: returns {speedFactor}");
        }

        return speedFactor;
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
            _nextTick = Time.time + CheckSeconds;
            if (p != null)
            {
                slow = CountSlow(p.GetPlayerID());
                Warn(slow);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.Tick:168", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubSpeed.Tick:168", RuleLog.StatusSeconds,
                $"HubSpeed.Tick: returns {slow} (tick {Environment.TickCount})");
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
            if (own && Factor(c, ModSettings.TamedSpeedFactor.Value) < ModSettings.TamedSpeedFactor.Value - SpeedTolerance)
            {
                slow++;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.CountSlow:189", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubSpeed.CountSlow:189", RuleLog.StatusSeconds,
                $"HubSpeed.CountSlow: returns {slow} - inputs (me={me})");
        }

        return slow;
    }

    // Tells the player at most every 30 s that `slow` own trolls work at half speed; resets the timer at none.
    private static void Warn(int slow)
    {
        if (slow > 0 && Time.time >= _nextNotice)
        {
            _nextNotice = Time.time + NoticePause;
            Notify.Timed(Loc.T("stevethetroll_hub_msg_half", HubRules.FarRadius.ToString("0", CultureInfo.InvariantCulture)), Notify.Kind.Bad, NoticeSeconds);
            ModLog.Info("HubSpeed: " + slow + " own troll(s) work at half speed - no Troll Hub within " +
                        HubRules.FarRadius + " m");
        }

        if (slow == 0)
        {
            _nextNotice = 0f;
        }

        if (RuleLog.IsOn() && RuleLog.Due("HubSpeed.Warn:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubSpeed.Warn:0", RuleLog.StatusSeconds, $"HubSpeed.Warn: slow {slow}");
        }
    }

    private sealed class Seen
    {
        internal float At;
        internal float NearestM;
    }
}
