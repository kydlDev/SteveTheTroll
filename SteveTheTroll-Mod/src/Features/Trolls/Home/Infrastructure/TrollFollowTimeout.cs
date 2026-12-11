using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>
///     D-239 (user 2026-12-11): a troll that follows the player for FollowSeconds without another command loses the
///     follow and goes back to its routine (guard / farm). The clock starts when the follow is first seen and restarts
///     on every command to that troll (<see cref="Touch" />).
/// </summary>
internal static class TrollFollowTimeout
{
    private static readonly Dictionary<int, float> Since = new();
    private static float _next;

    /// <summary>A command to this troll: the follow clock starts again.</summary>
    internal static void Touch(Character c)
    {
        if (RuleLog.Due("TrollFollowTimeout.Touch", 2d))
        {
            RuleLog.Verbose($"TrollFollowTimeout.Touch(c={c})");
        }

        if (c != null)
        {
            Since[c.GetInstanceID()] = Time.time;
        }
    }

    /// <summary>Plugin.Update, once a second. Expected outcome: how many follow orders ended this time.</summary>
    internal static int Tick()
    {
        if (Time.time < _next || !ModSettings.On)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFollowTimeout.Tick:47", 2d))
            {
                ModLog.Every("TrollFollowTimeout.Tick:47", 2d,
                    $"TrollFollowTimeout.Tick: returns 0 (line 47) - not due yet or the mod is off (now {Time.time}, " +
                    $"next {_next})");
            }

            return 0;
        }

        _next = Time.time + 1f;
        float timeout = ModSettings.FollowSeconds.Value;
        int ended = 0;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c == null || c.IsDead() || !c.IsTamed() || !TrollTaming.IsTroll(c))
            {
                continue;
            }

            ZNetView view = c.GetComponent<ZNetView>();
            MonsterAI ai = c.GetComponent<MonsterAI>();
            if (view == null || !view.IsValid() || !view.IsOwner() || ai == null)
            {
                continue;
            }

            int id = c.GetInstanceID();
            if (TrollRage.IsRaging(c))
            {
                Since[id] = Time.time; // D-240: the clock waits while the troll rages
                continue;
            }

            if (ai.GetFollowTarget() == null)
            {
                Since.Remove(id);
                continue;
            }

            if (!Since.TryGetValue(id, out float start))
            {
                Since[id] = Time.time;
                continue;
            }

            if (!FollowTimeoutRules.Expired(Time.time - start, timeout))
            {
                continue;
            }

            Since.Remove(id);
            TrollTaming.StopFollow(ai);
            ended++;
            ModLog.Info("TrollFollowTimeout: " + TrollTaming.Tag(c) + " followed for " +
                        (Time.time - start).ToString("F0") + " s without another command - follow ended, back to " +
                        "its routine (timeout " + timeout.ToString("F0") + " s)");
        }

        ModLog.Every("TrollFollowTimeout.Tick:end", 10d, "TrollFollowTimeout.Tick: returns " + ended);
        return ended;
    }
}
