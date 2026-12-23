// TrollFarming.Split1.cs - Size split of TrollFarming (PROJECT_RULES 7): the members of TrollFarming.cs that did ...

using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

// Size split of TrollFarming (PROJECT_RULES 7): the members of TrollFarming.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class TrollFarming
{
    private const int LogKind = 2;
    private const int OtherKind = 4;

    private const int TreeKind = 3;

    // The text of the last search (the debug one carries the counts: seen, too small, logs/rocks, trees, other).
    private static void ReportScan(GameObject best, float bestD, TrollFocus.Goal goal, SearchSphere area, int[] n)
    {
        LastScanFull = false;
        string bestText = best != null ? best.name : "none";
        if (ModLog.DebugOn)
        {
            LastScan = "sources " + n[0] + ", logs/rocks " + n[LogKind] + ", trees " + n[TreeKind] + ", other " + n[OtherKind] +
                       ", too small " + n[1] + ", best " +
                       (best != null ? bestText + " (" + KindOf(best) + ")" : bestText);
            if (best != null)
            {
                ModLog.Verbose("TrollFarming: search '" + goal.Item + "'" +
                               (goal.Sources.Length > 0 ? " from " + string.Join(" / ", goal.Sources) : "") +
                               " within " + area.Range + " m of " + area.Center.ToString("F0", CultureInfo.InvariantCulture) + ": " + LastScan +
                               " score " + bestD.ToString("F1", CultureInfo.InvariantCulture));
            }
        }
        else
        {
            LastScan = "best " + bestText;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.ReportScan:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.ReportScan:0", RuleLog.StatusSeconds,
                $"TrollFarming.ReportScan: done - inputs (best={best}, bestD={bestD}) - {LastScan}");
        }
    }


    // Is the candidate one this troll may farm for the goal: not skipped by the caller, within its tier, and it yields
    // the item and matches the goal's sources?
    private static bool Wanted(GameObject g, FarmSourceCache src, TrollFocus.Goal goal, int tier,
        Func<GameObject, bool> skip)
    {
        bool wanted = !(skip != null && skip(g)) && src.MinTier <= tier && src.Yields(goal.Item) &&
                      TrollFocus.SourceMatches(goal, src.PrefabName);
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.Wanted:505", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Wanted:505", RuleLog.StatusSeconds,
                $"TrollFarming.Wanted: returns {wanted} - inputs (g={g}, tier={tier})");
        }

        return wanted;
    }


    // Too small to farm: no tier, a young tree when those are skipped, or the petrified Gammeltroll.
    private static bool TooSmall(FarmSourceCache src)
    {
        bool small = src.Tier == TamingRules.TierNone || (src.Young && ModSettings.FarmSkipYoung.Value) ||
                     (!ModSettings.GammeltrollOn && BreakRules.PetrifiedGammeltroll(src.PrefabName));
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.TooSmall:518", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.TooSmall:518", RuleLog.StatusSeconds,
                $"TrollFarming.TooSmall: returns {small} - inputs (src={src})");
        }

        return small;
    }


    private static FarInfo FarOf(int hash)
    {
        if (RuleLog.IsOn() && RuleLog.Due("SearchRange.FarOf", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SearchRange.FarOf", RuleLog.StatusSeconds, $"SearchRange.FarOf(hash={hash})");
        }

        FarInfo fi;
        if (FarKnown.TryGetValue(hash, out fi))
        {
            FarInfo farOf = fi;
            if (RuleLog.IsOn() && RuleLog.Due("SearchRange.FarOf:538", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SearchRange.FarOf:538", RuleLog.StatusSeconds, $"SearchRange.FarOf: returns {farOf}");
            }

            return farOf;
        }

        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(hash) : null;
        if (prefab != null)
        {
            bool tree = prefab.GetComponent<TreeBase>() != null;
            bool log = prefab.GetComponent<TreeLog>() != null;
            bool rock = prefab.GetComponent<MineRock5>() != null || prefab.GetComponent<MineRock>() != null;
            if (tree || log || rock)
            {
                fi.IsSource = true;
                fi.Name = Utils.GetPrefabName(prefab);
                fi.NeedTier = MinTier(prefab);
                fi.IsYoung = !log && !rock && TamingRules.IsYoungGrowth(fi.Name);
            }
        }

        FarKnown[hash] = fi;
        FarInfo farOfResult = fi;
        if (RuleLog.IsOn() && RuleLog.Due("SearchRange.FarOf:564", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SearchRange.FarOf:564", RuleLog.StatusSeconds, $"SearchRange.FarOf: returns {farOfResult}");
        }

        return farOfResult;
    }


    /// The best source of the goal among gathered candidates within range of center (see Find). Expected outcome: the
    /// source or null.
    /// <summary>The ball a search looks in: its centre and radius in metres.</summary>
    internal readonly record struct SearchSphere
    {
        internal SearchSphere(Vector3 center, float range)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"SearchSphere.SearchSphere(center={center}, range={range})");
            }

            Center = center;
            Range = range;
        }

        internal Vector3 Center { get; }
        internal float Range { get; }
    }


    /// <summary>
    ///     The long-range search band: sources up to Range metres from the troll, but beyond NearRange (the near search
    ///     covers that).
    /// </summary>
    internal readonly record struct SearchRange
    {
        internal SearchRange(float range, float nearRange)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"SearchRange.SearchRange(range={range}, nearRange={nearRange})");
            }

            Range = range;
            NearRange = nearRange;
        }

        internal float Range { get; }
        internal float NearRange { get; }
    }
}
