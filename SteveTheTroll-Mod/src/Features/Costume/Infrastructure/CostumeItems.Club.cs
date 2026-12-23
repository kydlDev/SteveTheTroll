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
    private const float ColorChannel = 255f;
    private const int BestQuality = 4;
    private const int TwoPieces = 2;
    private const int ThistlesNeeded = 10;
    private const int WoodPerUpgrade = 5;

    private static bool AddClub()
    {
        GameObject part = Part(BundleAssets.ClubParts, "attach/model");
        if (part == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.AddClub:25", RuleLog.StatusSeconds))
            {
                ModLog.Every("CostumeItems.AddClub:25", RuleLog.StatusSeconds,
                    $"CostumeItems.AddClub: returns false (tick {Environment.TickCount})");
            }

            return false;
        }

        var cfg = new ItemSpec
        {
            Name = "$stevethetroll_club",
            Description = "$stevethetroll_club_desc",
            CraftingStation = "piece_workbench",
            MinStationLevel = 1
        };
        cfg.AddRequirement("RoundLog", WoodNeeded, WoodPerUpgrade); // D-071: core wood
        cfg.AddRequirement("FineWood", WoodNeeded, WoodPerUpgrade);
        cfg.AddRequirement("Thistle", ThistlesNeeded);
        cfg.AddRequirement("TrollHide", TwoPieces);
        Icon(cfg, BundleAssets.TrollClubIcon);
        ClonedItem item = ItemKit.Clone(ClubName, "SledgeIron", cfg);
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

        // the sledge's own meshes go (trail / effects / colliders stay), ours comes in
        int hidden = 0;
        foreach (MeshRenderer mr in attach.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr.GetComponent<ParticleSystem>() != null)
            {
                continue;
            }

            Object.DestroyImmediate(mr.GetComponent<MeshFilter>(), true);
            Object.DestroyImmediate(mr, true);
            hidden++;
        }

        GameObject model = Object.Instantiate(part, attach, false);
        model.name = "stt_club_model";
        model.AddComponent<ClubPose>();
        ItemDrop.ItemData.SharedData s = item.ItemDrop.m_itemData.m_shared;
        HitData.DamageTypes v = s.m_damages;
        s.m_damages = new HitData.DamageTypes { m_blunt = ClubBlunt, m_chop = ClubChop, m_pickaxe = ClubPickaxe };
        s.m_damagesPerLevel = new HitData.DamageTypes
        {
            m_blunt = ClubBluntPerLevel,
            m_chop = ClubChopPerLevel,
            m_pickaxe = ClubPickaxePerLevel
        };
        float knock = s.m_attackForce;
        s.m_attackForce = knock * ClubKnockbackFactor;
        s.m_maxQuality = MaxQuality;
        s.m_toolTier = Mathf.Max(s.m_toolTier, TwoPieces); // mines copper / tin / silver like an iron pickaxe
        float slow = s.m_movementModifier;
        s.m_movementModifier = 0f; // D-081 (user: 'no slowing down' - the sledge's -15 %)
        float dur = s.m_maxDurability;
        s.m_maxDurability = ClubDurability; // D-082 (user: 'club durability, set that to 500')
        string secondary = ClubSecondary(s);
        bool added = ItemKit.Publish("club", item, cfg, KyKind.Item);
        SlipperUpgradeCostPatch.Track(ClubName, BestQuality);
        ModLog.Verbose("CostumeItems: " + ClubName + " (from SledgeIron) added " + added + ": sledge meshes removed " +
                       hidden + ", damage blunt " + s.m_damages.m_blunt + " chop " + s.m_damages.m_chop
                       + " pickaxe " + s.m_damages.m_pickaxe + " (+" + ClubBluntPerLevel + "/" + ClubChopPerLevel +
                       "/" + ClubPickaxePerLevel + "), vanilla blunt " + v.m_blunt + ", knockback " + knock + " -> " +
                       s.m_attackForce
                       + ", secondary " + secondary + ", durability " + dur + " -> " + s.m_maxDurability +
                       ", movement " + (slow * Percent).ToString("0", CultureInfo.InvariantCulture) + " % -> 0 %, stagger x" +
                       (s.m_attack != null ? s.m_attack.m_staggerMultiplier.ToString("F2", CultureInfo.InvariantCulture) : "?") + ", tool tier " +
                       s.m_toolTier + ", skill " + s.m_skillType + ", two-handed " +
                       (s.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon));
        ModLog.Check("CostumeItems: club blunt at quality 4", s.m_damages.m_blunt + s.m_damagesPerLevel.m_blunt * UpgradesToBest,
            ColorChannel, CheckTolerance, "");
        ModLog.Check("CostumeItems: club chop at quality 4", s.m_damages.m_chop + s.m_damagesPerLevel.m_chop * UpgradesToBest, 110f,
            CheckTolerance, "");
        ModLog.Check("CostumeItems: club pickaxe at quality 4",
            s.m_damages.m_pickaxe + s.m_damagesPerLevel.m_pickaxe * UpgradesToBest, BestPickaxe, CheckTolerance, "");
        bool addClub = added;
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.AddClub:103", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeItems.AddClub:103", RuleLog.StatusSeconds,
                $"CostumeItems.AddClub: returns {addClub}");
        }

        return addClub;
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
        string d = a.m_attackAnimation + " (" + a.m_attackType + ", range " + a.m_attackRange.ToString("F1", CultureInfo.InvariantCulture) +
                   " m, angle " + a.m_attackAngle.ToString("F0", CultureInfo.InvariantCulture) + " deg, damage x" + a.m_damageMultiplier
                   + ", stamina " + a.m_attackStamina.ToString("F0", CultureInfo.InvariantCulture) + ", from " + ClubSecondaryFrom + "'s " +
                   from.m_attackAnimation + " x" + from.m_attackChainLevels + ")";
        ModLog.Check("CostumeItems: club secondary damage multiplier", a.m_damageMultiplier, ClubSecondaryDamage, CheckTolerance,
            "x");
        string clubSecondary = d;
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.ClubSecondary:141", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeItems.ClubSecondary:141", RuleLog.StatusSeconds,
                $"CostumeItems.ClubSecondary: returns {clubSecondary}");
        }

        return clubSecondary;
    }
}
