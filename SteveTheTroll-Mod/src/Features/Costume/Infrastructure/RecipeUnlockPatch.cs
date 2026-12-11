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
        if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.Known", 2d))
        {
            ModLog.Every("RecipeUnlockPatch.Known", 2d, $"RecipeUnlockPatch.Known(p={p})");
        }

        if (_known == null)
        {
            _known = AccessTools.FieldRefAccess<Player, HashSet<string>>("m_knownMaterial");
        }

        {
            HashSet<string> knownResult = _known(p);
            if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.Known:52", 2d))
            {
                ModLog.Every("RecipeUnlockPatch.Known:52", 2d,
                    $"RecipeUnlockPatch.Known: returns {knownResult} (line 52)");
            }

            return knownResult;
        }
    }

    /// D-088 pure rule: every one of `items` is known (an empty / null list counts as not all known). Expected outcome:
    /// true only when all are.
    internal static bool AllKnown(ICollection<string> items, ICollection<string> known)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.AllKnown", 2d))
        {
            ModLog.Every("RecipeUnlockPatch.AllKnown", 2d, $"RecipeUnlockPatch.AllKnown(items={items}, known={known})");
        }

        if (items == null || known == null || items.Count == 0)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.AllKnown:61", 2d))
                {
                    ModLog.Every("RecipeUnlockPatch.AllKnown:61", 2d,
                        $"RecipeUnlockPatch.AllKnown: returns false (line 61) - inputs (items={items}, known={known})");
                }

                return false;
            }
        }

        foreach (string m in items)
        {
            if (m == null || !known.Contains(m))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.AllKnown:68", 2d))
                    {
                        ModLog.Every("RecipeUnlockPatch.AllKnown:68", 2d,
                            $"RecipeUnlockPatch.AllKnown: returns false (line 68) - inputs (items={items}, " +
                            $"known={known})");
                    }

                    return false;
                }
            }
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.AllKnown:72", 2d))
            {
                ModLog.Every("RecipeUnlockPatch.AllKnown:72", 2d,
                    $"RecipeUnlockPatch.AllKnown: returns true (line 72) - inputs (items={items}, known={known})");
            }

            return true;
        }
    }

    /// D-088 (user: "the costume tab should only be visible after all parts of the costume are crafted"): the player
    /// has had all four costume items (head, suit, trousers, club) in the inventory - crafting puts them there; the
    /// game remembers it per character (m_knownMaterial, saved with the character). Expected outcome: true when all
    /// four are known.
    internal static bool CostumeComplete(Player p, ObjectDB db)
    {
        if (p == null || db == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.CostumeComplete:82", 2d))
                {
                    ModLog.Every("RecipeUnlockPatch.CostumeComplete:82", 2d,
                        $"RecipeUnlockPatch.CostumeComplete: returns false (line 82) - inputs (p={p}, db={db})");
                }

                return false;
            }
        }

        var names = new List<string>();
        foreach (string prefab in new[]
                     { CostumeItems.HelmetName, CostumeItems.ChestName, CostumeItems.LegsName, CostumeItems.ClubName })
        {
            GameObject go = db.GetItemPrefab(prefab);
            ItemDrop drop = go != null ? go.GetComponent<ItemDrop>() : null;
            names.Add(drop != null ? drop.m_itemData.m_shared.m_name : null);
        }

        HashSet<string> known = Known(p);
        bool all = AllKnown(names, known);
        string missing = all
            ? ""
            : string.Join(", ",
                names.FindAll(n => n == null || known == null || !known.Contains(n))
                    .ConvertAll(n => n ?? "(item missing)").ToArray());
        if (missing != _lastMissing) // asked by every tooltip frame: log only changes
        {
            _lastMissing = missing;
            ModLog.Verbose("RecipeUnlockPatch: costume " + (all ? "complete" : "not complete") + " for " +
                           p.GetPlayerName() + (all ? "" : " - not known yet: " + missing));
        }

        {
            bool costumeComplete = all;
            if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.CostumeComplete:108", 2d))
            {
                ModLog.Every("RecipeUnlockPatch.CostumeComplete:108", 2d,
                    $"RecipeUnlockPatch.CostumeComplete: returns {costumeComplete} (line 108)");
            }

            return costumeComplete;
        }
    }

    /// Pure rule: a recipe is discovered when any of its materials is known. Expected outcome: true for one known
    /// material.
    internal static bool AnyKnown(IEnumerable<string> materials, ICollection<string> known)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.AnyKnown", 2d))
        {
            ModLog.Every("RecipeUnlockPatch.AnyKnown", 2d,
                $"RecipeUnlockPatch.AnyKnown(materials={materials}, known={known})");
        }

        if (materials == null || known == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.AnyKnown:117", 2d))
                {
                    ModLog.Every("RecipeUnlockPatch.AnyKnown:117", 2d,
                        $"RecipeUnlockPatch.AnyKnown: returns false (line 117) - inputs (materials={materials}, " +
                        $"known={known})");
                }

                return false;
            }
        }

        foreach (string m in materials)
        {
            if (m != null && known.Contains(m))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.AnyKnown:124", 2d))
                    {
                        ModLog.Every("RecipeUnlockPatch.AnyKnown:124", 2d,
                            $"RecipeUnlockPatch.AnyKnown: returns true (line 124) - inputs (materials={materials}, " +
                            $"known={known})");
                    }

                    return true;
                }
            }
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.AnyKnown:128", 2d))
            {
                ModLog.Every("RecipeUnlockPatch.AnyKnown:128", 2d,
                    $"RecipeUnlockPatch.AnyKnown: returns false (line 128) - inputs (materials={materials}, " +
                    $"known={known})");
            }

            return false;
        }
    }

    internal static void Postfix(Player __instance, Recipe piece, bool discover, ref bool __result)
    {
        if (!discover || piece == null || piece.m_item == null || !Ours.Contains(piece.m_item.name) ||
            piece.m_resources == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.Postfix:136", 2d))
                {
                    ModLog.Every("RecipeUnlockPatch.Postfix:136", 2d,
                        $"RecipeUnlockPatch.Postfix: returns (line 136) - inputs (__instance={__instance}, " +
                        $"piece={piece}, discover={discover}, __result={__result})");
                }

                return;
            }
        }

        bool costume = CostumePieces.Contains(piece.m_item.name);
        if (__result && !costume)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("RecipeUnlockPatch.Postfix:142", 2d))
                {
                    ModLog.Every("RecipeUnlockPatch.Postfix:142", 2d,
                        $"RecipeUnlockPatch.Postfix: returns (line 142) - inputs (__instance={__instance}, " +
                        $"piece={piece}, discover={discover}, __result={__result})");
                }

                return;
            }
        }

        HashSet<string> known = Known(__instance);
        var names = new List<string>();
        foreach (Piece.Requirement r in piece.m_resources)
        {
            if (r != null && r.m_resItem != null)
            {
                names.Add(r.m_resItem.m_itemData.m_shared.m_name);
            }
        }

        bool any = AnyKnown(names, known);
        bool before = __result;
        if (costume)
        {
            bool worn = CostumeUnlock.WornOnce(__instance);
            __result = CostumeUnlockRules.Discoverable(before, any, worn);
            if (!__result && (before || any) && Held.Add(piece.m_item.name))
            {
                ModLog.Verbose("RecipeUnlockPatch: " + piece.m_item.name + " held back for " +
                               __instance.GetPlayerName() + " - the slippers were never equipped (T-201; game " +
                               before + ", a material known " + any + ")");
            }

            if (__result)
            {
                Held.Remove(piece.m_item.name);
            }
        }
        else if (any)
        {
            __result = true;
        }

        if (__result && !before && Logged.Add(piece.m_item.name))
        {
            ModLog.Verbose("RecipeUnlockPatch: " + piece.m_item.name + " discovered by " + __instance.GetPlayerName() +
                           " (knows " + string.Join(", ", names.FindAll(known.Contains)) + " of " +
                           string.Join(", ", names) + ")");
        }
    }
}
