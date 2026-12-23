// CostumeMenuData.cs - D-080 game side of the F6 Costume tab: the three costume pieces, the set and the Troll ...

using System.Collections.Generic;
using System.Globalization;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Presentation.Hub.Pages;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Integrations.Unity;
using SteveTheTroll.Ui;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Presentation.Hub.ViewModels;

/// <summary>
///     D-080 game side of the F6 Costume tab: the three costume pieces, the set and the Troll Club read from ObjectDB /
///     the local player, and the 3D model (bundle prefab CostumeViewer: the whole mascot standing, static meshes made
///     by Unity's CostumeBuild).
/// </summary>
internal static class CostumeMenuData
{
    private const int NextQuality = 2;
    private const float Percent = 100f;

    private const string ViewerPrefab = BundleAssets.CostumeViewer;

    /// Expected outcome: the costume's data, or null before a world is loaded / when the items are missing (logged).
    internal static CostumeData Read()
    {
        ObjectDB db = ObjectDB.instance;
        if (db == null)
        {
            ModLog.Verbose($"CostumeMenuData: no ObjectDB yet - no Costume tab (tick {Environment.TickCount})");
            return null;
        }

        if (!RecipeUnlockPatch.CostumeComplete(Player.m_localPlayer, db))
        {
            ModLog.Verbose(
                $"CostumeMenuData: not all 4 costume items crafted yet - no Costume tab (D-088) " +
                $"(tick {Environment.TickCount})");
            return null;
        }

        var d = new CostumeData
        {
            SetName = Loc.T("stevethetroll_se_set"),
            SetDescription = Loc.T("stevethetroll_se_set_tooltip"),
            SetSize = CostumeItems.SetSize
        };
        Player p = Player.m_localPlayer;
        AddPiece(d, db, p, CostumeItems.HelmetName, "stevethetroll_details_slot_helmet");
        AddPiece(d, db, p, CostumeItems.ChestName, "stevethetroll_details_slot_chest");
        AddPiece(d, db, p, CostumeItems.LegsName, "stevethetroll_details_slot_legs");
        if (d.Pieces.Count == 0)
        {
            ModLog.Warn(
                $"CostumeMenuData: no costume item in ObjectDB - no Costume tab (tick {Environment.TickCount})");
            return null;
        }

        d.SetWorn = p != null
            ? (int)AccessTools.Method(typeof(Humanoid), "GetSetCount").Invoke(p, new object[] { CostumeItems.SetName })
            : 0; // private in 1.0.20
        AddSetEffects(d);
        AddClub(d, db);
        ModLog.Verbose("CostumeMenuData: " + d);
        return d;
    }

    private static void AddSetEffects(CostumeData d)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeMenuData.AddSetEffects", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeMenuData.AddSetEffects", RuleLog.StatusSeconds, $"CostumeMenuData.AddSetEffects(d={d})");
        }

        d.SetEffects.Add(string.Format(Loc.T("stevethetroll_set_move"), (CostumeItems.SetSpeed * Percent).ToString("0", CultureInfo.InvariantCulture)));
        d.SetEffects.Add(string.Format(Loc.T("stevethetroll_set_carry"),
            (CostumeItems.SetCarryPercent * Percent).ToString("0", CultureInfo.InvariantCulture)));
        d.SetEffects.Add(string.Format(Loc.T("stevethetroll_set_stamina"),
            (CostumeItems.SetStamina * Percent).ToString("0", CultureInfo.InvariantCulture)));
        d.SetEffects.Add(string.Format(Loc.T("stevethetroll_set_trolls"), CostumeItems.SetTrollLimit));
        d.SetEffects.Add(string.Format(Loc.T("stevethetroll_set_stagger"),
            (CostumeItems.SetStaggerResistance * Percent).ToString("0", CultureInfo.InvariantCulture))); // D-125
    }

    // The club's name, damage and recipe (nothing when the club is not in the ObjectDB).
    private static void AddClub(CostumeData d, ObjectDB db)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeMenuData.AddClub", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeMenuData.AddClub", RuleLog.StatusSeconds, $"CostumeMenuData.AddClub(d={d}, db={db})");
        }

        ItemDrop club = Drop(db, CostumeItems.ClubName);
        if (club != null)
        {
            ItemDrop.ItemData.SharedData s = club.m_itemData.m_shared;
            d.ClubName = Loc.T(s.m_name.TrimStart('$'));
            d.ClubDescription = Loc.T(s.m_description.TrimStart('$'));
            d.ClubBlunt = s.m_damages.m_blunt;
            d.ClubChop = s.m_damages.m_chop;
            d.ClubPickaxe = s.m_damages.m_pickaxe;
            d.ClubBluntPerLevel = s.m_damagesPerLevel.m_blunt;
            d.ClubChopPerLevel = s.m_damagesPerLevel.m_chop;
            d.ClubPickaxePerLevel = s.m_damagesPerLevel.m_pickaxe;
            d.ClubMaxQuality = s.m_maxQuality;
            Recipe recipe = db.GetRecipe(club.m_itemData);
            if (recipe != null)
            {
                d.Station = recipe.m_craftingStation != null
                    ? Localization.instance.Localize(recipe.m_craftingStation.m_name)
                    : "-";
                d.StationLevel = recipe.m_minStationLevel;
                AddIngredients(d.ClubRecipe, recipe);
            }
        }
    }

    private static ItemDrop Drop(ObjectDB db, string prefab)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeMenuData.Drop", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeMenuData.Drop", RuleLog.StatusSeconds, $"CostumeMenuData.Drop(db={db}, prefab={prefab})");
        }

        GameObject go = db.GetItemPrefab(prefab);
        ItemDrop dropResult = go != null ? go.GetComponent<ItemDrop>() : null;
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeMenuData.Drop:125", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeMenuData.Drop:104", RuleLog.StatusSeconds,
                $"CostumeMenuData.Drop: returns {dropResult}");
        }

        return dropResult;
    }

    private static void AddPiece(CostumeData d, ObjectDB db, Player p, string prefab, string slotKey)
    {
        ItemDrop drop = Drop(db, prefab);
        if (drop == null)
        {
            ModLog.Warn("CostumeMenuData: item " + prefab + " missing");
            return;
        }

        ItemDrop.ItemData.SharedData s = drop.m_itemData.m_shared;
        var piece = new CostumeData.Piece
        {
            Name = Loc.T(s.m_name.TrimStart('$')),
            SlotKey = slotKey,
            Armor = s.m_armor,
            ArmorPerLevel = s.m_armorPerLevel,
            MaxQuality = s.m_maxQuality
        };
        if (p != null)
        {
            foreach (ItemDrop.ItemData it in p.GetInventory().GetEquippedItems())
            {
                if (it.m_shared.m_name == s.m_name)
                {
                    piece.WornQuality = it.m_quality;
                }
            }
        }

        Recipe recipe = db.GetRecipe(drop.m_itemData);
        AddIngredients(piece.Recipe, recipe);
        d.Pieces.Add(piece);
        if (d.Station.Length == 0 && recipe != null && recipe.m_craftingStation != null)
        {
            d.Station = Localization.instance.Localize(recipe.m_craftingStation.m_name);
            d.StationLevel = recipe.m_minStationLevel;
        }
    }

    // The recipe's resources as localized ingredients (nothing for a null recipe).
    internal static void AddIngredients(List<SlipperData.Ingredient> into, Recipe recipe)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeMenuData.AddIngredients", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeMenuData.AddIngredients", RuleLog.StatusSeconds,
                $"CostumeMenuData.AddIngredients(into={into}, recipe={recipe})");
        }

        if (recipe != null)
        {
            foreach (Piece.Requirement r in recipe.m_resources)
            {
                if (r != null && r.m_resItem != null)
                {
                    into.Add(new SlipperData.Ingredient(
                        Localization.instance.Localize(r.m_resItem.m_itemData.m_shared.m_name), r.GetAmount(1),
                        r.GetAmount(NextQuality)));
                }
            }
        }
    }

    /// The viewer's model maker. Expected outcome: a copy of the bundle's standing mascot, or null (logged).
    internal static GameObject MakeModel(string id)
    {
        if (id != ModelKyPages.CostumeModel)
        {
            ModLog.Warn("CostumeMenuData: unknown viewer model '" + id + "'");
            return null;
        }

        GameObject prefab = BundleAssets.Load<GameObject>(ViewerPrefab);
        if (prefab == null)
        {
            ModLog.Warn("CostumeMenuData: '" + ViewerPrefab + "' not in the bundle");
            return null;
        }

        GameObject copy = Object.Instantiate(prefab);
        copy.name = "SteveTheTroll_ViewerCostume";
        copy.SetActive(true);
        ModLog.Verbose("CostumeMenuData: viewer model with " + copy.GetComponentsInChildren<Renderer>(true).Length +
                       " renderer(s)");
        GameObject makeModel = copy;
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeMenuData.MakeModel:216", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeMenuData.MakeModel:179", RuleLog.StatusSeconds,
                $"CostumeMenuData.MakeModel: returns {makeModel}");
        }

        return makeModel;
    }
}
