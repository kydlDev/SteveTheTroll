// ModInstaller.cs - Composition root (MIGRATION_DECISIONS A4): the mod's KY hub page (title + Settings ...

using System;
using BepInEx.Configuration;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Riding.Infrastructure;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Presentation.Hub.Registration;

namespace SteveTheTroll.Bootstrap;

/// <summary>
///     Composition root (MIGRATION_DECISIONS A4): the mod's KY hub page (title + Settings tab) and its four features in
///     the FeatureRegistry - Slippers, Costume, Trolls, Troll Hub. Refresh runs after Install and on every config
///     change, so a feature switched in the config starts / stops at once.
/// </summary>
internal sealed class ModInstaller
{
    private const int FeatureCount = 5;

    private readonly ConfigFile _config;

    internal ModInstaller(ConfigFile config)
    {
        _config = config;
        Features = new FeatureRegistry(line => ModLog.Verbose(line));
    }

    internal static ModInstaller Current { get; private set; }
    internal FeatureRegistry Features { get; }

    /// Expected outcome: true when the mod page is registered and every switched-on feature started.
    internal bool Install(bool slippers, bool costume, bool trolls, bool hubs, bool riding)
    {
        Current = this;
        bool page = HubTabs.RegisterModPage(_config);
        int added = 0;
        foreach (IFeature f in new IFeature[]
                 {
                     new SlippersFeature(slippers), new CostumeFeature(costume), new TrollsFeature(trolls),
                     new HubsFeature(hubs), new RidingFeature(riding)
                 })
        {
            OperationResponse<int> r = Features.Add(f);
            if (r.IsSuccess)
            {
                added++;
            }
            else
            {
                ModLog.Error("ModInstaller: " + r.Reason);
            }
        }

        ModLog.Check("ModInstaller: features added", added, FeatureCount, 0, "");
        return page && added == FeatureCount && Refresh();
    }

    /// Starts / stops features whose switch changed. Expected outcome: true when every switch could be applied.
    internal bool Refresh()
    {
        OperationResponse<int> r = Features.Refresh();
        if (r.Status == ResponseStatus.Failed)
        {
            ModLog.Warn("ModInstaller: " + r.Reason);
        }
        else
        {
            ModLog.Verbose("ModInstaller: refresh - " + r);
        }

        bool isSuccess = r.IsSuccess;
        if (RuleLog.IsOn() && RuleLog.Due("ModInstaller.Refresh:73", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ModInstaller.Refresh:73", RuleLog.StatusSeconds, $"ModInstaller.Refresh: returns {isSuccess}");
        }

        return isSuccess;
    }

    /// Mod unload. Expected outcome: every feature stopped and the mod page removed.
    internal bool Uninstall()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModInstaller.Uninstall: entered (tick {Environment.TickCount})");
        }

        OperationResponse<int> r = Features.StopAll();
        bool gone = HubTabs.UnregisterModPage();
        if (Current == this)
        {
            Current = null;
        }

        bool uninstall = r.IsSuccess && gone;
        if (RuleLog.IsOn() && RuleLog.Due("ModInstaller.Uninstall:87", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ModInstaller.Uninstall:87", RuleLog.StatusSeconds,
                $"ModInstaller.Uninstall: returns {uninstall}");
        }

        return uninstall;
    }
}
