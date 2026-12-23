// TrollFollowTimeout.cs - D-239 (user 2026-12-11): a troll that follows the player for FollowSeconds without ...

using System.Collections.Generic;
using System.Globalization;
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
        if (RuleLog.Due("TrollFollowTimeout.Touch", RuleLog.StatusSeconds))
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
        int ended = 0;
        bool due = Time.time >= _next && ModSettings.On;
        if (due)
        {
            _next = Time.time + 1f;
            float timeout = ModSettings.FollowSeconds.Value;
            foreach (Character c in Character.GetAllCharacters())
            {
                if (Expire(c, timeout))
                {
                    ended++;
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollFollowTimeout.Tick:60", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFollowTimeout.Tick:60", RuleLog.StatusSeconds,
                $"TrollFollowTimeout.Tick: returns {ended} - due {due} (now {Time.time}, next {_next})");
        }

        return ended;
    }

    // One character: ends the follow when it is an own tamed troll whose follow ran out. Expected outcome: true when
    // the follow was ended now.
    private static bool Expire(Character c, float timeout)
    {
        bool ended = false;
        if (c != null && !c.IsDead() && c.IsTamed() && TrollTaming.IsTroll(c))
        {
            ZNetView view = c.GetComponent<ZNetView>();
            MonsterAI ai = c.GetComponent<MonsterAI>();
            if (view != null && view.IsValid() && view.IsOwner() && ai != null)
            {
                ended = Judge(c, ai, timeout);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollFollowTimeout.Expire:84", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFollowTimeout.Expire:84", RuleLog.StatusSeconds,
                $"TrollFollowTimeout.Expire: returns {ended} - inputs (c={c}, timeout={timeout})");
        }

        return ended;
    }

    // The follow clock of one troll: waits while it rages, resets without a follow target, ends the follow when the
    // time is up. Expected outcome: true when the follow was ended.
    private static bool Judge(Character c, MonsterAI ai, float timeout)
    {
        bool ended = false;
        int id = c.GetInstanceID();
        if (TrollRage.IsRaging(c))
        {
            Since[id] = Time.time; // D-240: the clock waits while the troll rages
        }
        else if (ai.GetFollowTarget() == null)
        {
            Since.Remove(id);
        }
        else if (!Since.TryGetValue(id, out float start))
        {
            Since[id] = Time.time;
        }
        else if (FollowTimeoutRules.Expired(Time.time - start, timeout))
        {
            Since.Remove(id);
            TrollTaming.StopFollow(ai);
            ended = true;
            ModLog.Info("TrollFollowTimeout: " + TrollTaming.Tag(c) + " followed for " +
                        (Time.time - start).ToString("F0", CultureInfo.InvariantCulture) + " s without another command - follow ended, back to " +
                        "its routine (timeout " + timeout.ToString("F0", CultureInfo.InvariantCulture) + " s)");
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollFollowTimeout.Judge:121", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFollowTimeout.Judge:121", RuleLog.StatusSeconds,
                $"TrollFollowTimeout.Judge: returns {ended} - inputs (c={c}, timeout={timeout})");
        }

        return ended;
    }
}
