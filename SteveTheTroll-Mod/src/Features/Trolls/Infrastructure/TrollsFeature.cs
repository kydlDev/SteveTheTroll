// TrollsFeature.cs - Taming and farming of real trolls with the slippers, their backpack and depots, ...

using System;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Presentation.Hub.Registration;

namespace SteveTheTroll.Features.Trolls.Infrastructure;

/// <summary>
///     Taming and farming of real trolls with the slippers, their backpack and depots, orders, map pins and extra
///     trolls near the bed (MIGRATION_DECISIONS A4). Gate: [General] EnableMod AND [Trolls] Enable, read live. The
///     troll prefab changes (tameable, depot frame, level
///     op) are made at start (Plugin.Awake);
///     Start / Stop switch the troll ticks (<see cref="Running" />, read by Plugin.Update) and the My trolls / Troll
///     work / Trolls tabs live.
/// </summary>
internal sealed class TrollsFeature : IFeature
{
    internal const string FeatureId = "trolls";

    private readonly bool _installed;

    internal TrollsFeature(bool installedAtStart)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollsFeature.TrollsFeature", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollsFeature.TrollsFeature", RuleLog.StatusSeconds,
                $"TrollsFeature.TrollsFeature(installedAtStart={installedAtStart})");
        }

        _installed = installedAtStart;
    }

    /// The per-frame troll work runs (Plugin.Update). False while the feature is off.
    internal static bool Running { get; private set; }

    public string Id => FeatureId;

    public bool IsEnabled()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollsFeature.IsEnabled: entered (tick {Environment.TickCount})");
        }

        bool trollsOn = ModSettings.TrollsOn;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollsFeature.IsEnabled:37", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollsFeature.IsEnabled:37", RuleLog.StatusSeconds,
                $"TrollsFeature.IsEnabled: returns {trollsOn}");
        }

        return trollsOn;
    }

    public bool Start()
    {
        if (!_installed)
        {
            ModLog.Warn(
                $"TrollsFeature: switched on, but the trolls were not set up at start - restart the game to get them " +
                $"(tick {Environment.TickCount})");
            bool startResult = _installed;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollsFeature.Start:46", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollsFeature.Start:46", RuleLog.StatusSeconds,
                    $"TrollsFeature.Start: returns {startResult}");
            }

            return startResult;
        }

        bool tabs = HubTabs.AddTrolls();
        Running = true;
        ModLog.Verbose("TrollsFeature: started (tabs " + tabs + ", ticks on)");
        return tabs && Running;
    }

    public bool Stop()
    {
        Running = false;
        bool tabs = HubTabs.Remove(HubTabs.MyTrollsId, HubTabs.WorkId, HubTabs.TrollsId);
        ModLog.Verbose("TrollsFeature: stopped (tabs removed " + tabs + ", ticks off)");
        return tabs && !Running;
    }
}
