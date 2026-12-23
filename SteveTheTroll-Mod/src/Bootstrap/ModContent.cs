// ModContent.cs - Adds the items, pieces and prefabs of the features that are on at start

using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Riding.Infrastructure;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;

namespace SteveTheTroll.Bootstrap;

/// <summary>Which features were on at start, so that their items and pieces exist in the game.</summary>
internal readonly record struct ModContent
{
    private ModContent(bool slippers, bool costume, bool trolls, bool hubs, bool riding)
    {
        Slippers = slippers;
        Costume = costume;
        Trolls = trolls;
        Hubs = hubs;
                Riding = riding;
        ModLog.Verbose($"ModContent: riding {riding}, hubs {hubs}, trolls {trolls}");
    }

    internal bool Slippers { get; }
    internal bool Costume { get; }
    internal bool Trolls { get; }
    internal bool Hubs { get; }
    internal bool Riding { get; }

    /// Adds what the features that are on need; a feature switched on later needs a restart.
    internal static ModContent Install()
    {
        bool slippers =
            ModSettings.SlippersOn &&
            SlipperItem.Install(); // T-007: needs the bundle (icon) and the vanilla prefabs (added later by KydlCore)
        bool costume =
            ModSettings.CostumeOn &&
            CostumeItems
                .Install(); // T-009d: costume helmet / chest / legs + Troll Club (bundle parts, vanilla prefabs)
        bool trolls = false;
        bool hubs = false;
        bool riding = false;
        if (ModSettings.TrollsOn)
        {
            DepotPrefab.Install(); // D-064: troll depot frame prefab (vanilla prefabs)
            DepotGround.Install(); // D-103: own level-ground terrain op for the depot spots
            // T-008a: the game's Troll becomes tameable (vanilla prefabs, added later by KydlCore)
            TrollTaming.Install();
            if (ModSettings.RidingOn)
            {
                riding = RideItem.Install(); // T-213: the Troll Halter and Seat item
            }

            trolls = true;
            if (ModSettings.HubsOn)
            {
                HubPrefab.Install();
                hubs = true;
            } // D-135: the Troll Hub piece (needs the level op above)
        }

        var made = new ModContent(slippers, costume, trolls, hubs, riding);
        ModLog.Verbose($"ModContent.Install: {made}");
        return made;
    }
}
