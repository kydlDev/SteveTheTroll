// BundleAssets.cs - D-100 (user: "we have to make sure it all works as it should"): every asset the mod ...

using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Bootstrap;
using SteveTheTroll.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Integrations.Unity;

/// <summary>
///     D-100 (user: "we have to make sure it all works as it should"): every asset the mod loads from its AssetBundle
///     "stevethetroll", by name, in ONE place. Code loads only through Load (integration test: no LoadAsset anywhere
///     else); the integration tests check every name against the bundle's manifest, the in-game test World_BundleAssets
///     loads each one with its type from the real bundle.
/// </summary>
internal static class BundleAssets
{
    // prefabs
    internal const string SlipperParts = "SlipperParts",
        SlipperSkinParts = "SlipperSkinParts",
        CostumeHelmetParts = "CostumeHelmetParts",
        CostumeChestParts = "CostumeChestParts",
        CostumeLegsParts = "CostumeLegsParts",
        ClubParts = "ClubParts",
        CostumeChestGround = "CostumeChestGround",
        CostumeLegsGround = "CostumeLegsGround",
        CostumeViewer = "CostumeViewer",
        HalterParts = "HalterParts";

    // sprites (item / status effect / map icons)
    internal const string SlipperIcon = "SlipperIcon",
        CostumeHelmetIcon = "CostumeHelmetIcon",
        CostumeChestIcon = "CostumeChestIcon",
        CostumeLegsIcon = "CostumeLegsIcon",
        TrollClubIcon = "TrollClubIcon",
        SetIcon = "SteveTheTrollSetIcon",
        HalterIcon = "HalterIcon";

    /// Name and type of every asset above (World_BundleAssets loads each; the integration tests compare it with the
    /// constants).
    internal static readonly KeyValuePair<string, Type>[] All =
    {
        Of<GameObject>(SlipperParts), Of<GameObject>(SlipperSkinParts), Of<GameObject>(CostumeHelmetParts),
        Of<GameObject>(CostumeChestParts), Of<GameObject>(CostumeLegsParts),
        Of<GameObject>(ClubParts), Of<GameObject>(CostumeChestGround), Of<GameObject>(CostumeLegsGround),
        Of<GameObject>(CostumeViewer), Of<GameObject>(HalterParts), Of<Sprite>(HalterIcon),
        Of<Sprite>(SlipperIcon), Of<Sprite>(CostumeHelmetIcon), Of<Sprite>(CostumeChestIcon),
        Of<Sprite>(CostumeLegsIcon), Of<Sprite>(TrollClubIcon),
        Of<Sprite>(SetIcon)
    };

    private static KeyValuePair<string, Type> Of<T>(string name)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BundleAssets.Of", RuleLog.StatusSeconds))
        {
            ModLog.Every("BundleAssets.Of", RuleLog.StatusSeconds, $"BundleAssets.Of(name={name})");
        }

        var ofResult = new KeyValuePair<string, Type>(name, typeof(T));
        if (RuleLog.IsOn() && ModLog.IsDue("BundleAssets.Of:57", RuleLog.StatusSeconds))
        {
            ModLog.Every("BundleAssets.Of:57", RuleLog.StatusSeconds, $"BundleAssets.Of: returns {ofResult}");
        }

        return ofResult;
    }

    /// The asset, or null (warned) when the bundle is not loaded or does not have it.
    internal static T Load<T>(string name) where T : Object
    {
        AssetBundle bundle = Plugin.Bundle;
        T a = bundle != null ? bundle.LoadAsset<T>(name) : null;
        if (a == null)
        {
            ModLog.Warn("BundleAssets: " + typeof(T).Name + " '" + name + "' " +
                        (bundle == null ? "- no bundle loaded" : "not in the bundle"));
        }

        T load = a;
        if (RuleLog.IsOn() && ModLog.IsDue("BundleAssets.Load:71", RuleLog.StatusSeconds))
        {
            ModLog.Every("BundleAssets.Load:71", RuleLog.StatusSeconds, $"BundleAssets.Load: returns {load}");
        }

        return load;
    }
}
