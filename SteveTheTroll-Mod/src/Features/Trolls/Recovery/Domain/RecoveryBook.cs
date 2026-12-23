// RecoveryBook.cs - D-167 (spec "failure counter attached to each troll-resource pair"): per troll and per ...

using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Recovery.Domain;

/// <summary>
///     D-167 (spec "failure counter attached to each troll-resource pair"): per troll and per resource (its network
///     identity, never the prefab) how many complete recovery cycles failed, and until when the resource is unavailable
///     to that troll. Lives in a static registry, not in a movement component, so a re-created farmer cannot erase it.
/// </summary>
internal sealed class RecoveryBook
{
    private const int MaxEntries = 2000;

    private readonly Dictionary<(string Troll, long A, long B), Entry> _entries = new();

    /// How many entries are kept (diagnostics).
    internal int Count => _entries.Count;

    private static (string Troll, long A, long B) K(string troll, long a, long b)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RecoveryBook.K(troll={troll}, a={a}, b={b})");
        }

        (string, long a, long b) kResult = (troll ?? "", a, b);
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RecoveryBook.K: returns {kResult}");
        }

        return kResult;
    }

    private Entry Get(string troll, long a, long b, bool create)
    {
        if (RuleLog.Due("RecoveryBook.Get", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryBook.Get", RuleLog.StatusSeconds,
                $"RecoveryBook.Get(troll={troll}, a={a}, b={b}, create={create})");
        }

        Entry e;
        if (_entries.TryGetValue(K(troll, a, b), out e))
        {
            Entry get = e;
            if (RuleLog.Due("RecoveryBook.Get:34", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RecoveryBook.Get:34", RuleLog.StatusSeconds, $"RecoveryBook.Get: returns {get}");
            }

            return get;
        }

        if (!create)
        {
            if (RuleLog.Due("RecoveryBook.Get:39", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RecoveryBook.Get:39", RuleLog.StatusSeconds,
                    $"RecoveryBook.Get: returns null - inputs (troll={troll}, a={a}, b={b}, create={create})");
            }

            return null;
        }

        if (_entries.Count > MaxEntries)
        {
            _entries.Clear();
        }

        e = new Entry();
        _entries[K(troll, a, b)] = e;
        Entry getResult = e;
        if (RuleLog.Due("RecoveryBook.Get:49", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryBook.Get:49", RuleLog.StatusSeconds, $"RecoveryBook.Get: returns {getResult}");
        }

        return getResult;
    }

    internal int Failed(string troll, long a, long b)
    {
        if (RuleLog.Due("RecoveryBook.Failed", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryBook.Failed", RuleLog.StatusSeconds,
                $"RecoveryBook.Failed(troll={troll}, a={a}, b={b})");
        }

        Entry e = Get(troll, a, b, false);
        int failedResult = e != null ? e.Failed : 0;
        if (RuleLog.Due("RecoveryBook.Failed:56", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryBook.Failed:56", RuleLog.StatusSeconds,
                $"RecoveryBook.Failed: returns {failedResult}");
        }

        return failedResult;
    }

    internal bool IsBlacklisted(string troll, long a, long b, float now)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RecoveryBook.IsBlacklisted(troll={troll}, a={a}, b={b}, now={now})");
        }

        Entry e = Get(troll, a, b, false);
        bool isBlacklisted = e != null && now < e.BlacklistedUntil;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RecoveryBook.IsBlacklisted: returns {isBlacklisted}");
        }

        return isBlacklisted;
    }

    /// A complete cycle failed. Expected outcome: true when this was the failure that blacklists the resource (only
    /// when `canBlacklist`: a hub is never abandoned; its counter keeps counting so the detour direction keeps
    /// alternating). The counter starts again after a blacklisting.
    internal bool CycleFailed(string troll, long a, long b, float now, bool canBlacklist)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"RecoveryBook.CycleFailed(troll={troll}, a={a}, b={b}, now={now}, canBlacklist={canBlacklist})");
        }

        Entry e = Get(troll, a, b, true);
        e.Failed++;
        bool blacklist = canBlacklist && e.Failed >= StuckRules.MaxFailedCycles;
        if (blacklist)
        {
            e.BlacklistedUntil = now + StuckRules.BlacklistSeconds;
            e.Failed = 0;
        }

        bool cycleFailed = blacklist;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RecoveryBook.CycleFailed: returns {cycleFailed}");
        }

        return cycleFailed;
    }

    /// The troll recovered (reached the resource, or made continuous progress for StuckRules.SustainedReset): the
    /// counter starts from zero. A running blacklist stays.
    internal void Recovered(string troll, long a, long b)
    {
        if (RuleLog.Due("RecoveryBook.Recovered", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryBook.Recovered", RuleLog.StatusSeconds,
                $"RecoveryBook.Recovered(troll={troll}, a={a}, b={b})");
        }

        Entry e = Get(troll, a, b, false);
        if (e != null)
        {
            e.Failed = 0;
        }
    }

    /// Drops entries that are neither counting nor blacklisted any more.
    internal int Prune(float now)
    {
        if (RuleLog.Due("RecoveryBook.Prune", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryBook.Prune", RuleLog.StatusSeconds, $"RecoveryBook.Prune(now={now})");
        }

        var dead = new List<(string Troll, long A, long B)>();
        foreach (KeyValuePair<(string Troll, long A, long B), Entry> kv in _entries)
        {
            if (kv.Value.Failed == 0 && now >= kv.Value.BlacklistedUntil)
            {
                dead.Add(kv.Key);
            }
        }

        foreach ((string Troll, long A, long B) k in dead)
        {
            _entries.Remove(k);
        }

        int count = dead.Count;
        if (RuleLog.Due("RecoveryBook.Prune:112", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryBook.Prune:112", RuleLog.StatusSeconds, $"RecoveryBook.Prune: returns {count}");
        }

        return count;
    }

    private sealed class Entry
    {
        internal float BlacklistedUntil;
        internal int Failed;
    }
}
