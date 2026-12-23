// SlipperUpgradeCostPatch.cs - D-035: constant upgrade cost for the slippers and (D-070 / D-071) the costume pieces ...

using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Slippers.Domain;

namespace SteveTheTroll.Features.Slippers.Infrastructure;

/// <summary>
///     D-035: constant upgrade cost for the slippers and (D-070 / D-071) the costume pieces and the club (UpgradeCost).
///     Postfix on Piece.Requirement.GetAmount, which the crafting GUI, Player.HaveRequirementItems and
///     Player.ConsumeResources all use (1.0.20), so the shown cost and the paid cost stay the same. The slippers'
///     Requirement objects are found by reference in ObjectDB's recipe (re-read when ObjectDB or its recipe
///     count changes);
///     every other recipe keeps the vanilla amounts.
/// </summary>
internal static class SlipperUpgradeCostPatch
{
    private static readonly HashSet<Piece.Requirement> Ours = new();

    /// Items whose upgrades cost the same at every quality, with how many requirements each recipe has: the slippers
    /// (D-035) and the costume pieces + club (D-070 / D-071).
    private static readonly Dictionary<string, int> Items = new()
        { { SlipperItem.PrefabName, SlipperItem.RequirementCount } };

    private static ObjectDB _db;
    private static int _recipeCount = -1;
    private static int _logs;

    /// Adds an item (its prefab name and how many requirements its recipe has) to the constant-upgrade-cost list.
    internal static void Track(string prefabName, int requirements)
    {
        if (RuleLog.IsOn() && RuleLog.Due("SlipperUpgradeCostPatch.Track", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperUpgradeCostPatch.Track", RuleLog.StatusSeconds,
                $"SlipperUpgradeCostPatch.Track(prefabName={prefabName}, requirements={requirements})");
        }

        if (!Items.ContainsKey(prefabName))
        {
            Items.Add(prefabName, requirements);
            _db = null;
        }
    }

    /// Re-reads the slippers' requirements when ObjectDB changed. Expected outcome: returns how many requirements are
    /// tracked (3 in a world).
    private static int Refresh()
    {
        ObjectDB db = ObjectDB.instance;
        int count = db != null && db.m_recipes != null ? db.m_recipes.Count : -1;
        if (db != _db || count != _recipeCount)
        {
            Rebuild(db, count);
        }

        int refresh = Ours.Count;
        if (RuleLog.IsOn() && RuleLog.Due("SlipperUpgradeCostPatch.Refresh:63", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperUpgradeCostPatch.Refresh:63", RuleLog.StatusSeconds,
                $"SlipperUpgradeCostPatch.Refresh: returns {refresh}");
        }

        return refresh;
    }

    // The recipes changed: the requirements of our items are collected again and checked against what is registered.
    private static void Rebuild(ObjectDB db, int count)
    {
        _db = db;
        _recipeCount = count;
        Ours.Clear();
        if (db == null || db.m_recipes == null)
        {
            ModLog.Verbose($"SlipperUpgradeCostPatch: no ObjectDB recipes yet (tick {Environment.TickCount})");
        }
        else
        {
            foreach (Recipe r in db.m_recipes)
            {
                AddRequirements(r);
            }

            CheckTracked(db, count);
        }

        if (RuleLog.IsOn() && RuleLog.Due("SlipperUpgradeCostPatch.Rebuild:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperUpgradeCostPatch.Rebuild:0", RuleLog.StatusSeconds,
                $"SlipperUpgradeCostPatch.Rebuild: done - tracked {Ours.Count} - inputs (db={db}, count={count})");
        }
    }

    // The requirements of one recipe when it is the recipe of one of our items.
    private static void AddRequirements(Recipe r)
    {
        if (r != null && r.m_item != null && Items.ContainsKey(r.m_item.name) && r.m_resources != null)
        {
            foreach (Piece.Requirement req in r.m_resources)
            {
                if (req != null)
                {
                    Ours.Add(req);
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("SlipperUpgradeCostPatch.AddRequirements:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperUpgradeCostPatch.AddRequirements:0", RuleLog.StatusSeconds,
                $"SlipperUpgradeCostPatch.AddRequirements: done - tracked {Ours.Count} - inputs (r={r})");
        }
    }

    // Expect only the requirements of the items that are registered now (the main-menu ObjectDB and a switched-off mod
    // have none).
    private static void CheckTracked(ObjectDB db, int count)
    {
        var counts = new List<int>();
        var registered = new List<bool>();
        var missing = new List<string>();
        foreach (KeyValuePair<string, int> item in Items)
        {
            bool inDb = db.GetItemPrefab(item.Key) != null;
            counts.Add(item.Value);
            registered.Add(inDb);
            if (!inDb)
            {
                missing.Add(item.Key);
            }
        }

        int expected = UpgradeCost.ExpectedRequirements(counts.ToArray(), registered.ToArray());
        ModLog.Verbose("SlipperUpgradeCostPatch: ObjectDB recipes " + count + ", requirements tracked " + Ours.Count +
                       ", expected " + expected + " for " + string.Join(", ", Items.Keys) +
                       (missing.Count > 0 ? " (not registered: " + string.Join(", ", missing) + ")" : ""));
        if (count > 0 && expected > 0)
        {
            ModLog.Check("SlipperUpgradeCostPatch: constant-cost requirements", Ours.Count, expected, 0, "");
        }

        if (RuleLog.IsOn() && RuleLog.Due("SlipperUpgradeCostPatch.CheckTracked:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperUpgradeCostPatch.CheckTracked:0", RuleLog.StatusSeconds,
                $"SlipperUpgradeCostPatch.CheckTracked: done - expected {expected} - inputs (count={count})");
        }
    }

    // Harmony hook: src/Integrations/Harmony/SlippersPatches.cs, SlipperUpgradeCostPatch_GetAmount (MIGRATION_DECISIONS
    // A5)
    internal static class GetAmount
    {
        private const int MostLogs = 12;

        internal static void Postfix(Piece.Requirement __instance, int qualityLevel, ref int __result)
        {
            if (qualityLevel <= 1 || __instance == null)
            {
                if (RuleLog.IsOn() && RuleLog.Due("GetAmount.Postfix:164", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("GetAmount.Postfix:164", RuleLog.StatusSeconds,
                        $"GetAmount.Postfix: returns - inputs (__instance={__instance}, " +
                        $"qualityLevel={qualityLevel}, __result={__result})");
                }

                return;
            }

            if (Refresh() == 0 || !Ours.Contains(__instance))
            {
                if (RuleLog.IsOn() && RuleLog.Due("GetAmount.Postfix:178", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("GetAmount.Postfix:178", RuleLog.StatusSeconds,
                        $"GetAmount.Postfix: returns - inputs (__instance={__instance}, " +
                        $"qualityLevel={qualityLevel}, __result={__result})");
                }

                return;
            }

            int vanilla = __result;
            __result = UpgradeCost.Amount(qualityLevel, __instance.m_amount, __instance.m_amountPerLevel,
                __instance.m_upgraderResource);
            if (_logs < MostLogs && vanilla != __result)
            {
                _logs++;
                ModLog.Verbose("SlipperUpgradeCostPatch: " +
                               (__instance.m_resItem != null ? __instance.m_resItem.name : "?") + " for quality " +
                               qualityLevel + ": " + __result + " (vanilla " + vanilla + ")");
            }
        }
    }
}
