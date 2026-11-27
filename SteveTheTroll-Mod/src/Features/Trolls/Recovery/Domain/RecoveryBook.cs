using System;
using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Recovery.Domain;

/// <summary>
///     D-167 (spec "failure counter attached to each troll-resource pair"): per troll and per resource (its network
///     identity, never the prefab) how many complete recovery cycles failed,
///     and until when the resource is unavailable to that troll. Lives in a static registry, not in a movement component,
///     so a re-created farmer cannot erase it.
/// </summary>
internal sealed class RecoveryBook
{
    private const int MaxEntries = 2000;

    private readonly Dictionary<(string Troll, long A, long B), Entry> _entries = new();

    /// How many entries are kept (diagnostics).
    internal int Count => _entries.Count;

    private static (string Troll, long A, long B) K(string troll, long a, long b)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"RecoveryBook.K(troll={troll}, a={a}, b={b})");
        { var returnedAt25 = (troll ?? "", a, b); if (RuleLog.IsOn()) RuleLog.Verbose($"RecoveryBook.K: returns {returnedAt25} (line 25)"); return returnedAt25; }
    }

    private Entry Get(string troll, long a, long b, bool create)
    {
        if (RuleLog.Due("RecoveryBook.Get", 2d)) RuleLog.Every("RecoveryBook.Get", 2d, $"RecoveryBook.Get(troll={troll}, a={a}, b={b}, create={create})");
        Entry e;
        if (_entries.TryGetValue(K(troll, a, b), out e))
        {
            { var returnedAt34 = e; if (RuleLog.Due("RecoveryBook.Get:34", 2d)) RuleLog.Every("RecoveryBook.Get:34", 2d, $"RecoveryBook.Get: returns {returnedAt34} (line 34)"); return returnedAt34; }
        }

        if (!create)
        {
            { if (RuleLog.Due("RecoveryBook.Get:39", 2d)) RuleLog.Every("RecoveryBook.Get:39", 2d, $"RecoveryBook.Get: returns null (line 39) - inputs (troll={troll}, a={a}, b={b}, create={create})"); return null; }
        }

        if (_entries.Count > MaxEntries)
        {
            _entries.Clear();
        }

        e = new Entry();
        _entries[K(troll, a, b)] = e;
        { var returnedAt49 = e; if (RuleLog.Due("RecoveryBook.Get:49", 2d)) RuleLog.Every("RecoveryBook.Get:49", 2d, $"RecoveryBook.Get: returns {returnedAt49} (line 49)"); return returnedAt49; }
    }

    internal int Failed(string troll, long a, long b)
    {
        if (RuleLog.Due("RecoveryBook.Failed", 2d)) RuleLog.Every("RecoveryBook.Failed", 2d, $"RecoveryBook.Failed(troll={troll}, a={a}, b={b})");
        Entry e = Get(troll, a, b, false);
        { var returnedAt56 = e != null ? e.Failed : 0; if (RuleLog.Due("RecoveryBook.Failed:56", 2d)) RuleLog.Every("RecoveryBook.Failed:56", 2d, $"RecoveryBook.Failed: returns {returnedAt56} (line 56)"); return returnedAt56; }
    }

    internal bool IsBlacklisted(string troll, long a, long b, float now)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"RecoveryBook.IsBlacklisted(troll={troll}, a={a}, b={b}, now={now})");
        Entry e = Get(troll, a, b, false);
        { var returnedAt63 = e != null && now < e.BlacklistedUntil; if (RuleLog.IsOn()) RuleLog.Verbose($"RecoveryBook.IsBlacklisted: returns {returnedAt63} (line 63)"); return returnedAt63; }
    }

    /// A complete cycle failed. Expected outcome: true when this was the failure that blacklists the resource (only when `canBlacklist`: a hub is never abandoned; its counter
    /// keeps counting so the detour direction keeps alternating). The counter starts again after a blacklisting.
    internal bool CycleFailed(string troll, long a, long b, float now, bool canBlacklist)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"RecoveryBook.CycleFailed(troll={troll}, a={a}, b={b}, now={now}, canBlacklist={canBlacklist})");
        Entry e = Get(troll, a, b, true);
        e.Failed++;
        bool blacklist = canBlacklist && e.Failed >= StuckRules.MaxFailedCycles;
        if (blacklist)
        {
            e.BlacklistedUntil = now + StuckRules.BlacklistSeconds;
            e.Failed = 0;
        }

        { var returnedAt80 = blacklist; if (RuleLog.IsOn()) RuleLog.Verbose($"RecoveryBook.CycleFailed: returns {returnedAt80} (line 80)"); return returnedAt80; }
    }

    /// The troll recovered (reached the resource, or made continuous progress for StuckRules.SustainedReset): the counter starts from zero. A running blacklist stays.
    internal void Recovered(string troll, long a, long b)
    {
        if (RuleLog.Due("RecoveryBook.Recovered", 2d)) RuleLog.Every("RecoveryBook.Recovered", 2d, $"RecoveryBook.Recovered(troll={troll}, a={a}, b={b})");
        Entry e = Get(troll, a, b, false);
        if (e != null)
        {
            e.Failed = 0;
        }
    }

    /// Drops entries that are neither counting nor blacklisted any more.
    internal int Prune(float now)
    {
        if (RuleLog.Due("RecoveryBook.Prune", 2d)) RuleLog.Every("RecoveryBook.Prune", 2d, $"RecoveryBook.Prune(now={now})");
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

        { var returnedAt112 = dead.Count; if (RuleLog.Due("RecoveryBook.Prune:112", 2d)) RuleLog.Every("RecoveryBook.Prune:112", 2d, $"RecoveryBook.Prune: returns {returnedAt112} (line 112)"); return returnedAt112; }
    }

    private sealed class Entry
    {
        internal float BlacklistedUntil;
        internal int Failed;
    }
}
