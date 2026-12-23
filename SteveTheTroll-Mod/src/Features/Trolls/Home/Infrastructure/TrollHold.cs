// TrollHold.cs - D-063 (user: "hard to interact with the backpack, as the troll keeps moving"): a tamed ...

using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Home.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>
///     D-063 (user: "hard to interact with the backpack, as the troll keeps moving"): a tamed troll that is not told to
///     follow and not fighting stands still while the local player within HoldRange (4 m) looks at it or its backpack
///     (D-077; + 3 s) - farming / walking home pause and go on when the player looks away / steps away. Checked first
///     in the MonsterAI.UpdateAI prefix (TrollFarming.Steer).
/// </summary>
internal static class TrollHold
{
    private const float LogPause = 10f;
    private const int MostRemembered = 200;

    private const float HoldGraceSeconds = 3f;
    private static float _nextLog;
    private static readonly Dictionary<int, float> LastLook = new();

    /// D-176 (diagnostics): why a troll is or is not held right now - the player's distance, when it last looked at the
    /// troll, and HomeRules' answer. Expected outcome: a short text.
    internal static string Describe(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Describe", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollHold.Describe", RuleLog.StatusSeconds, $"TrollHold.Describe(c={c})");
        }

        Player near = Player.m_localPlayer;
        if (near == null || c == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Describe:42", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollHold.Describe:32", RuleLog.StatusSeconds,
                    $"TrollHold.Describe: returns \"no local player\" - inputs (c={c})");
            }

            return "no local player";
        }

        float range = ModSettings.HoldNearPlayerRange.Value;
        float dist = Vector3.Distance(near.transform.position, c.transform.position);
        float seen;
        bool looked = LastLook.TryGetValue(c.GetInstanceID(), out seen);
        bool holds = HomeRules.Holds(range, false, false, dist, true, 0f, HoldGraceSeconds);
        return "hold " + (holds ? "ON" : "off") + " (player " + dist.ToString("F1", CultureInfo.InvariantCulture) + " m away, range " +
               range.ToString("F1", CultureInfo.InvariantCulture) + " m, looked " +
               (looked ? (Time.time - seen).ToString("F1", CultureInfo.InvariantCulture) + " s ago" : "never") + ")";
    }

    /// T-214 B1: is the troll held right now (the local player within range looked at it a moment ago)? Same answer as
    /// Describe. Expected outcome: true while it stands still on purpose.
    internal static bool IsHolding(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.IsHolding", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollHold.IsHolding", RuleLog.StatusSeconds, $"TrollHold.IsHolding(c={c})");
        }

        Player near = Player.m_localPlayer;
        if (near == null || c == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.IsHolding:75", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollHold.IsHolding:51", RuleLog.StatusSeconds,
                    $"TrollHold.IsHolding: returns false - inputs (c={c})");
            }

            return false;
        }

        float seen;
        bool looked = LastLook.TryGetValue(c.GetInstanceID(), out seen);
        bool isHolding = HomeRules.Holds(ModSettings.HoldNearPlayerRange.Value, false, false,
            Vector3.Distance(near.transform.position, c.transform.position), true, 0f, HoldGraceSeconds);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.IsHolding:90", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollHold.IsHolding:90", RuleLog.StatusSeconds, $"TrollHold.IsHolding: returns {isHolding}");
        }

        return isHolding;
    }

    /// Expected outcome: true = the troll stands still this AI step.
    internal static bool Holds(MonsterAI ai)
    {
        float range = ModSettings.HoldNearPlayerRange.Value;
        bool holds;
        if (range <= 0f || ai.GetFollowTarget() != null || ai.GetTargetCreature() != null)
        {
            holds = range < 0f;
        }
        else
        {
            Character c = ai.GetComponent<Character>();
            holds = c != null && c.IsTamed() && TrollTaming.IsTroll(c) && Looks(c, range);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Holds:114", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollHold.Holds:114", RuleLog.StatusSeconds, $"TrollHold.Holds: returns {holds} - inputs (ai={ai})");
        }

        return holds;
    }

    // The local player is within range of the troll: D-077 (TEST-032: Spencer stood at the bed for minutes while the
    // player was near): only while the player LOOKS at the troll or its backpack (hover), + HoldGraceSeconds after that
    // - not just for standing near it. Expected outcome: true while the troll is held.
    private static bool Looks(Character c, float range)
    {
        bool holds = false;
        Player near = Player.m_localPlayer;
        if (near != null)
        {
            float dist = Vector3.Distance(near.transform.position, c.transform.position);
            if (dist <= range)
            {
                holds = Judge(c, near, range, dist);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Looks:138", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollHold.Looks:138", RuleLog.StatusSeconds,
                $"TrollHold.Looks: returns {holds} - inputs (c={c}, range={range})");
        }

        return holds;
    }

    // Notes that the player looks at the troll, and decides by HomeRules (game-free; range / follow / fight were
    // checked before to skip the work, HomeRules repeats them for the record). D-171 (P9 audit): entries of removed
    // trolls were never dropped.
    private static bool Judge(Character c, Player near, float range, float dist)
    {
        GameObject hover = near.GetHoverObject();
        int id = c.GetInstanceID();
        if (LastLook.Count > MostRemembered)
        {
            LastLook.Clear();
        }

        if (hover != null && hover.transform.IsChildOf(c.transform))
        {
            LastLook[id] = Time.time;
        }

        float seen;
        bool looked = LastLook.TryGetValue(id, out seen);
        // 2026-12-12 (user): any troll within the range pauses, looking at it is no longer needed
        bool holds = HomeRules.Holds(range, false, false, dist, true, 0f, HoldGraceSeconds);
        if (holds && Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogPause;
            ModLog.Verbose("TrollHold: " + TrollTaming.Tag(c) + " stands still - " + near.GetPlayerName() +
                           " is " + dist.ToString("F1", CultureInfo.InvariantCulture) + " m away");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Judge:173", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollHold.Judge:173", RuleLog.StatusSeconds,
                $"TrollHold.Judge: returns {holds} - inputs (c={c}, dist={dist})");
        }

        return holds;
    }
}
