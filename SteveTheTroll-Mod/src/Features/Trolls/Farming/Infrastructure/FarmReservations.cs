using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     D-151 (user: "not have 2 that go for the same tree and one waits behind the first"): the reservation of the
///     source a troll works on. Per client, which holds all own trolls it can see; kept while the holder refreshes it
///     every step, gone TargetRules.HoldSeconds after the last refresh or at once when it gives up / is removed. D-170:
///     moved out of TrollFarmer unchanged (class size).
/// </summary>
internal static class FarmReservations
{
    private const int MaxEntries = 200;
    private static readonly Dictionary<int, KeyValuePair<int, float>> Held = new();

    /// Another farmer than `me` holds `g` and refreshed it lately. Expected outcome: false for a free source or my own.
    internal static bool HeldByOther(GameObject g, int me)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FarmReservations.HeldByOther", 2d))
        {
            ModLog.Every("FarmReservations.HeldByOther", 2d, $"FarmReservations.HeldByOther(g={g}, me={me})");
        }

        KeyValuePair<int, float> h;
        return g != null && Held.TryGetValue(g.GetInstanceID(), out h) &&
               TargetRules.HeldByOther(h.Key, h.Value, me, Time.time, TargetRules.HoldSeconds);
    }

    /// `me` holds `g` from now. Expected outcome: g is held by me.
    internal static bool Hold(GameObject g, int me)
    {
        if (g == null)
        {
            {
                bool hold = g != null;
                if (RuleLog.IsOn() && ModLog.IsDue("FarmReservations.Hold:35", 2d))
                {
                    ModLog.Every("FarmReservations.Hold:35", 2d,
                        $"FarmReservations.Hold: returns {hold} (line 35)");
                }

                return hold;
            }
        }

        if (Held.Count > MaxEntries)
        {
            ModLog.Verbose("FarmReservations: " + Held.Count +
                           " reservations - cleared (stale ones from destroyed sources)");
            Held.Clear();
        }

        Held[g.GetInstanceID()] = new KeyValuePair<int, float>(me, Time.time);
        {
            bool containsKey = Held.ContainsKey(g.GetInstanceID());
            if (RuleLog.IsOn() && ModLog.IsDue("FarmReservations.Hold:46", 2d))
            {
                ModLog.Every("FarmReservations.Hold:46", 2d,
                    $"FarmReservations.Hold: returns {containsKey} (line 46)");
            }

            return containsKey;
        }
    }

    /// Drops my reservation of `g`. Expected outcome: g is not held by me.
    internal static bool Release(GameObject g, int me)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FarmReservations.Release", 2d))
        {
            ModLog.Every("FarmReservations.Release", 2d, $"FarmReservations.Release(g={g}, me={me})");
        }

        if (g == null)
        {
            {
                bool release = g == null;
                if (RuleLog.IsOn() && ModLog.IsDue("FarmReservations.Release:55", 2d))
                {
                    ModLog.Every("FarmReservations.Release:55", 2d,
                        $"FarmReservations.Release: returns {release} (line 55)");
                }

                return release;
            }
        }

        KeyValuePair<int, float> h;
        if (Held.TryGetValue(g.GetInstanceID(), out h) && h.Key == me)
        {
            Held.Remove(g.GetInstanceID());
        }

        {
            bool releaseResult = !Held.TryGetValue(g.GetInstanceID(), out h) || h.Key != me;
            if (RuleLog.IsOn() && ModLog.IsDue("FarmReservations.Release:64", 2d))
            {
                ModLog.Every("FarmReservations.Release:64", 2d,
                    $"FarmReservations.Release: returns {releaseResult} (line 64)");
            }

            return releaseResult;
        }
    }
}
