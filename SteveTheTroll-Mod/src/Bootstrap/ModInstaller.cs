// ModInstaller.cs - The start and the end of the mod: its page in the F6 menu and its features.

using System.Collections.Generic;
using BepInEx.Configuration;
using KydlCore.Common;
using KydlCore.Core;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Riding.Infrastructure;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;

namespace SteveTheTroll.Bootstrap;

/// <summary>
///     Starts and stops the mod: its settings tab in the F6 menu and its features (through KydlCore's KyModInstaller).
///     Every other tab belongs to a feature, see HubTabs.
/// </summary>
internal sealed class ModInstaller : KyModInstaller
{
    private const int SettingsPlace = 10;

    private readonly ModContent _made;

    internal ModInstaller(ConfigFile config, ModContent made) : base(Plugin.ModGuid, Plugin.ModName, config)
    {
        _made = made;
        ModLog.Verbose($"ModInstaller: made for {Title}");
    }

    internal static ModInstaller Current => Find<ModInstaller>();

    /// <inheritdoc />
    protected override int SettingsOrder => SettingsPlace;

    /// <inheritdoc />
    protected override IEnumerable<IFeature> CreateFeatures()
    {
        IFeature[] features =
        {
            new SlippersFeature(_made.Slippers), new CostumeFeature(_made.Costume), new TrollsFeature(_made.Trolls),
            new HubsFeature(_made.Hubs), new RidingFeature(_made.Riding)
        };
        ModLog.Verbose($"ModInstaller.CreateFeatures: returns {features.Length} feature(s)");
        return features;
    }
}
