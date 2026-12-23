// TrollBedHeal.cs - D-085 (user: "when trolls are within 50m of bed, have their hp regen 50HP/s"): every ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Domain;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>
///     D-085 (user: "when trolls are within 50m of bed, have their hp regen 50HP/s"): every second, the local player's
///     own tamed trolls that this client runs and that stand within BedHealRange of that player's bed get
///     BedHealPerSecond HP (TamingRules.BedHeal, never above max).
/// </summary>
internal static class TrollBedHeal
{
    private const float LogPause = 10f;

    private const float TickSeconds = 1f;

    private static float _next;
    private static float _nextLog;

    // Within `range2` (squared, flat) of the bed or of any of the hubs.
    private static bool InRange(Vector3 at, Vector3 bed, bool hasBed, IList<HubInfo> hubs, float range2)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollBedHeal.InRange", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollBedHeal.InRange", RuleLog.StatusSeconds,
                $"TrollBedHeal.InRange(at={at}, bed={bed}, hasBed={hasBed}, hubs={hubs}, range2={range2})");
        }

        bool inRange =
            hasBed && HomeRules.InHealRange(at.x - bed.x, at.z - bed.z, range2); // D-171: the rule is game-free
        if (!inRange)
        {
            inRange = hubs != null ? AnyHub(at, hubs, range2) : !hasBed && range2 < 0f;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollBedHeal.InRange:46", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollBedHeal.InRange:46", RuleLog.StatusSeconds, $"TrollBedHeal.InRange: returns {inRange}");
        }

        return inRange;
    }

    // True when the troll is in heal range of one of the hubs.
    private static bool AnyHub(Vector3 at, IList<HubInfo> hubs, float range2)
    {
        bool any = false;
        foreach (HubInfo h in hubs)
        {
            if (HomeRules.InHealRange(at.x - h.Pos.x, at.z - h.Pos.z, range2))
            {
                any = true;
                break;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollBedHeal.AnyHub:67", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollBedHeal.AnyHub:67", RuleLog.StatusSeconds,
                $"TrollBedHeal.AnyHub: returns {any} - inputs (at={at}, range2={range2})");
        }

        return any;
    }

    /// Plugin.Update. Expected outcome: how many trolls were healed this second (-1 = nothing done this frame).
    internal static int Tick()
    {
        int result = -1;
        if (Time.time >= _next)
        {
            _next = Time.time + TickSeconds;
            Player p = Player.m_localPlayer;
            result = p == null || ModSettings.BedHealPerSecond.Value <= 0f ? 0 : HealAround(p);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollBedHeal.Tick:86", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollBedHeal.Tick:86", RuleLog.StatusSeconds,
                $"TrollBedHeal.Tick: returns {result} (tick {Environment.TickCount})");
        }

        return result;
    }

    // Heals the player's own trolls near the bed or a Troll Hub. Returns how many were healed.
    private static int HealAround(Player p)
    {
        PlayerProfile profile = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
        bool hasBed = profile != null && profile.HaveCustomSpawnPoint();
        Vector3 bed = hasBed ? profile.GetCustomSpawnPoint() : Vector3.zero;
        long me = p.GetPlayerID();
        List<HubInfo>
            hubs = ModSettings.HubsOn
                ? HubRegistry.Own(me)
                : null; // D-135: the same heal in the same range around each Troll Hub
        int healed = 0;
        if (hasBed || (hubs != null && hubs.Count > 0))
        {
            float range2 = ModSettings.BedHealRange.Value * ModSettings.BedHealRange.Value;
            foreach (Character c in Character.GetAllCharacters())
            {
                if (HealOne(c, me, bed, hasBed, hubs, range2))
                {
                    healed++;
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollBedHeal.HealAround:118", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollBedHeal.HealAround:118", RuleLog.StatusSeconds,
                $"TrollBedHeal.HealAround: returns {healed} - inputs (p={p})");
        }

        return healed;
    }

    // One own troll that this game owns and that stands in range: heals it. Returns true when it was healed.
    private static bool HealOne(Character c, long me, Vector3 bed, bool hasBed, List<HubInfo> hubs, float range2)
    {
        bool healed = false;
        bool own = c != null && !c.IsDead() && TamedTrollStats.IsTamedTroll(c) && TrollTaming.Owner(c) == me;
        ZNetView view = own ? c.GetComponent<ZNetView>() : null;
        if (view != null && view.IsValid() && view.IsOwner() &&
            InRange(c.transform.position, bed, hasBed, hubs, range2))
        {
            float add = TamingRules.BedHeal(c.GetHealth(), c.GetMaxHealth(), ModSettings.BedHealPerSecond.Value,
                TickSeconds);
            if (add > 0f)
            {
                c.Heal(add, false);
                healed = true;
                if (Time.time >= _nextLog && ModLog.DebugOn)
                {
                    _nextLog = Time.time + LogPause;
                    ModLog.Verbose("TrollBedHeal: " + TrollOrders.Shown(c) + " +" + add.ToString("F0", CultureInfo.InvariantCulture) +
                                   " HP at the bed (" + c.GetHealth().ToString("F0", CultureInfo.InvariantCulture) + " / " +
                                   c.GetMaxHealth().ToString("F0", CultureInfo.InvariantCulture) + ")");
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollBedHeal.HealOne:150", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollBedHeal.HealOne:150", RuleLog.StatusSeconds,
                $"TrollBedHeal.HealOne: returns {healed} - inputs (c={c}, me={me})");
        }

        return healed;
    }
}
