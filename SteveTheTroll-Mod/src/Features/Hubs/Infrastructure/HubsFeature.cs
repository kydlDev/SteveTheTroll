using KydlCore.Common;
using KydlCore.Core;
using KydlCore.Features.Items.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Integrations.KydlCore;
using SteveTheTroll.Presentation.Hub.Registration;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     The Troll Hub building (D-135, MIGRATION_DECISIONS A4). Gate: [General] EnableMod AND [Trolls] Enable AND
///     [TrollHub] Enable, read live (ModSettings.HubsOn,
///     which the hub code reads too). The piece is added to the game at start (Plugin.Awake); Start / Stop switch the
///     Troll Hub tab and the KY-Items entry
///     "stevethetroll:hub" live.
/// </summary>
internal sealed class HubsFeature : IFeature
{
    internal const string FeatureId = "hubs";
    private readonly bool _installed;

    internal HubsFeature(bool installedAtStart)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubsFeature.HubsFeature", 2d)) ModLog.Every("HubsFeature.HubsFeature", 2d, $"HubsFeature.HubsFeature(installedAtStart={installedAtStart})");
        _installed = installedAtStart;
    }

    public string Id => FeatureId;

    public bool IsEnabled()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"HubsFeature.IsEnabled: entered (tick {System.Environment.TickCount})");
        { var returnedAt35 = ModSettings.HubsOn; if (RuleLog.IsOn() && ModLog.IsDue("HubsFeature.IsEnabled:35", 2d)) ModLog.Every("HubsFeature.IsEnabled:35", 2d, $"HubsFeature.IsEnabled: returns {returnedAt35} (line 35)"); return returnedAt35; }
    }

    public bool Start()
    {
        if (!_installed)
        {
            ModLog.Warn(
                $"HubsFeature: switched on, but the Troll Hub was not added to the game at start - restart the game to get it (tick {System.Environment.TickCount})");
            { var returnedAt44 = _installed; if (RuleLog.IsOn() && ModLog.IsDue("HubsFeature.Start:44", 2d)) ModLog.Every("HubsFeature.Start:44", 2d, $"HubsFeature.Start: returns {returnedAt44} (line 44)"); return returnedAt44; }
        }

        bool tab = HubTabs.AddHub();
        bool item = KyItemsContributions.Want("hub", HubData.PrefabName, KyKind.Piece);
        ModLog.Verbose("HubsFeature: started (tab " + tab + ", KY-Items " + item + ")");
        return tab && item;
    }

    public bool Stop()
    {
        bool tab = HubTabs.Remove(HubTabs.HubId);
        bool item = KyItemsContributions.Drop("hub");
        ModLog.Verbose("HubsFeature: stopped (tab removed " + tab + ", KY-Items dropped " + item + ")");
        return tab && item;
    }
}
