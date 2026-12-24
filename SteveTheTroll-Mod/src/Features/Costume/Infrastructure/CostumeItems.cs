// CostumeItems.cs - T-009d (D-069 .. D-072, D-075): the troll mascot costume (helmet, chest, legs) and the ...

using System;
using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using SteveTheTroll.Bootstrap;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Integrations.KydlCore;
using SteveTheTroll.Integrations.Unity;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Costume.Infrastructure;

/// <summary>
///     T-009d (D-069 .. D-072, D-075): the troll mascot costume (helmet, chest, legs) and the Troll Club, cloned from
///     vanilla items so equipping, animations and networking stay the game's own. Their worn look is replaced by our
///     parts from the bundle (Unity menu SteveTheTroll > Costume > Build costume parts, D-074). Helmet: cloned from
///     HelmetTrollLeather, child "attach" = CostumeHelmetParts/attach (rigid, on Helmet_attach), hair and beard hidden.
///     Chest: cloned from ArmorTrollLeatherChest, child "attach_skin" = CostumeChestParts/attach_skin (skinned, the
///     game swaps in the wearer's bones). Legs: cloned from ArmorTrollLeatherLegs, child "attach_skin" =
///     CostumeLegsParts/attach_skin (no feet of its own: the player's own legs show, see CostumeBareFeet; formerly
///     hidden while the slippers are worn). Club: cloned from SledgeIron (two-handed slam, knockback, stagger), the
///     meshes under "attach" swapped for ClubParts/attach/model. Ground look (D-080): the helmet shows our head, chest
///     and legs our laid-down suit and trousers, the club our trunk; our icons (scripts/costume_icon.py). Armor pieces:
///     20 armor +5 per quality, max quality 4, recipe as the slippers (5 TrollHide, 4 DeerHide, 6 Blueberries,
///     workbench 1, every upgrade 2 TrollHide + 2 Blueberries). Club: 70 blunt + 30 chop + 30 pickaxe, +10 / +5 / +5
///     per quality, max quality 4, knockback x1.5, workbench 1, 15 RoundLog + 15 FineWood + 10 Thistle + 2 TrollHide,
///     every upgrade 5 RoundLog + 5 FineWood. The vanilla troll-leather set bonus is replaced by ours (D-076, set
///     'Steve The Troll' with the slippers).
/// </summary>
internal static partial class CostumeItems
{
    private const double BestArmor = 35d;

    private const int UpgradesToBest = 3;
    private const int BerriesNeeded = 6;
    private const int PieceCount = 4;
    private const float StaggerResistance = 0.75f;
    private const float Percent = 100f;

    internal const string HelmetName = "STT_CostumeHelmet",
        ChestName = "STT_CostumeChest",
        LegsName = "STT_CostumeLegs",
        ClubName = "STT_TrollClub";

    internal const float Armor = 20f;
    internal const float ArmorPerLevel = 5f;

    internal const int MaxQuality = 4;

    // D-113 (user 2026-10-28): 150 blunt + 50 chop + 50 pickaxe, +35 / +20 / +20 per upgrade -> 255 / 110 / 110 at
    // quality 4
    internal const float ClubBlunt = 150f,
        ClubChop = 50f,
        ClubPickaxe = 50f,
        ClubBluntPerLevel = 35f,
        ClubChopPerLevel = 20f,
        ClubPickaxePerLevel = 20f;

    internal const float ClubKnockbackFactor = 1.5f;

    /// D-114 (user 2026-10-28: "2nd attack ... similar to the swipe attack of the troll, does 2x dmg"; chose: reuse the
    /// battleaxe swing): the secondary attack is the iron Battleaxe's wide horizontal swing (one swing, first clip of
    /// its chain) at ClubSecondaryDamage x damage.
    internal const string ClubSecondaryFrom = "Battleaxe";

    internal const string ClubSecondaryAnimation = "battleaxe_attack0";

    internal const float ClubSecondaryDamage = 2f;
    internal const float ClubDurability = 500f;

    /// D-076: the set "Steve The Troll" = helmet + chest + legs + Fluffy Slippers (the game counts the utility slot in
    /// a set).
    internal const string SetName = "stevethetroll_set";

    internal const int SetSize = 4;
    internal const string SetEffectName = "SE_STT_SteveTheTroll";
    internal const float SetSpeed = 0.5f; // run 50 % faster

    internal const float
        SetCarryPercent = 0.25f; // D-112: carry weight x 1.25 of the TOTAL (Megingjord included; SetCarryPatch)

    internal const int SetTrollLimit = 5;

    internal const float
        SetStaggerResistance =
            BreakRules.SetStaggerResistance; // D-125: 75 % less stagger (SE_Stats.m_staggerModifier -0.75)

    internal const float
        SetStamina = -0.5f; // D-077: -50 % stamina use (run, jump, attack, block, dodge, swim, sneak, tools)

    private static StatusEffect _set;

    /// Expected outcome: the items are queued for when the vanilla prefabs exist (returns true once subscribed).
    private static bool _added;

    /// The set effect's name hash (0 until added); the taming limit reads it (TrollTaming.TrollLimit).
    internal static int SetEffectHash => _set != null ? _set.NameHash() : 0;

    internal static int LegsHash { get; private set; }

    internal static bool Install()
    {
        KyPrefabs.WhenVanillaAvailable(Add);
        ModLog.Verbose(
            $"CostumeItems: waiting for vanilla prefabs (HelmetTrollLeather, ArmorTrollLeatherChest, " +
            $"ArmorTrollLeatherLegs, SledgeIron) (tick {Environment.TickCount})");
        if (RuleLog.Due("CostumeItems.Install:107", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.Install:107", RuleLog.StatusSeconds,
                $"CostumeItems.Install: returns true (tick {Environment.TickCount})");
        }

        return true;
    }

    private static void Add()
    {
        if (_added)
        {
            if (RuleLog.Due("CostumeItems.Add:122", RuleLog.StatusSeconds))
            {
                RuleLog.Every("CostumeItems.Add:122", RuleLog.StatusSeconds,
                    $"CostumeItems.Add: returns (tick {Environment.TickCount})");
            }

            return;
        }

        _added = true;
        if (Plugin.Bundle == null)
        {
            ModLog.Error($"CostumeItems: no asset bundle - no costume items (tick {Environment.TickCount})");
            return;
        }

        _set = SetEffect();
        int ok = 0;
        if (AddArmor(HelmetName, "HelmetTrollLeather", "stevethetroll_costume_helmet", BundleAssets.CostumeHelmetParts,
                "attach", ItemDrop.ItemData.ItemType.Helmet))
        {
            ok++;
        }

        if (AddArmor(ChestName, "ArmorTrollLeatherChest", "stevethetroll_costume_chest", BundleAssets.CostumeChestParts,
                "attach_skin", ItemDrop.ItemData.ItemType.Chest))
        {
            ok++;
        }

        if (AddArmor(LegsName, "ArmorTrollLeatherLegs", "stevethetroll_costume_legs", BundleAssets.CostumeLegsParts,
                "attach_skin", ItemDrop.ItemData.ItemType.Legs))
        {
            ok++;
        }

        if (AddClub())
        {
            ok++;
        }

        LegsHash = LegsName.GetStableHashCode();
        if (SlipperItem.Shared != null)
        {
            SlipperItem.Shared.m_setName = SetName;
            SlipperItem.Shared.m_setSize = SetSize;
            SlipperItem.Shared.m_setStatusEffect = _set;
        }
        else
        {
            ModLog.Warn(
                $"CostumeItems: slippers not added yet - they are not part of the set (tick {Environment.TickCount})");
        }

        ModLog.Info("CostumeItems: " + ok + "/4 items added (helmet, chest, legs, club), set '" + SetName + "' of " +
                    SetSize + " with " + SetEffectName + " (slippers in the set " + (SlipperItem.Shared != null) + ")");
        ModLog.Check("CostumeItems: items added", ok, PieceCount, 0, "");
    }

    private static string IconOf(ItemDrop.ItemData.ItemType type)
    {
        if (RuleLog.Due("CostumeItems.IconOf", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.IconOf", RuleLog.StatusSeconds, $"CostumeItems.IconOf(type={type})");
        }

        string lowerIcon = type == ItemDrop.ItemData.ItemType.Chest
            ? BundleAssets.CostumeChestIcon
            : BundleAssets.CostumeLegsIcon;
        string icon = type == ItemDrop.ItemData.ItemType.Helmet ? BundleAssets.CostumeHelmetIcon : lowerIcon;
        if (RuleLog.Due("CostumeItems.IconOf:191", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.IconOf:191", RuleLog.StatusSeconds, $"CostumeItems.IconOf: returns {icon}");
        }

        return icon;
    }

    /// Our icon from the bundle (rendered by scripts/costume_icon.py); the vanilla icon stays when it is missing.
    private static void Icon(ItemSpec cfg, string name)
    {
        Sprite icon = BundleAssets.Load<Sprite>(name);
        if (icon != null)
        {
            cfg.Icons = new[] { icon };
        }
        else
        {
            ModLog.Warn("CostumeItems: icon '" + name + "' not in the bundle - the vanilla icon stays");
        }
    }

    /// D-076: "Steve The Troll" - the set effect (all 3 costume pieces + the Fluffy Slippers): run 50 % faster, carry
    /// 25 % more (D-112, SetCarryPatch), up to SetTrollLimit tamed trolls (TrollTaming.TrollLimit). Registered with
    /// KydlCore (KyStatusEffects); shown with its own icon.
    private static StatusEffect SetEffect()
    {
        SE_Stats se = ScriptableObject.CreateInstance<SE_Stats>();
        se.name = SetEffectName;
        se.m_name = "$stevethetroll_se_set";
        se.m_tooltip = "$stevethetroll_se_set_tooltip";
        se.m_icon = BundleAssets.Load<Sprite>(BundleAssets.SetIcon);
        se.m_speedModifier = SetSpeed;
        se.m_addMaxCarryWeight = 0f; // D-112: a percentage of the total instead (SetCarryPatch)
        // D-077 (user: "-50% stamina usage"): every stamina use of the player halves
        se.m_runStaminaDrainModifier = SetStamina;
        se.m_jumpStaminaUseModifier = SetStamina;
        se.m_attackStaminaUseModifier = SetStamina;
        se.m_blockStaminaUseModifier = SetStamina;
        se.m_dodgeStaminaUseModifier = SetStamina;
        se.m_swimStaminaUseModifier = SetStamina;
        se.m_sneakStaminaUseModifier = SetStamina;
        se.m_homeItemStaminaUseModifier = SetStamina;
        se.m_staggerModifier =
            // D-125 (user: "stagger resistance 75%"): the game adds damage x modifier (SEMan.ModifyStagger) and shows
            // the tooltip line
            -SetStaggerResistance;
        bool added = KyStatusEffects.Add(se);
        ModLog.Verbose("CostumeItems: set effect " + SetEffectName + " added " + added + " (icon " +
                       (se.m_icon != null) + ", speed +" + SetSpeed * Percent + " %, carry +"
                       + SetCarryPercent * Percent +
                       " %, stamina use " + SetStamina * Percent + " %, trolls " + SetTrollLimit + ", stagger " +
                       (se.m_staggerModifier * Percent).ToString("0", CultureInfo.InvariantCulture) + " %)");
        ModLog.Check("CostumeItems: set stagger modifier", se.m_staggerModifier, -StaggerResistance, CheckTolerance,
            "");
        ModLog.Check("CostumeItems: set effect registered", added ? 1 : 0, 1, 0, "");
        return se;
    }

    private static GameObject Part(string prefab, string child)
    {
        GameObject p = BundleAssets.Load<GameObject>(prefab);
        Transform c = p != null ? p.transform.Find(child) : null;
        if (c == null)
        {
            ModLog.Error("CostumeItems: bundle part " + prefab + "/" + child + " missing (bundle has prefab " +
                         (p != null) + ")");
        }

        GameObject partResult = c != null ? c.gameObject : null;
        if (RuleLog.Due("CostumeItems.Part:260", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.Part:260", RuleLog.StatusSeconds, $"CostumeItems.Part: returns {partResult}");
        }

        return partResult;
    }

    private static bool AddArmor(string name, string basePrefab, string token, string partsPrefab, string partChild,
        ItemDrop.ItemData.ItemType type)
    {
        GameObject part = Part(partsPrefab, partChild);
        bool added = part != null && CloneArmor(name, basePrefab, token, part, partChild, type);
        if (RuleLog.Due("CostumeItems.AddArmor:276", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.AddArmor:276", RuleLog.StatusSeconds,
                $"CostumeItems.AddArmor: returns {added} - inputs (name={name}, basePrefab={basePrefab}, " +
                $"token={token}, partsPrefab={partsPrefab}, partChild={partChild}, type={type})");
        }

        return added;
    }

    // The item's recipe: the slipper recipe (SlipperItem) for every piece (D-070).
    private static ItemSpec SpecOf(string token)
    {
        var cfg = new ItemSpec
        {
            Name = "$" + token,
            Description = "$" + token + "_desc",
            CraftingStation = "piece_workbench",
            MinStationLevel = 1
        };
        cfg.AddRequirement("TrollHide", SlipperItem.TrollHideCost, SlipperItem.UpgradeCostPerItem);
        cfg.AddRequirement("DeerHide", PieceCount);
        cfg.AddRequirement("Blueberries", BerriesNeeded, SlipperItem.UpgradeCostPerItem, false);
        if (RuleLog.Due("CostumeItems.SpecOf:297", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.SpecOf:297", RuleLog.StatusSeconds,
                $"CostumeItems.SpecOf: returns {cfg} - inputs (token={token})");
        }

        return cfg;
    }

    // Clones the base item, puts our part on it and publishes it. Expected outcome: true when it was added.
    private static bool CloneArmor(string name, string basePrefab, string token, GameObject part, string partChild,
        ItemDrop.ItemData.ItemType type)
    {
        string key = token.Replace("stevethetroll_", "").Replace('_', '-');
        ItemSpec cfg = SpecOf(token);
        Icon(cfg, IconOf(type));
        ClonedItem item = ItemKit.Clone(name, basePrefab, cfg);
        bool added = false;
        if (item.ItemPrefab == null || item.ItemDrop == null)
        {
            ModLog.Error("CostumeItems: could not clone " + basePrefab + " for " + name);
        }
        else
        {
            int removed;
            GameObject mine = MountPart(item, part, partChild, out removed);
            int groundRemoved;
            GameObject ground = GroundLook(item, mine, type, name, out groundRemoved);
            string collider = FitCollider(item.ItemPrefab, ground);
            if (type == ItemDrop.ItemData.ItemType.Legs)
            {
                // 2026-11-04 (user): the costume has no shoes of its own - the legs piece must NOT carry plush feet
                // (the player's own feet show, see CostumeBareFeet)
                ModLog.Check("CostumeItems: legs have no plush feet",
                    mine.transform.Find("CostumeFeet") == null ? 1 : 0,
                    1, 0, "");
            }

            ItemDrop.ItemData.SharedData s = ArmorStats(item, type);
            added = ItemKit.Publish(key, item, cfg, KyKind.Item);
            SlipperUpgradeCostPatch.Track(name, UpgradesToBest);
            int renderers = mine.GetComponentsInChildren<Renderer>(true).Length;
            ModLog.Verbose("CostumeItems: " + name + " (" + type + ", from " + basePrefab + ") added " + added +
                           ": vanilla worn parts removed " + removed + ", vanilla ground renderers removed " +
                           groundRemoved + ", ground look " + (ground != null ? ground.name : "none") + ", " +
                           collider + ", ours '" + partChild
                           + "' with " + renderers + " renderer(s), armor " + s.m_armor + " +" + s.m_armorPerLevel +
                           "/quality, max quality " + s.m_maxQuality
                           + (type == ItemDrop.ItemData.ItemType.Helmet
                               ? ", hair " + s.m_helmetHideHair + ", beard " + s.m_helmetHideBeard
                               : ""));
            ModLog.Check("CostumeItems: " + name + " armor at quality 4", s.m_armor
                                                                          + s.m_armorPerLevel * UpgradesToBest,
                BestArmor, CheckTolerance,
                "");
        }

        if (RuleLog.Due("CostumeItems.CloneArmor:352", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.CloneArmor:352", RuleLog.StatusSeconds,
                $"CostumeItems.CloneArmor: returns {added} - inputs (name={name}, basePrefab={basePrefab}, " +
                $"token={token}, partChild={partChild}, type={type})");
        }

        return added;
    }

    // The vanilla worn parts go, our part goes on. As vanilla: attach_skin is inactive in the item (VisEquipment
    // activates its copy), a helmet's "attach" is active and is also the ground look (HelmetBronze).
    private static GameObject MountPart(ClonedItem item, GameObject part, string partChild, out int removed)
    {
        removed = StripWorn(item.ItemPrefab);
        GameObject mine = Object.Instantiate(part, item.ItemPrefab.transform, false);
        mine.name = partChild;
        mine.SetActive(partChild != "attach_skin");
        if (RuleLog.Due("CostumeItems.MountPart:369", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.MountPart:369", RuleLog.StatusSeconds,
                $"CostumeItems.MountPart: returns {mine} - removed {removed} - inputs (partChild={partChild})");
        }

        return mine;
    }

    // D-080: the vanilla ground model goes for every piece; chest / legs get our laid-down suit / trousers (bundle
    // CostumeChestGround / CostumeLegsGround), the helmet shows its 'attach' head. Expected outcome: the ground look.
    private static GameObject GroundLook(ClonedItem item, GameObject mine, ItemDrop.ItemData.ItemType type, string name,
        out int groundRemoved)
    {
        groundRemoved = 0;
        foreach (Renderer r in item.ItemPrefab.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.transform.IsChildOf(mine.transform))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                Object.DestroyImmediate(r, true);
                if (mf != null)
                {
                    Object.DestroyImmediate(mf, true);
                }

                groundRemoved++;
            }
        }

        GameObject ground = mine;
        string legsGround = type == ItemDrop.ItemData.ItemType.Legs ? BundleAssets.CostumeLegsGround : null;
        string groundName = type == ItemDrop.ItemData.ItemType.Chest ? BundleAssets.CostumeChestGround : legsGround;
        if (groundName != null)
        {
            GameObject gp = BundleAssets.Load<GameObject>(groundName);
            if (gp != null)
            {
                ground = Object.Instantiate(gp, item.ItemPrefab.transform, false);
                ground.name = "stt_ground";
            }
            else
            {
                ModLog.Warn("CostumeItems: ground model '" + groundName + "' not in the bundle - " + name +
                            " has no ground look");
            }
        }

        if (RuleLog.Due("CostumeItems.GroundLook:418", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.GroundLook:418", RuleLog.StatusSeconds,
                $"CostumeItems.GroundLook: returns {ground} - removed {groundRemoved} - inputs (name={name}, " +
                $"type={type})");
        }

        return ground;
    }

    // The armor values of the piece. Expected outcome: its shared data.
    private static ItemDrop.ItemData.SharedData ArmorStats(ClonedItem item, ItemDrop.ItemData.ItemType type)
    {
        ItemDrop.ItemData.SharedData s = item.ItemDrop.m_itemData.m_shared;
        s.m_itemType = type;
        s.m_armor = Armor;
        s.m_armorPerLevel = ArmorPerLevel;
        s.m_maxQuality = MaxQuality;
        s.m_setName = SetName;
        s.m_setSize = SetSize;
        s.m_setStatusEffect = _set;
        s.m_equipStatusEffect = null;
        s.m_movementModifier = 0f;
        s.m_damageModifiers = new List<HitData.DamageModPair>();
        if (type == ItemDrop.ItemData.ItemType.Helmet)
        {
            s.m_helmetHideHair = ItemDrop.ItemData.HelmetHairType.Hidden;
            s.m_helmetHideBeard = ItemDrop.ItemData.HelmetHairType.Hidden;
        }

        if (RuleLog.Due("CostumeItems.ArmorStats:447", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.ArmorStats:447", RuleLog.StatusSeconds,
                $"CostumeItems.ArmorStats: returns {s} - inputs (type={type})");
        }

        return s;
    }

    /// D-080: replaces the item's colliders with one box around our ground look (mesh bounds in the item's space; the
    /// prefab is not instantiated, so renderer bounds are empty). Expected outcome: a short description of the new box
    /// ("no collider" when no mesh).
    private static string FitCollider(GameObject item, GameObject look)
    {
        string result;
        if (look == null)
        {
            result = "no collider (no ground look)";
        }
        else
        {
            List<Vector3> points = LookPoints(item.transform, look);
            result = points.Count == 0 ? "no collider (no mesh)" : ReplaceColliders(item, BoxAround(points));
        }

        if (RuleLog.Due("CostumeItems.FitCollider:471", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeItems.FitCollider:471", RuleLog.StatusSeconds,
                $"CostumeItems.FitCollider: returns {result} - inputs (item={item}, look={look})");
        }

        return result;
    }
}

/// <summary>
///     D-077: the Troll Club's pose in the hand from the Club Tunables (F7, live): tilt outward / up, twist, slide. The
///     rest pose is the built model's (ClubParts: shaft along +Z of the sledge's attach). Axes: in the player's rest
///     pose the hand's local (-0.77, 0.64, 0) points up and (0.64, 0.77, 0) to the player's right (measured on the
///     reference player in Unity).
/// </summary>
internal sealed class ClubPose : MonoBehaviour
{
    private const double StatusPause = 10d;

    private static readonly Vector3
        UpAxis = new Vector3(-0.77f, 0.64f, 0f).normalized; // rotating about it moves the tip to the right

    private static readonly Vector3
        SideAxis = -new Vector3(0.64f, 0.77f, 0f).normalized; // rotating about it lifts the tip

    private float _o = float.NaN;
    private Quaternion _rest;
    private Vector3 _restPos;
    private float _s;
    private float _t;
    private float _u;

    private void Awake()
    {
        if (RuleLog.Due("ClubPose.Awake", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ClubPose.Awake", RuleLog.StatusSeconds,
                $"ClubPose.Awake: entered (tick {Environment.TickCount})");
        }

        _rest = transform.localRotation;
        _restPos = transform.localPosition;
    }

    private void LateUpdate()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("ClubPose.status", StatusPause))
        {
            ModLog.Every("ClubPose.status", StatusPause, "ClubPose: " + name + " outward "
                                                         + _o.ToString("F0", CultureInfo.InvariantCulture) + ", up " +
                                                         _u.ToString("F0", CultureInfo.InvariantCulture) +
                                                         " deg, twist " +
                                                         _t.ToString("F0", CultureInfo.InvariantCulture) +
                                                         " deg, slide "
                                                         + _s.ToString("F2", CultureInfo.InvariantCulture) + " m");
        }

        float o = ModSettings.ClubOutward.Value,
            u = ModSettings.ClubUp.Value,
            t = ModSettings.ClubTwist.Value,
            sl = ModSettings.ClubSlide.Value;
        if (Mathf.Approximately(o, _o) && Mathf.Approximately(u, _u) && Mathf.Approximately(t, _t) &&
            Mathf.Approximately(sl, _s))
        {
            if (RuleLog.Due("ClubPose.LateUpdate:634", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ClubPose.LateUpdate:634", RuleLog.StatusSeconds,
                    $"ClubPose.LateUpdate: returns (tick {Environment.TickCount})");
            }

            return;
        }

        _o = o;
        _u = u;
        _t = t;
        _s = sl;
        Quaternion turn = Quaternion.AngleAxis(o, UpAxis) * Quaternion.AngleAxis(u, SideAxis);
        transform.localRotation = turn * _rest * Quaternion.AngleAxis(t, Vector3.up); // the model's own +Y is the trunk
        transform.localPosition = _restPos + turn * Vector3.forward * sl;
        ModLog.Verbose("ClubPose: " + name + " outward " + o.ToString("F0", CultureInfo.InvariantCulture) + ", up "
                       + u.ToString("F0", CultureInfo.InvariantCulture) + ", twist " +
                       t.ToString("F0", CultureInfo.InvariantCulture) + " deg, slide "
                       + sl.ToString("F2", CultureInfo.InvariantCulture) + " m");
    }
}
