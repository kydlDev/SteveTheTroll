// FarmTiers.cs - What kind of source a tree or rock is and which tool tier it needs

using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>What kind of source a tree or rock is and which tool tier it needs.</summary>
internal static class FarmTiers
{
    internal static string KindOf(GameObject g)
    {
        if (RuleLog.Due("FarmTiers.KindOf", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmTiers.KindOf", RuleLog.StatusSeconds, $"FarmTiers.KindOf(g={g})");
        }

        string kind = "other";
        if (g.GetComponent<TreeLog>() != null)
        {
            kind = "log";
        }
        else if (g.GetComponent<TreeBase>() != null)
        {
            kind = "tree";
        }
        else if (g.GetComponent<MineRock5>() != null || g.GetComponent<MineRock>() != null)
        {
            kind = "rock";
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("FarmTiers.KindOf:228", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmTiers.KindOf:228", RuleLog.StatusSeconds,
                $"FarmTiers.KindOf: returns \"{kind}\" - inputs (g={g})");
        }

        return kind;
    }

    internal static int MinTier(GameObject g)
    {
        if (RuleLog.Due("FarmTiers.MinTier", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmTiers.MinTier", RuleLog.StatusSeconds, $"FarmTiers.MinTier(g={g})");
        }

        int tier = TreeTier(g);
        if (tier < 0)
        {
            tier = RockTier(g);
        }

        if (tier < 0)
        {
            Destructible d = g.GetComponent<Destructible>();
            tier = d != null ? d.m_minToolTier : 0;
        }

        if (RuleLog.Due("FarmTiers.MinTier:255", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmTiers.MinTier:255", RuleLog.StatusSeconds, $"FarmTiers.MinTier: returns {tier}");
        }

        return tier;
    }

    // The tool tier of a tree or a log; -1 when the object is neither.
    internal static int TreeTier(GameObject g)
    {
        int tier = -1;
        TreeBase tree = g.GetComponent<TreeBase>();
        TreeLog log = tree == null ? g.GetComponent<TreeLog>() : null;
        if (tree != null)
        {
            tier = tree.m_minToolTier;
        }
        else if (log != null)
        {
            tier = log.m_minToolTier;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("FarmTiers.TreeTier:278", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmTiers.TreeTier:278", RuleLog.StatusSeconds,
                $"FarmTiers.TreeTier: returns {tier} - inputs (g={g})");
        }

        return tier;
    }

    // The tool tier of a rock (big or small); -1 when the object is neither.
    internal static int RockTier(GameObject g)
    {
        int tier = -1;
        MineRock5 r5 = g.GetComponent<MineRock5>();
        MineRock r = r5 == null ? g.GetComponent<MineRock>() : null;
        if (r5 != null)
        {
            tier = r5.m_minToolTier;
        }
        else if (r != null)
        {
            tier = r.m_minToolTier;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("FarmTiers.RockTier:301", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmTiers.RockTier:301", RuleLog.StatusSeconds,
                $"FarmTiers.RockTier: returns {tier} - inputs (g={g})");
        }

        return tier;
    }
}
