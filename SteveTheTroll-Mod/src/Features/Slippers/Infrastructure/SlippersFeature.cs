// SlippersFeature.cs - The Fluffy Slippers (MIGRATION_DECISIONS A4). Gate: [General] EnableMod AND [Slippers] ...

using System;
using KydlCore.Common;
using KydlCore.Core;
using KydlCore.Features.Items.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Integrations.KydlCore;
using SteveTheTroll.Presentation.Hub.Registration;

namespace SteveTheTroll.Features.Slippers.Infrastructure;

/// <summary>
///     The Fluffy Slippers (MIGRATION_DECISIONS A4). Gate: [General] EnableMod AND [Slippers] Enable, read live. The
///     item itself is added to the game at start (KyPrefabs clones the prefab once, Plugin.Awake), so it exists only
///     when the feature was on then; Start / Stop switch what the feature contributes live: the Slippers tab of the KY
///     hub and the KY-Items entry "stevethetroll:slippers".
/// </summary>
internal sealed class SlippersFeature : IFeature
{
    internal const string FeatureId = "slippers";
    private readonly bool _installed;

    internal SlippersFeature(bool installedAtStart)
    {
        if (RuleLog.IsOn() && RuleLog.Due("SlippersFeature.SlippersFeature", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlippersFeature.SlippersFeature", RuleLog.StatusSeconds,
                $"SlippersFeature.SlippersFeature(installedAtStart={installedAtStart})");
        }

        _installed = installedAtStart;
    }

    public string Id => FeatureId;

    public bool IsEnabled()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"SlippersFeature.IsEnabled: entered (tick {Environment.TickCount})");
        }

        bool slippersOn = ModSettings.SlippersOn;
        if (RuleLog.IsOn() && RuleLog.Due("SlippersFeature.IsEnabled:34", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlippersFeature.IsEnabled:34", RuleLog.StatusSeconds,
                $"SlippersFeature.IsEnabled: returns {slippersOn}");
        }

        return slippersOn;
    }

    public bool Start()
    {
        if (!_installed)
        {
            ModLog.Warn(
                $"SlippersFeature: switched on, but the slippers were not added to the game at start - restart the " +
                $"game to get them (tick {Environment.TickCount})");
            bool startResult = _installed;
            if (RuleLog.IsOn() && RuleLog.Due("SlippersFeature.Start:43", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SlippersFeature.Start:43", RuleLog.StatusSeconds,
                    $"SlippersFeature.Start: returns {startResult}");
            }

            return startResult;
        }

        bool tab = HubTabs.AddSlippers();
        bool item = KyItemsContributions.Want("slippers", SlipperItem.PrefabName, KyKind.Item);
        ModLog.Verbose("SlippersFeature: started (tab " + tab + ", KY-Items " + item + ")");
        return tab && item;
    }

    public bool Stop()
    {
        bool tab = HubTabs.Remove(HubTabs.SlippersId);
        bool item = KyItemsContributions.Drop("slippers");
        ModLog.Verbose("SlippersFeature: stopped (tab removed " + tab + ", KY-Items dropped " + item +
                       "; the item stays in the game until restart)");
        bool stop = tab && item;
        if (RuleLog.IsOn() && RuleLog.Due("SlippersFeature.Stop:58", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SlippersFeature.Stop:58", RuleLog.StatusSeconds, $"SlippersFeature.Stop: returns {stop}");
        }

        return stop;
    }
}
