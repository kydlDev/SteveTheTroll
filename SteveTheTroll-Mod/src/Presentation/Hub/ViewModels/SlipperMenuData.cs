using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Integrations.Unity;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Presentation.Hub.ViewModels;

/// <summary>
///     Game side of the F6 menu tabs (D-039 / D-043): the slippers' data from the item + recipe in ObjectDB, the 3D
///     model (an inert copy of the item's ground model "attach": the slipper pair - no trolls, the surprise stays), and
///     each troll's focus (TrollRegistry).
/// </summary>
internal static class SlipperMenuData
{
    /// Expected outcome: the data of the real item, or null before a world is loaded (logged).
    internal static SlipperData Read()
    {
        ObjectDB db = ObjectDB.instance;
        GameObject prefab = db != null ? db.GetItemPrefab(SlipperItem.PrefabName) : null;
        ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
        if (drop == null)
        {
            ModLog.Verbose("SlipperMenuData: no ObjectDB / item yet (db " + (db != null) + ", prefab " +
                           (prefab != null) + ") - no details");
            {
                if (RuleLog.IsOn() && ModLog.IsDue("SlipperMenuData.Read:32", 2d))
                {
                    ModLog.Every("SlipperMenuData.Read:32", 2d,
                        $"SlipperMenuData.Read: returns null (line 32) (tick {Environment.TickCount})");
                }

                return null;
            }
        }

        ItemDrop.ItemData.SharedData s = drop.m_itemData.m_shared;
        var d = new SlipperData
        {
            Name = Loc.T(s.m_name.TrimStart('$')),
            Description = Loc.T(s.m_description.TrimStart('$')),
            BaseArmor = s.m_armor,
            ArmorPerLevel = s.m_armorPerLevel,
            MaxQuality = s.m_maxQuality,
            FrostResistant = SlipperStatsPatch.FrostResistant(s)
        };
        Recipe recipe = db.GetRecipe(drop.m_itemData);
        if (recipe != null)
        {
            d.Station = recipe.m_craftingStation != null
                ? Localization.instance.Localize(recipe.m_craftingStation.m_name)
                : "-";
            d.StationLevel = recipe.m_minStationLevel;
            foreach (Piece.Requirement r in recipe.m_resources)
            {
                if (r == null || r.m_resItem == null)
                {
                    continue;
                }

                d.Recipe.Add(new SlipperData.Ingredient(
                    Localization.instance.Localize(r.m_resItem.m_itemData.m_shared.m_name), r.GetAmount(1),
                    r.GetAmount(2)));
            }
        }

        ItemDrop.ItemData worn = SlipperStatsPatch.Worn(Player.m_localPlayer);
        d.WornQuality = worn != null ? worn.m_quality : 0;
        ModLog.Verbose("SlipperMenuData: " + d + " (recipe " + (recipe != null) + ")");
        return d;
    }

    /// The viewer's model maker. Expected outcome: an inactive-free copy of the item's ground model, or null for
    /// unknown ids / no item.
    internal static GameObject MakeModel(string id)
    {
        if (id != MainMenuView.SlippersModel)
        {
            ModLog.Warn("SlipperMenuData: unknown viewer model '" + id + "'");
            return null;
        }

        GameObject prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(SlipperItem.PrefabName) : null;
        Transform attach = prefab != null ? prefab.transform.Find("attach") : null;
        if (attach == null)
        {
            ModLog.Warn("SlipperMenuData: no ground model 'attach' on " + SlipperItem.PrefabName + " (prefab " +
                        (prefab != null) + ")");
            {
                if (RuleLog.IsOn() && ModLog.IsDue("SlipperMenuData.MakeModel:86", 2d))
                {
                    ModLog.Every("SlipperMenuData.MakeModel:86", 2d,
                        $"SlipperMenuData.MakeModel: returns null (line 86) - inputs (id={id})");
                }

                return null;
            }
        }

        if (TamedOnce())
        {
            // D-166: once a troll was tamed the viewer shows the real worn look: the baked skin (slippers with their
            // trolls) in its rest pose
            GameObject parts = BundleAssets.Load<GameObject>(BundleAssets.SlipperSkinParts);
            Transform skin = parts != null ? parts.transform.Find("attach_skin") : null;
            if (skin != null)
            {
                GameObject worn = Object.Instantiate(skin.gameObject);
                worn.name = "SteveTheTroll_ViewerSlippers";
                worn.SetActive(true);
                ModLog.Verbose("SlipperMenuData: viewer model = the baked slipper skin (first troll tamed), " +
                               worn.GetComponentsInChildren<Renderer>(true).Length + " renderer(s)");
                {
                    GameObject makeModel = worn;
                    if (RuleLog.IsOn() && ModLog.IsDue("SlipperMenuData.MakeModel:101", 2d))
                    {
                        ModLog.Every("SlipperMenuData.MakeModel:101", 2d,
                            $"SlipperMenuData.MakeModel: returns {makeModel} (line 101)");
                    }

                    return makeModel;
                }
            }

            ModLog.Warn(
                $"SlipperMenuData: the baked slipper skin is missing - the viewer shows the slippers only " +
                $"(tick {Environment.TickCount})");
        }

        GameObject copy = Object.Instantiate(attach.gameObject);
        copy.name = "SteveTheTroll_ViewerSlippers";
        int behaviours = 0;
        foreach (MonoBehaviour b in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            b.enabled = false;
            behaviours++;
        }

        copy.SetActive(true);
        ModLog.Verbose("SlipperMenuData: viewer model from '" + attach.name + "', " +
                       copy.GetComponentsInChildren<Renderer>(true).Length + " renderer(s), " + behaviours +
                       " behaviour(s) off");
        {
            GameObject makeModelResult = copy;
            if (RuleLog.IsOn() && ModLog.IsDue("SlipperMenuData.MakeModel:120", 2d))
            {
                ModLog.Every("SlipperMenuData.MakeModel:120", 2d,
                    $"SlipperMenuData.MakeModel: returns {makeModelResult} (line 120)");
            }

            return makeModelResult;
        }
    }

    /// D-068: the mini trolls show on the slippers in the F6 view once this character has tamed a troll.
    private static bool TamedOnce()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SlipperMenuData.TamedOnce: entered (tick {Environment.TickCount})");
        }

        Player p = Player.m_localPlayer;
        if (p != null && p.m_customData.ContainsKey(TrollTamingPatch.FirstTameKey))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("SlipperMenuData.TamedOnce:130", 2d))
                {
                    ModLog.Every("SlipperMenuData.TamedOnce:130", 2d,
                        $"SlipperMenuData.TamedOnce: returns true (line 130) (tick {Environment.TickCount})");
                }

                return true;
            }
        }

        {
            bool tamedOnce = TrollRegistry.Trolls().Count > 0;
            if (RuleLog.IsOn() && ModLog.IsDue("SlipperMenuData.TamedOnce:133", 2d))
            {
                ModLog.Every("SlipperMenuData.TamedOnce:133", 2d,
                    $"SlipperMenuData.TamedOnce: returns {tamedOnce} (line 133)");
            }

            return tamedOnce;
        }
    }

    /// D-044 "Go farm": the troll leaves follow / stay and farms its focus (or the D-038 priority). Only a troll that
    /// is near and simulated here can get the order; otherwise the player is told. Expected outcome: returns whether
    /// the troll now farms.
    internal static bool GoFarm(string id)
    {
        Character troll = TrollRegistry.FindLoaded(id);
        TrollInfo info = TrollRegistry.Trolls().Find(t => t.Id == id);
        string shown = info != null ? info.Shown(k => Loc.T(k)) : id;
        if (troll == null)
        {
            Tell(Loc.T("stevethetroll_gofarm_far", shown), Notify.Kind.Warn);
            ModLog.Info("SlipperMenuData: Go farm for " + shown + " - not loaded");
            return false;
        }

        string focus = info != null ? TrollFocus.Normalize(info.Focus) : "";
        bool ok = TrollOrderService.Send(new FarmFocusCommand(troll,
            focus)); // D-171 (P8): the F6 "Go farm" button sends the order command
        Tell(
            ok
                ? Loc.T("stevethetroll_gofarm_started", shown, Loc.T(TrollFocus.KeyOf(focus)))
                : Loc.T("stevethetroll_gofarm_far", shown), ok ? Notify.Kind.Farm : Notify.Kind.Warn);
        TrollRegistry.Trolls(); // refresh now: the open menu shows "Farming" within a second (TEST-019)
        ModLog.Info("SlipperMenuData: Go farm for " + shown + " focus '" + focus + "' -> " + ok);
        return ok;
    }

    private static void Tell(string msg, Notify.Kind kind = Notify.Kind.Info)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperMenuData.Tell", 2d))
        {
            ModLog.Every("SlipperMenuData.Tell", 2d, $"SlipperMenuData.Tell(msg={msg}, kind={kind})");
        }

        Notify.Show(msg, kind);
    }

    /// D-043: a troll's new focus from the Troll work tab (stored on that troll, pending while it is far). A troll that
    /// follows its owner does not farm: the player gets a message to let it stay (E on the troll). Expected outcome:
    /// returns whether the message was shown.
    internal static bool FocusChosen(string id, string value)
    {
        string v = TrollFocus.Normalize(value);
        TrollRegistry.SetFocus(id, v);
        Character troll = TrollRegistry.FindLoaded(id);
        MonsterAI ai = troll != null ? troll.GetComponent<MonsterAI>() : null;
        bool following = ai != null && ai.GetFollowTarget() != null;
        ModLog.Verbose("SlipperMenuData: troll [" + id + "] " +
                       (troll != null ? "loaded, following " + following : "not loaded") + ", focus '" + v + "'");
        if (!following || v.Length == 0)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("SlipperMenuData.FocusChosen:181", 2d))
                {
                    ModLog.Every("SlipperMenuData.FocusChosen:181", 2d,
                        $"SlipperMenuData.FocusChosen: returns false (line 181) - inputs (id={id}, value={value})");
                }

                return false;
            }
        }

        string msg = Loc.T("stevethetroll_focus_following", Loc.T(TrollFocus.KeyOf(v)));
        ModLog.Info("SlipperMenuData: told the player the troll is following (" + msg + ")");
        return Notify.Show(msg, Notify.Kind.Warn);
    }
}
