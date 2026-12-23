// RecipeUnlockPatch.cs - D-076 (user 2026-10-28: "all the items have to get unlocked when Troll Hide (or any of ...

using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Domain;
using SteveTheTroll.Features.Slippers.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Costume.Infrastructure;

/// <summary>
///     D-076 (user 2026-10-28: "all the items have to get unlocked when Troll Hide (or any of the other items in the
///     recipes) is being collected"): the game shows a recipe only once the player knows EVERY material in it
///     (Player.HaveRequirementItems with discover = true, 1.0.20). For our items (Fluffy Slippers, the three costume
///     pieces, the Troll Club) knowing ANY one of their materials is enough. The crafting station rule stays the game's
///     (a workbench must be known). Paying for the item is unchanged (discover
///     = false).
/// </summary>
// Harmony hook: src/Integrations/Harmony/CostumePatches.cs, RecipeUnlockPatchHook (MIGRATION_DECISIONS A5)
internal static class RecipeUnlockPatch
{
    // made on first use, not in the type initializer: the pure rules below must work without the game (G14 coverage
    // run: the field accessor failed to build under the coverage tool and took the whole class down with a
    // TypeInitializationException)
    private static AccessTools.FieldRef<Player, HashSet<string>> _known;

    private static readonly HashSet<string> Ours = new()
    {
        SlipperItem.PrefabName, CostumeItems.HelmetName, CostumeItems.ChestName, CostumeItems.LegsName,
        CostumeItems.ClubName
    };

    private static readonly HashSet<string> Logged = new();

    private static string _lastMissing;

    // T-201: the costume pieces (not the slippers) are shown only after the slippers were equipped once
    // (CostumeUnlockRules)
    private static readonly HashSet<string> CostumePieces = new()
        { CostumeItems.HelmetName, CostumeItems.ChestName, CostumeItems.LegsName, CostumeItems.ClubName };

    private static readonly HashSet<string> Held = new();

    private static HashSet<string> Known(Player p)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RecipeUnlockPatch.Known", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecipeUnlockPatch.Known", RuleLog.StatusSeconds, $"RecipeUnlockPatch.Known(p={p})");
        }

        if (_known == null)
        {
            _known = AccessTools.FieldRefAccess<Player, HashSet<string>>("m_knownMaterial");
        }

        HashSet<string> knownResult = _known(p);
        if (RuleLog.IsOn() && RuleLog.Due("RecipeUnlockPatch.Known:64", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecipeUnlockPatch.Known:64", RuleLog.StatusSeconds,
                $"RecipeUnlockPatch.Known: returns {knownResult}");
        }

        return knownResult;
    }

    /// D-088 pure rule: every one of `items` is known (an empty / null list counts as not all known). Expected outcome:
    /// true only when all are.
    internal static bool AllKnown(ICollection<string> items, ICollection<string> known)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RecipeUnlockPatch.AllKnown", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecipeUnlockPatch.AllKnown", RuleLog.StatusSeconds, $"RecipeUnlockPatch.AllKnown(items={items}, known={known})");
        }

        bool all = items != null && known != null && items.Count > 0;
        if (all)
        {
            foreach (string m in items)
            {
                if (m == null || !known.Contains(m))
                {
                    all = false;
                    break;
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("RecipeUnlockPatch.AllKnown:96", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecipeUnlockPatch.AllKnown:96", RuleLog.StatusSeconds,
                $"RecipeUnlockPatch.AllKnown: returns {all} - inputs (items={items}, known={known})");
        }

        return all;
    }

    /// D-088 (user: "the costume tab should only be visible after all parts of the costume are crafted"): the player
    /// has had all four costume items (head, suit, trousers, club) in the inventory - crafting puts them there; the
    /// game remembers it per character (m_knownMaterial, saved with the character). Expected outcome: true when all
    /// four are known.
    internal static bool CostumeComplete(Player p, ObjectDB db)
    {
        bool complete = false;
        if (p != null && db != null)
        {
            var names = new List<string>();
            foreach (string prefab in new[]
                     {
                         CostumeItems.HelmetName, CostumeItems.ChestName, CostumeItems.LegsName, CostumeItems.ClubName
                     })
            {
                GameObject go = db.GetItemPrefab(prefab);
                ItemDrop drop = go != null ? go.GetComponent<ItemDrop>() : null;
                names.Add(drop != null ? drop.m_itemData.m_shared.m_name : null);
            }

            HashSet<string> known = Known(p);
            complete = AllKnown(names, known);
            LogMissing(p, names, known, complete);
        }

        if (RuleLog.IsOn() && RuleLog.Due("RecipeUnlockPatch.CostumeComplete:128", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecipeUnlockPatch.CostumeComplete:128", RuleLog.StatusSeconds,
                $"RecipeUnlockPatch.CostumeComplete: returns {complete} - inputs (p={p}, db={db})");
        }

        return complete;
    }

    // Asked by every tooltip frame: logs only when the list of missing costume items changes.
    private static void LogMissing(Player p, List<string> names, HashSet<string> known, bool all)
    {
        string missing = all
            ? ""
            : string.Join(", ",
                names.FindAll(n => n == null || known == null || !known.Contains(n))
                    .ConvertAll(n => n ?? "(item missing)").ToArray());
        if (missing != _lastMissing)
        {
            _lastMissing = missing;
            ModLog.Verbose("RecipeUnlockPatch: costume " + (all ? "complete" : "not complete") + " for " +
                           p.GetPlayerName() + (all ? "" : " - not known yet: " + missing));
        }

        if (RuleLog.IsOn() && RuleLog.Due("RecipeUnlockPatch.LogMissing:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecipeUnlockPatch.LogMissing:0", RuleLog.StatusSeconds,
                $"RecipeUnlockPatch.LogMissing: all {all}, missing '{missing}'");
        }
    }

    /// Pure rule: a recipe is discovered when any of its materials is known. Expected outcome: true for one known
    /// material.
    internal static bool AnyKnown(IEnumerable<string> materials, ICollection<string> known)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RecipeUnlockPatch.AnyKnown", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecipeUnlockPatch.AnyKnown", RuleLog.StatusSeconds,
                $"RecipeUnlockPatch.AnyKnown(materials={materials}, known={known})");
        }

        bool any = false;
        if (materials != null && known != null)
        {
            foreach (string m in materials)
            {
                if (m != null && known.Contains(m))
                {
                    any = true;
                    break;
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("RecipeUnlockPatch.AnyKnown:181", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecipeUnlockPatch.AnyKnown:181", RuleLog.StatusSeconds,
                $"RecipeUnlockPatch.AnyKnown: returns {any} - inputs (materials={materials}, " +
                $"known={known})");
        }

        return any;
    }

    internal static void Postfix(Player __instance, Recipe piece, bool discover, ref bool __result)
    {
        bool relevant = discover && piece != null && piece.m_item != null && Ours.Contains(piece.m_item.name) &&
                        piece.m_resources != null;
        if (relevant)
        {
            bool costume = CostumePieces.Contains(piece.m_item.name);
            if (!__result || costume)
            {
                Discover(__instance, piece, costume, ref __result);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("RecipeUnlockPatch.Postfix:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecipeUnlockPatch.Postfix:0", RuleLog.StatusSeconds,
                $"RecipeUnlockPatch.Postfix: relevant {relevant} - inputs (__instance={__instance}, " +
                $"piece={piece}, discover={discover}, __result={__result})");
        }
    }

    // Decides whether the recipe is discovered: a material is known (the slippers' costume pieces also need the
    // slippers worn once).
    private static void Discover(Player player, Recipe piece, bool costume, ref bool result)
    {
        HashSet<string> known = Known(player);
        var names = new List<string>();
        foreach (Piece.Requirement r in piece.m_resources)
        {
            if (r != null && r.m_resItem != null)
            {
                names.Add(r.m_resItem.m_itemData.m_shared.m_name);
            }
        }

        bool any = AnyKnown(names, known);
        bool before = result;
        if (costume)
        {
            result = ForCostume(player, piece, before, any);
        }
        else if (any)
        {
            result = true;
        }
        else
        {
            // nothing else to do for this case
        }

        if (result && !before && Logged.Add(piece.m_item.name))
        {
            ModLog.Verbose("RecipeUnlockPatch: " + piece.m_item.name + " discovered by " + player.GetPlayerName() +
                           " (knows " + string.Join(", ", names.FindAll(known.Contains)) + " of " +
                           string.Join(", ", names) + ")");
        }

        if (RuleLog.IsOn() && RuleLog.Due("RecipeUnlockPatch.Discover:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecipeUnlockPatch.Discover:0", RuleLog.StatusSeconds,
                $"RecipeUnlockPatch.Discover: done - result {result}, before {before}, any {any} - inputs " +
                $"(piece={piece})");
        }
    }

    // A costume piece is discoverable by the game's answer, a known material and the slippers worn once (T-201).
    private static bool ForCostume(Player player, Recipe piece, bool before, bool any)
    {
        bool worn = CostumeUnlock.WornOnce(player);
        bool result = CostumeUnlockRules.Discoverable(before, any, worn);
        if (!result && (before || any) && Held.Add(piece.m_item.name))
        {
            ModLog.Verbose("RecipeUnlockPatch: " + piece.m_item.name + " held back for " +
                           player.GetPlayerName() + " - the slippers were never equipped (T-201; game " +
                           before + ", a material known " + any + ")");
        }

        if (result)
        {
            Held.Remove(piece.m_item.name);
        }

        if (RuleLog.IsOn() && RuleLog.Due("RecipeUnlockPatch.ForCostume:265", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecipeUnlockPatch.ForCostume:265", RuleLog.StatusSeconds,
                $"RecipeUnlockPatch.ForCostume: returns {result} - worn {worn} - inputs (piece={piece}, " +
                $"before={before}, any={any})");
        }

        return result;
    }
}
