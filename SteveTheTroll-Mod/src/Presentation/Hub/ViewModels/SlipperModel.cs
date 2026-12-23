// SlipperModel.cs - The slipper model the menu page shows

using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Presentation.Hub.Pages;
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

/// <summary>The slipper model the menu page shows.</summary>
internal static class SlipperModel
{
    /// The viewer's model maker. Expected outcome: an inactive-free copy of the item's ground model, or null for
    /// unknown ids / no item.
    internal static GameObject MakeModel(string id)
    {
        GameObject model = null;
        if (id != ModelKyPages.SlippersModel)
        {
            ModLog.Warn("SlipperModel: unknown viewer model '" + id + "'");
        }
        else
        {
            GameObject prefab = ObjectDB.instance != null
                ? ObjectDB.instance.GetItemPrefab(SlipperItem.PrefabName)
                : null;
            Transform attach = prefab != null ? prefab.transform.Find("attach") : null;
            if (attach == null)
            {
                ModLog.Warn("SlipperModel: no ground model 'attach' on " + SlipperItem.PrefabName + " (prefab " +
                            (prefab != null) + ")");
            }
            else
            {
                // D-166: once a troll was tamed the viewer shows the real worn look: the baked skin (slippers with
                // their trolls) in its rest pose
                model = (TamedOnce() ? BakedSkin() : null) ?? CopyOf(attach);
            }
        }

        if (RuleLog.Due("SlipperModel.MakeModel:105", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperModel.MakeModel:105", RuleLog.StatusSeconds,
                $"SlipperModel.MakeModel: returns {model} - inputs (id={id})");
        }

        return model;
    }

    // A copy of the baked slipper skin in its rest pose; null (warned) when the bundle has none.
    internal static GameObject BakedSkin()
    {
        GameObject parts = BundleAssets.Load<GameObject>(BundleAssets.SlipperSkinParts);
        Transform skin = parts != null ? parts.transform.Find("attach_skin") : null;
        GameObject worn = null;
        if (skin != null)
        {
            worn = Object.Instantiate(skin.gameObject);
            worn.name = "SteveTheTroll_ViewerSlippers";
            worn.SetActive(true);
            ModLog.Verbose("SlipperModel: viewer model = the baked slipper skin (first troll tamed), " +
                           worn.GetComponentsInChildren<Renderer>(true).Length + " renderer(s)");
        }
        else
        {
            ModLog.Warn(
                $"SlipperModel: the baked slipper skin is missing - the viewer shows the slippers only (tick " +
                $"{Environment.TickCount})");
        }

        if (RuleLog.Due("SlipperModel.BakedSkin:134", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperModel.BakedSkin:134", RuleLog.StatusSeconds,
                $"SlipperModel.BakedSkin: returns {worn}");
        }

        return worn;
    }

    // A copy of the slippers' ground model with its behaviours switched off.
    internal static GameObject CopyOf(Transform attach)
    {
        GameObject copy = Object.Instantiate(attach.gameObject);
        copy.name = "SteveTheTroll_ViewerSlippers";
        int behaviours = 0;
        foreach (MonoBehaviour b in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            b.enabled = false;
            behaviours++;
        }

        copy.SetActive(true);
        ModLog.Verbose("SlipperModel: viewer model from '" + attach.name + "', " +
                       copy.GetComponentsInChildren<Renderer>(true).Length + " renderer(s), " + behaviours +
                       " behaviour(s) off");
        if (RuleLog.Due("SlipperModel.CopyOf:158", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperModel.CopyOf:158", RuleLog.StatusSeconds, $"SlipperModel.CopyOf: returns {copy}");
        }

        return copy;
    }

    /// D-068: the mini trolls show on the slippers in the F6 view once this character has tamed a troll.
    internal static bool TamedOnce()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SlipperModel.TamedOnce: entered (tick {Environment.TickCount})");
        }

        Player p = Player.m_localPlayer;
        if (p != null && p.m_customData.ContainsKey(TrollTamingPatch.FirstTameKey))
        {
            if (RuleLog.Due("SlipperModel.TamedOnce:179", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SlipperModel.TamedOnce:179", RuleLog.StatusSeconds,
                    $"SlipperModel.TamedOnce: returns true (tick {Environment.TickCount})");
            }

            return true;
        }

        bool tamedOnce = TrollRegistry.Trolls().Count > 0;
        if (RuleLog.Due("SlipperModel.TamedOnce:191", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlipperModel.TamedOnce:191", RuleLog.StatusSeconds,
                $"SlipperModel.TamedOnce: returns {tamedOnce}");
        }

        return tamedOnce;
    }
}
