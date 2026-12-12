using System;
using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using SteveTheTroll.Bootstrap;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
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
    public const string HelmetName = "STT_CostumeHelmet",
        ChestName = "STT_CostumeChest",
        LegsName = "STT_CostumeLegs",
        ClubName = "STT_TrollClub";

    public const float Armor = 20f, ArmorPerLevel = 5f;

    public const int MaxQuality = 4;

    // D-113 (user 2026-10-28): 150 blunt + 50 chop + 50 pickaxe, +35 / +20 / +20 per upgrade -> 255 / 110 / 110 at
    // quality 4
    public const float ClubBlunt = 150f,
        ClubChop = 50f,
        ClubPickaxe = 50f,
        ClubBluntPerLevel = 35f,
        ClubChopPerLevel = 20f,
        ClubPickaxePerLevel = 20f;

    public const float ClubKnockbackFactor = 1.5f;

    /// D-114 (user 2026-10-28: "2nd attack ... similar to the swipe attack of the troll, does 2x dmg"; chose: reuse the
    /// battleaxe swing): the secondary attack is the iron Battleaxe's wide horizontal swing (one swing, first clip of
    /// its chain) at ClubSecondaryDamage x damage.
    public const string ClubSecondaryFrom = "Battleaxe", ClubSecondaryAnimation = "battleaxe_attack0";

    public const float ClubSecondaryDamage = 2f;
    public const float ClubDurability = 500f;

    /// D-076: the set "Steve The Troll" = helmet + chest + legs + Fluffy Slippers (the game counts the utility slot in
    /// a set).
    public const string SetName = "stevethetroll_set";

    public const int SetSize = 4;
    public const string SetEffectName = "SE_STT_SteveTheTroll";
    public const float SetSpeed = 0.5f; // run 50 % faster

    public const float
        SetCarryPercent = 0.25f; // D-112: carry weight x 1.25 of the TOTAL (Megingjord included; SetCarryPatch)

    public const int SetTrollLimit = 5;

    public const float
        SetStaggerResistance =
            BreakRules.SetStaggerResistance; // D-125: 75 % less stagger (SE_Stats.m_staggerModifier -0.75)

    public const float
        SetStamina = -0.5f; // D-077: -50 % stamina use (run, jump, attack, block, dodge, swim, sneak, tools)

    private static StatusEffect _set;

    /// Expected outcome: the items are queued for when the vanilla prefabs exist (returns true once subscribed).
    private static bool _added;

    /// The set effect's name hash (0 until added); the taming limit reads it (TrollTaming.TrollLimit).
    public static int SetEffectHash => _set != null ? _set.NameHash() : 0;

    public static int LegsHash { get; private set; }

    public static bool Install()
    {
        KyPrefabs.WhenVanillaAvailable(Add);
        ModLog.Verbose(
            $"CostumeItems: waiting for vanilla prefabs (HelmetTrollLeather, ArmorTrollLeatherChest, " +
            $"ArmorTrollLeatherLegs, SledgeIron) (tick {Environment.TickCount})");
        {
            if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.Install:107", 2d))
            {
                ModLog.Every("CostumeItems.Install:107", 2d,
                    $"CostumeItems.Install: returns true (line 107) (tick {Environment.TickCount})");
            }

            return true;
        }
    }

    private static void Add()
    {
        if (_added)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.Add:122", 2d))
                {
                    ModLog.Every("CostumeItems.Add:114", 2d,
                        $"CostumeItems.Add: returns (line 122) (tick {Environment.TickCount})");
                }

                return;
            }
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
        ModLog.Check("CostumeItems: items added", ok, 4, 0, "");
    }

    private static string IconOf(ItemDrop.ItemData.ItemType type)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.IconOf", 2d))
        {
            ModLog.Every("CostumeItems.IconOf", 2d, $"CostumeItems.IconOf(type={type})");
        }

        string lowerIcon = type == ItemDrop.ItemData.ItemType.Chest ? BundleAssets.CostumeChestIcon
            : BundleAssets.CostumeLegsIcon;
        string icon = type == ItemDrop.ItemData.ItemType.Helmet ? BundleAssets.CostumeHelmetIcon : lowerIcon;
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.IconOf:191", 2d))
        {
            ModLog.Every("CostumeItems.IconOf:191", 2d, $"CostumeItems.IconOf: returns {icon} (line 191)");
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
                       (se.m_icon != null) + ", speed +" + SetSpeed * 100f + " %, carry +" + SetCarryPercent * 100f +
                       " %, stamina use " + SetStamina * 100f + " %, trolls " + SetTrollLimit + ", stagger " +
                       (se.m_staggerModifier * 100f).ToString("0") + " %)");
        ModLog.Check("CostumeItems: set stagger modifier", se.m_staggerModifier, -0.75f, 0.0001, "");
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

        {
            GameObject partResult = c != null ? c.gameObject : null;
            if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.Part:260", 2d))
            {
                ModLog.Every("CostumeItems.Part:260", 2d, $"CostumeItems.Part: returns {partResult} (line 260)");
            }

            return partResult;
        }
    }

    private static bool AddArmor(string name, string basePrefab, string token, string partsPrefab, string partChild,
        ItemDrop.ItemData.ItemType type)
    {
        GameObject part = Part(partsPrefab, partChild);
        bool added = part != null && CloneArmor(name, basePrefab, token, part, partChild, type);
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.AddArmor:276", 2d))
        {
            ModLog.Every("CostumeItems.AddArmor:0", 2d,
                $"CostumeItems.AddArmor: returns {added} (line 276) - inputs (name={name}, basePrefab={basePrefab}, " +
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
        cfg.AddRequirement("DeerHide", 4);
        cfg.AddRequirement("Blueberries", 6, SlipperItem.UpgradeCostPerItem, false);
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.SpecOf:297", 2d))
        {
            ModLog.Every("CostumeItems.SpecOf:297", 2d, $"CostumeItems.SpecOf: returns {cfg} (line 297) - inputs (token={token})");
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
                ModLog.Check("CostumeItems: legs have no plush feet", mine.transform.Find("CostumeFeet") == null ? 1 : 0,
                    1, 0, "");
            }

            ItemDrop.ItemData.SharedData s = ArmorStats(item, type);
            added = ItemKit.Publish(key, item, cfg, KyKind.Item);
            SlipperUpgradeCostPatch.Track(name, 3);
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
            ModLog.Check("CostumeItems: " + name + " armor at quality 4", s.m_armor + s.m_armorPerLevel * 3, 35f, 0.001,
                "");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.CloneArmor:352", 2d))
        {
            ModLog.Every("CostumeItems.CloneArmor:0", 2d,
                $"CostumeItems.CloneArmor: returns {added} (line 352) - inputs (name={name}, basePrefab={basePrefab}, " +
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
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.MountPart:369", 2d))
        {
            ModLog.Every("CostumeItems.MountPart:0", 2d,
                $"CostumeItems.MountPart: returns {mine} (line 369) - removed {removed} - inputs (partChild={partChild})");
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

        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.GroundLook:418", 2d))
        {
            ModLog.Every("CostumeItems.GroundLook:0", 2d,
                $"CostumeItems.GroundLook: returns {ground} (line 418) - removed {groundRemoved} - inputs (name={name}, " +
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

        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.ArmorStats:447", 2d))
        {
            ModLog.Every("CostumeItems.ArmorStats:0", 2d,
                $"CostumeItems.ArmorStats: returns {s} (line 447) - inputs (type={type})");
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

        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.FitCollider:471", 2d))
        {
            ModLog.Every("CostumeItems.FitCollider:471", 2d, $"CostumeItems.FitCollider: returns {result} (line 471) - inputs (item={item}, look={look})");
        }

        return result;
    }

    // The 8 corners of every mesh of the look, in the space of the item.
    private static List<Vector3> LookPoints(Transform root, GameObject look)
    {
        var points = new List<Vector3>();
        foreach (MeshFilter mf in look.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != null)
            {
                Matrix4x4 m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    points.Add(m.MultiplyPoint3x4(Corner(mb, i)));
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.LookPoints:496", 2d))
        {
            ModLog.Every("CostumeItems.LookPoints:496", 2d, $"CostumeItems.LookPoints: returns {points.Count} point(s) (line 496) - inputs (look={look})");
        }

        return points;
    }

    // Corner `i` (0 .. 7) of the box: the three low bits pick the side on x, y and z.
    private static Vector3 Corner(Bounds mb, int i)
    {
        Vector3 corner = mb.center + Vector3.Scale(mb.extents,
            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.Corner:509", 2d))
        {
            ModLog.Every("CostumeItems.Corner:509", 2d, $"CostumeItems.Corner: returns {corner} (line 509) - inputs (mb={mb}, i={i})");
        }

        return corner;
    }

    private static Bounds BoxAround(List<Vector3> points)
    {
        var b = new Bounds(points[0], Vector3.zero);
        for (int i = 1; i < points.Count; i++)
        {
            b.Encapsulate(points[i]);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.BoxAround:525", 2d))
        {
            ModLog.Every("CostumeItems.BoxAround:525", 2d, $"CostumeItems.BoxAround: returns {b} (line 525) - {points.Count} point(s)");
        }

        return b;
    }

    // The vanilla colliders of the item go; one box of the look's size takes their place.
    private static string ReplaceColliders(GameObject item, Bounds b)
    {
        int removed = 0;
        foreach (Collider c in item.GetComponentsInChildren<Collider>(true))
        {
            Object.DestroyImmediate(c, true);
            removed++;
        }

        BoxCollider box = item.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = Vector3.Max(b.size, Vector3.one * 0.1f);
        string text = "box collider " + box.size.ToString("F2") + " m at " + box.center.ToString("F2") +
                      " (vanilla colliders removed " + removed + ")";
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.ReplaceColliders:548", 2d))
        {
            ModLog.Every("CostumeItems.ReplaceColliders:548", 2d, $"CostumeItems.ReplaceColliders: returns {text} (line 548) - inputs (item={item})");
        }

        return text;
    }

    /// Removes the vanilla worn visual: children named attach / attach_* (the ground model stays).
    private static int StripWorn(GameObject prefab)
    {
        var doomed = new List<GameObject>();
        foreach (Transform c in prefab.transform)
        {
            if (c.name == "attach" || c.name.StartsWith("attach_"))
            {
                doomed.Add(c.gameObject);
            }
        }

        foreach (GameObject go in doomed)
        {
            ModLog.Verbose("CostumeItems: " + prefab.name + " removing vanilla part " + go.name);
            Object.DestroyImmediate(go, true);
        }

        {
            int count = doomed.Count;
            if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.StripWorn:577", 2d))
            {
                ModLog.Every("CostumeItems.StripWorn:423", 2d,
                    $"CostumeItems.StripWorn: returns {count} (line 577)");
            }

            return count;
        }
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
    private static readonly Vector3
        UpAxis = new Vector3(-0.77f, 0.64f, 0f).normalized; // rotating about it moves the tip to the right

    private static readonly Vector3
        SideAxis = -new Vector3(0.64f, 0.77f, 0f).normalized; // rotating about it lifts the tip

    private float _o = float.NaN, _u, _t, _s;
    private Quaternion _rest;
    private Vector3 _restPos;

    private void Awake()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("ClubPose.Awake", 2d))
        {
            ModLog.Every("ClubPose.Awake", 2d, $"ClubPose.Awake: entered (tick {Environment.TickCount})");
        }

        _rest = transform.localRotation;
        _restPos = transform.localPosition;
    }

    private void LateUpdate()
    {
        if (ModLog.IsDue("ClubPose.status", 10d))
        {
            ModLog.Every("ClubPose.status", 10d, "ClubPose: " + name + " outward " + _o.ToString("F0") + ", up " +
                                                 _u.ToString("F0") + " deg, twist " +
                                                 _t.ToString("F0") + " deg, slide " + _s.ToString("F2") + " m");
        }

        float o = ModSettings.ClubOutward.Value,
            u = ModSettings.ClubUp.Value,
            t = ModSettings.ClubTwist.Value,
            sl = ModSettings.ClubSlide.Value;
        if (Mathf.Approximately(o, _o) && Mathf.Approximately(u, _u) && Mathf.Approximately(t, _t) &&
            Mathf.Approximately(sl, _s))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("ClubPose.LateUpdate:634", 2d))
                {
                    ModLog.Every("ClubPose.LateUpdate:467", 2d,
                        $"ClubPose.LateUpdate: returns (line 634) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        _o = o;
        _u = u;
        _t = t;
        _s = sl;
        Quaternion turn = Quaternion.AngleAxis(o, UpAxis) * Quaternion.AngleAxis(u, SideAxis);
        transform.localRotation = turn * _rest * Quaternion.AngleAxis(t, Vector3.up); // the model's own +Y is the trunk
        transform.localPosition = _restPos + turn * Vector3.forward * sl;
        ModLog.Verbose("ClubPose: " + name + " outward " + o.ToString("F0") + ", up " + u.ToString("F0") + ", twist " +
                       t.ToString("F0") + " deg, slide " + sl.ToString("F2") + " m");
    }
}
