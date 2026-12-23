// KyItemsContributions.cs - SteveTheTroll's items and pieces in KydlCore's KY-Items registry (MIGRATION_DECISIONS ...

using System;
using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using SteveTheTroll.Core;
using UnityEngine;
using Plugin = SteveTheTroll.Bootstrap.Plugin;

namespace SteveTheTroll.Integrations.KydlCore;

/// <summary>
///     SteveTheTroll's items and pieces in KydlCore's KY-Items registry (MIGRATION_DECISIONS B13, PLAN T-210 step 4):
///     the slippers, the costume parts, the Troll Club and the Troll Hub, each as "stevethetroll:&lt;item&gt;". The mod
///     still adds the prefabs to the game itself (ItemKit, KydlCore RegisterInGame); this only
///     tells the registry about them. A feature asks with <see cref="Want" /> in Start and <see cref="Drop" /> in Stop;
///     the contribution is made as soon as the prefab exists (at once, or when KyPrefabs has registered the prefabs)
///     and only once (KyItems rejects duplicates with a warning).
/// </summary>
internal static class KyItemsContributions
{
    private static readonly Dictionary<string, Wish> Wanted = new();
    private static bool _hooked;

    internal static string IdOf(string item)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("KyItemsContributions.IdOf", RuleLog.StatusSeconds))
        {
            ModLog.Every("KyItemsContributions.IdOf", RuleLog.StatusSeconds, $"KyItemsContributions.IdOf(item={item})");
        }

        string idOf = "stevethetroll:" + item;
        if (RuleLog.IsOn() && ModLog.IsDue("KyItemsContributions.IdOf:28", RuleLog.StatusSeconds))
        {
            ModLog.Every("KyItemsContributions.IdOf:28", RuleLog.StatusSeconds,
                $"KyItemsContributions.IdOf: returns {idOf}");
        }

        return idOf;
    }

    /// Wants the prefab listed under "stevethetroll:&lt;item&gt;". Expected outcome: true when it is listed now or will
    /// be once the prefab exists.
    internal static bool Want(string item, string prefabName, KyKind kind)
    {
        string id = IdOf(item);
        Wanted[id] = new Wish { Id = id, Prefab = prefabName, Kind = kind };
        if (!_hooked)
        {
            _hooked = true;
            KyPrefabs.PrefabsRegistered += ContributePending;
        }

        bool now = TryContribute(Wanted[id]);
        ModLog.Verbose("KyItemsContributions: want " + id + " (" + kind + " '" + prefabName + "') - " +
                       (now ? "listed" : "waiting for the prefab"));
        bool containsKey = Wanted.ContainsKey(id);
        if (RuleLog.IsOn() && ModLog.IsDue("KyItemsContributions.Want:45", RuleLog.StatusSeconds))
        {
            ModLog.Every("KyItemsContributions.Want:45", RuleLog.StatusSeconds,
                $"KyItemsContributions.Want: returns {containsKey}");
        }

        return containsKey;
    }

    /// No longer lists "stevethetroll:&lt;item&gt;" (its feature stopped). Expected outcome: the id is not listed any
    /// more.
    internal static bool Drop(string item)
    {
        string id = IdOf(item);
        Wanted.Remove(id);
        bool gone = KyItems.FindById(id) == null || KyItems.Withdraw(id);
        ModLog.Verbose("KyItemsContributions: drop " + id + " - " + (gone ? "not listed" : "STILL listed"));
        return gone && !Wanted.ContainsKey(id);
    }

    /// Is "stevethetroll:&lt;item&gt;" listed in KY-Items now? (test hooks)
    internal static bool Listed(string item)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("KyItemsContributions.Listed", RuleLog.StatusSeconds))
        {
            ModLog.Every("KyItemsContributions.Listed", RuleLog.StatusSeconds, $"KyItemsContributions.Listed(item={item})");
        }

        bool listedResult = KyItems.FindById(IdOf(item)) != null;
        if (RuleLog.IsOn() && ModLog.IsDue("KyItemsContributions.Listed:62", RuleLog.StatusSeconds))
        {
            ModLog.Every("KyItemsContributions.Listed:62", RuleLog.StatusSeconds,
                $"KyItemsContributions.Listed: returns {listedResult}");
        }

        return listedResult;
    }

    private static void ContributePending(object sender, EventArgs e)
    {
        int listed = 0;
        foreach (Wish w in new List<Wish>(Wanted.Values))
        {
            if (TryContribute(w))
            {
                listed++;
            }
        }

        ModLog.Verbose("KyItemsContributions: prefabs registered - " + listed + " of " + Wanted.Count +
                       " wanted id(s) listed");
    }

    private static bool TryContribute(Wish w)
    {
        if (KyItems.FindById(w.Id) != null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("KyItemsContributions.TryContribute:84", RuleLog.StatusSeconds))
            {
                ModLog.Every("KyItemsContributions.TryContribute:84", RuleLog.StatusSeconds,
                    $"KyItemsContributions.TryContribute: returns true - inputs (w={w})");
            }

            return true;
        }

        GameObject prefab = KyPrefabs.Get(w.Prefab);
        if (prefab == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("KyItemsContributions.TryContribute:90", RuleLog.StatusSeconds))
            {
                ModLog.Every("KyItemsContributions.TryContribute:90", RuleLog.StatusSeconds,
                    $"KyItemsContributions.TryContribute: returns false - inputs (w={w})");
            }

            return false;
        }

        KyResult r = KyItems.Contribute(new KyContribution
        {
            Id = w.Id,
            ModGuid = Plugin.ModGuid,
            Prefab = prefab,
            Kind = w.Kind,
            RegisterInGame = false,
            Tags = new[] { "SteveTheTroll" }
        });
        if (!r.Accepted)
        {
            ModLog.Warn("KyItemsContributions: KY-Items refused " + w.Id + ": " + r.Reason);
        }

        bool tryContribute = r.Accepted && KyItems.FindById(w.Id) != null;
        if (RuleLog.IsOn() && ModLog.IsDue("KyItemsContributions.TryContribute:107", RuleLog.StatusSeconds))
        {
            ModLog.Every("KyItemsContributions.TryContribute:107", RuleLog.StatusSeconds,
                $"KyItemsContributions.TryContribute: returns {tryContribute}");
        }

        return tryContribute;
    }

    private sealed class Wish
    {
        internal string Id;
        internal string Prefab;
        internal KyKind Kind;
    }
}
