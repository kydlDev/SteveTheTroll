// CostumeItems.Club.cs - The Troll Club half of CostumeItems (split out so the class stays under the size limit)

using System.Globalization;
using System;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Integrations.KydlCore;
using SteveTheTroll.Integrations.Unity;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Costume.Infrastructure;

/// <summary>The Troll Club half of CostumeItems (split out so the class stays under the size limit).</summary>
internal static partial class CostumeItems
{
    private const double BestPickaxe = 110d;
    private const int WoodNeeded = 15;

    private const double CheckTolerance = 0.001;
    private const float BestBlunt = 255f;
    private const float BestChop = 110f;
    private const int BestQuality = 4;
    private const int IronToolTier = 2;
    private const int HidesNeeded = 2;
    private const int ThistlesNeeded = 10;
    private const int WoodPerUpgrade = 5;

    private static bool AddClub()
    {
        GameObject part = Part(BundleAssets.ClubParts, "attach/model");
        if (part == null)
        {
            return RuleLog.Decision("CostumeItems.AddClub.NoModel", false);
        }

        ItemSpec recipe = ClubRecipe();
        ClonedItem item = ItemKit.Clone(ClubName, "SledgeIron", recipe);
        if (item.ItemPrefab == null || item.ItemDrop == null)
        {
            ModLog.Error($"CostumeItems: could not clone SledgeIron for the club (tick {Environment.TickCount})");
            return false;
        }

        Transform attach = item.ItemPrefab.transform.Find("attach");
        if (attach == null)
        {
            ModLog.Error($"CostumeItems: SledgeIron has no 'attach' child - no club (tick {Environment.TickCount})");
            return false;
        }

        int hidden = SwapClubMeshes(attach, part);
        ItemDrop.ItemData.SharedData club = item.ItemDrop.m_itemData.m_shared;
        string changes = SetClubStats(club);
        string secondary = ClubSecondary(club);
        bool added = ItemKit.Publish("club", item, recipe, KyKind.Item);
        SlipperUpgradeCostPatch.Track(ClubName, BestQuality);
        ModLog.Verbose($"CostumeItems: {ClubName} (from SledgeIron) added {added}: {hidden} sledge mesh(es) removed, " +
                       $"{changes}, secondary {secondary}");
        CheckBestClub(club);
        return RuleLog.Decision("CostumeItems.AddClub", added);
    }

    // What the club costs and where it is made.
    private static ItemSpec ClubRecipe()
    {
        var recipe = new ItemSpec
        {
            Name = "$stevethetroll_club",
            Description = "$stevethetroll_club_desc",
            CraftingStation = "piece_workbench",
            MinStationLevel = 1
        };
        recipe.AddRequirement("RoundLog", WoodNeeded, WoodPerUpgrade); // D-071: core wood
        recipe.AddRequirement("FineWood", WoodNeeded, WoodPerUpgrade);
        recipe.AddRequirement("Thistle", ThistlesNeeded);
        recipe.AddRequirement("TrollHide", HidesNeeded);
        Icon(recipe, BundleAssets.TrollClubIcon);
        ModLog.Verbose($"CostumeItems.ClubRecipe: made at {recipe.CraftingStation}");
        return recipe;
    }

    // The sledge's own meshes go (trail, effects and colliders stay), the club's model comes in. Returns how many went.
    private static int SwapClubMeshes(Transform attach, GameObject part)
    {
        int hidden = 0;
        foreach (MeshRenderer mesh in attach.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mesh.GetComponent<ParticleSystem>() != null)
            {
                continue;
            }

            Object.DestroyImmediate(mesh.GetComponent<MeshFilter>(), true);
            Object.DestroyImmediate(mesh, true);
            hidden++;
        }

        GameObject model = Object.Instantiate(part, attach, false);
        model.name = "stt_club_model";
        model.AddComponent<ClubPose>();
        ModLog.Verbose($"CostumeItems.SwapClubMeshes: {hidden} mesh(es) of the sledge removed, {model.name} added");
        return hidden;
    }

    // Damage, knockback, durability and speed of the club; returns a text with the sledge's values and the new ones.
    private static string SetClubStats(ItemDrop.ItemData.SharedData club)
    {
        string before = StatsText(club);
        club.m_damages = new HitData.DamageTypes { m_blunt = ClubBlunt, m_chop = ClubChop, m_pickaxe = ClubPickaxe };
        club.m_damagesPerLevel = new HitData.DamageTypes
        {
            m_blunt = ClubBluntPerLevel,
            m_chop = ClubChopPerLevel,
            m_pickaxe = ClubPickaxePerLevel
        };
        club.m_attackForce *= ClubKnockbackFactor;
        club.m_maxQuality = MaxQuality;
        club.m_toolTier = Mathf.Max(club.m_toolTier, IronToolTier); // mines copper, tin and silver
        club.m_movementModifier = 0f; // D-081 (user: 'no slowing down' - the sledge's -15 %)
        club.m_maxDurability = ClubDurability; // D-082 (user: 'club durability, set that to 500')
        string changes = $"sledge {before} -> club {StatsText(club)}";
        ModLog.Verbose($"CostumeItems.SetClubStats: {changes}");
        return changes;
    }

    private static string StatsText(ItemDrop.ItemData.SharedData item)
    {
        string slower = (item.m_movementModifier * Percent).ToString("0", CultureInfo.InvariantCulture);
        string text = $"(blunt {item.m_damages.m_blunt}, chop {item.m_damages.m_chop}, pickaxe " +
                      $"{item.m_damages.m_pickaxe}, knockback {item.m_attackForce}, durability " +
                      $"{item.m_maxDurability}, movement {slower} %, tool tier {item.m_toolTier}, skill " +
                      $"{item.m_skillType})";
        ModLog.Verbose($"CostumeItems.StatsText: {text}");
        return text;
    }

    // The damage of a club of the best quality is the one that was asked for.
    private static void CheckBestClub(ItemDrop.ItemData.SharedData club)
    {
        ModLog.Check("CostumeItems: club blunt at quality 4",
            club.m_damages.m_blunt + club.m_damagesPerLevel.m_blunt * UpgradesToBest, BestBlunt, CheckTolerance, "");
        ModLog.Check("CostumeItems: club chop at quality 4",
            club.m_damages.m_chop + club.m_damagesPerLevel.m_chop * UpgradesToBest, BestChop, CheckTolerance, "");
        ModLog.Check("CostumeItems: club pickaxe at quality 4",
            club.m_damages.m_pickaxe + club.m_damagesPerLevel.m_pickaxe * UpgradesToBest, BestPickaxe, CheckTolerance,
                "");
    }

    /// D-114: the club's secondary attack = a clone of the Battleaxe's primary (horizontal, wide arc), one swing (no
    /// chain), damage x ClubSecondaryDamage; the club's own hit / trail effects stay (blunt sounds, not the axe's).
    /// Expected outcome: a short description ("none" when the Battleaxe is missing - the club then keeps no secondary
    /// attack).
    private static string ClubSecondary(ItemDrop.ItemData.SharedData club)
    {
        GameObject axe = KyPrefabs.Get(ClubSecondaryFrom);
        ItemDrop drop = axe != null ? axe.GetComponent<ItemDrop>() : null;
        Attack from = drop != null ? drop.m_itemData.m_shared.m_attack : null;
        if (from == null)
        {
            ModLog.Warn("CostumeItems: " + ClubSecondaryFrom + " not found - the Troll Club has no secondary attack");
            return "none";
        }

        Attack a = from.Clone();
        Attack own = club.m_attack;
        a.m_attackAnimation = ClubSecondaryAnimation;
        a.m_attackChainLevels = 1;
        a.m_damageMultiplier = ClubSecondaryDamage;
        if (own != null)
        {
            a.m_hitEffect = own.m_hitEffect;
            a.m_hitTerrainEffect = own.m_hitTerrainEffect;
            a.m_startEffect = own.m_startEffect;
            a.m_triggerEffect = own.m_triggerEffect;
            a.m_trailStartEffect = own.m_trailStartEffect;
        }

        club.m_secondaryAttack = a;
        string d = a.m_attackAnimation + " (" + a.m_attackType + ", range "
            + a.m_attackRange.ToString("F1", CultureInfo.InvariantCulture) +
                   " m, angle " + a.m_attackAngle.ToString("F0", CultureInfo.InvariantCulture) + " deg, damage x"
                       + a.m_damageMultiplier
                   + ", stamina " + a.m_attackStamina.ToString("F0", CultureInfo.InvariantCulture) + ", from "
                       + ClubSecondaryFrom + "'s " +
                   from.m_attackAnimation + " x" + from.m_attackChainLevels + ")";
        ModLog.Check("CostumeItems: club secondary damage multiplier", a.m_damageMultiplier, ClubSecondaryDamage,
            CheckTolerance,
            "x");
        string clubSecondary = d;
        if (RuleLog.Due("CostumeItems.ClubSecondary:141", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.ClubSecondary:141", RuleLog.StatusSeconds,
                $"CostumeItems.ClubSecondary: returns {clubSecondary}");
        }

        return clubSecondary;
    }
}
