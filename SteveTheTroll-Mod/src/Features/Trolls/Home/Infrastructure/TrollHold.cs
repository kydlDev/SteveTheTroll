using System.Collections.Generic;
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
    private const float HoldGraceSeconds = 3f;
    private static float _nextLog;
    private static readonly Dictionary<int, float> LastLook = new();

    /// D-176 (diagnostics): why a troll is or is not held right now - the player's distance, when it last looked at the
    /// troll, and HomeRules' answer. Expected outcome: a short text.
    internal static string Describe(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Describe", 2d))
        {
            ModLog.Every("TrollHold.Describe", 2d, $"TrollHold.Describe(c={c})");
        }

        Player near = Player.m_localPlayer;
        if (near == null || c == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Describe:32", 2d))
                {
                    ModLog.Every("TrollHold.Describe:32", 2d,
                        $"TrollHold.Describe: returns \"no local player\" (line 32) - inputs (c={c})");
                }

                return "no local player";
            }
        }

        float range = ModSettings.HoldNearPlayerRange.Value;
        float dist = Vector3.Distance(near.transform.position, c.transform.position);
        float seen;
        bool looked = LastLook.TryGetValue(c.GetInstanceID(), out seen);
        bool holds = HomeRules.Holds(range, false, false, dist, looked, Time.time - seen, HoldGraceSeconds);
        return "hold " + (holds ? "ON" : "off") + " (player " + dist.ToString("F1") + " m away, range " +
               range.ToString("F1") + " m, looked " +
               (looked ? (Time.time - seen).ToString("F1") + " s ago" : "never") + ")";
    }

    /// T-214 B1: is the troll held right now (the local player within range looked at it a moment ago)? Same answer as
    /// Describe. Expected outcome: true while it stands still on purpose.
    internal static bool IsHolding(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.IsHolding", 2d))
        {
            ModLog.Every("TrollHold.IsHolding", 2d, $"TrollHold.IsHolding(c={c})");
        }

        Player near = Player.m_localPlayer;
        if (near == null || c == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.IsHolding:51", 2d))
                {
                    ModLog.Every("TrollHold.IsHolding:51", 2d,
                        $"TrollHold.IsHolding: returns false (line 51) - inputs (c={c})");
                }

                return false;
            }
        }

        float seen;
        bool looked = LastLook.TryGetValue(c.GetInstanceID(), out seen);
        {
            bool isHolding = HomeRules.Holds(ModSettings.HoldNearPlayerRange.Value, false, false,
                Vector3.Distance(near.transform.position, c.transform.position), looked, Time.time - seen,
                HoldGraceSeconds);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.IsHolding:56", 2d))
            {
                ModLog.Every("TrollHold.IsHolding:56", 2d, $"TrollHold.IsHolding: returns {isHolding} (line 56)");
            }

            return isHolding;
        }
    }

    /// Expected outcome: true = the troll stands still this AI step.
    internal static bool Holds(MonsterAI ai)
    {
        float range = ModSettings.HoldNearPlayerRange.Value;
        if (range <= 0f || ai.GetFollowTarget() != null || ai.GetTargetCreature() != null)
        {
            {
                bool holdsResult = range < 0f;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Holds:65", 2d))
                {
                    ModLog.Every("TrollHold.Holds:65", 2d, $"TrollHold.Holds: returns {holdsResult} (line 65)");
                }

                return holdsResult;
            }
        }

        Character c = ai.GetComponent<Character>();
        if (c == null || !c.IsTamed() || !TrollTaming.IsTroll(c))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Holds:71", 2d))
                {
                    ModLog.Every("TrollHold.Holds:71", 2d,
                        $"TrollHold.Holds: returns false (line 71) - inputs (ai={ai})");
                }

                return false;
            }
        }

        // D-077 (TEST-032: Spencer stood at the bed for minutes while the player was near): only while the local player
        // within range LOOKS at the troll or its backpack (hover), + HoldGraceSeconds after that - not just for
        // standing near it
        Player near = Player.m_localPlayer;
        if (near == null || Vector3.Distance(near.transform.position, c.transform.position) > range)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Holds:79", 2d))
                {
                    ModLog.Every("TrollHold.Holds:79", 2d,
                        $"TrollHold.Holds: returns false (line 79) - inputs (ai={ai})");
                }

                return false;
            }
        }

        GameObject hover = near.GetHoverObject();
        int id = c.GetInstanceID();
        if (LastLook.Count > 200)
        {
            LastLook.Clear(); // D-171 (P9 audit): entries of removed trolls were never dropped
        }

        if (hover != null && hover.transform.IsChildOf(c.transform))
        {
            LastLook[id] = Time.time;
        }

        float seen;
        bool looked = LastLook.TryGetValue(id, out seen);
        // D-171: the decision is game-free (range / follow / fight were checked above to skip the work; HomeRules
        // repeats them for the record)
        if (!HomeRules.Holds(range, false, false, Vector3.Distance(near.transform.position, c.transform.position),
                looked, Time.time - seen, HoldGraceSeconds))
        {
            {
                bool holdsValue = looked && !looked;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Holds:100", 2d))
                {
                    ModLog.Every("TrollHold.Holds:100", 2d, $"TrollHold.Holds: returns {holdsValue} (line 100)");
                }

                return holdsValue;
            }
        }

        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + 10f;
            ModLog.Verbose("TrollHold: " + TrollTaming.Tag(c) + " stands still - " + near.GetPlayerName() +
                           " looks at it, " +
                           Vector3.Distance(near.transform.position, c.transform.position).ToString("F1") + " m away");
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollHold.Holds:111", 2d))
            {
                ModLog.Every("TrollHold.Holds:111", 2d, $"TrollHold.Holds: returns true (line 111) - inputs (ai={ai})");
            }

            return true;
        }
    }
}
