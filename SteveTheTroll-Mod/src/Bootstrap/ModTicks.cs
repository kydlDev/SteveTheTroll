// ModTicks.cs - The per-frame work of the trolls and their hubs, in its order

using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Riding.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Presentation.Hub.Commands;
using SteveTheTroll.Presentation.Hub.Registration;
using SteveTheTroll.Presentation.Map;
using SteveTheTroll.Testing;
using UnityEngine;

namespace SteveTheTroll.Bootstrap;

/// <summary>The per-frame work of the trolls and their hubs, in its order.</summary>
internal static class ModTicks
{
    // Where the trolls are and what keeps them there.
    internal static void World()
    {
        TickRunner.Run("TrollRegistry", () => TrollRegistry.Tick());
        TickRunner.Run("RagePreview", () => RagePreview.Tick());
        // D-237: no tamed troll + 200 m from the bed -> one wild troll 50 m ahead
        TickRunner.Run("FirstTroll", () => FirstTroll.Tick());
        // D-084: zones around far own trolls stay loaded (they keep farming)
        TickRunner.Run("TrollZones", () => TrollZones.Tick());
        // D-085: trolls within 500 m of the bed (spawn cap)
        TickRunner.Run("TrollCensus", () => TrollCensus.Tick());
        // D-081: a map pin (costume head icon) per own tamed troll
        TickRunner.Run("TrollMapPins", () => TrollMapPins.Tick());
        // 2026-11-06: a map pin (HUB plaque icon + name) per Troll Hub, not removable by players
        TickRunner.Run("HubMapPins", () => HubMapPins.Tick());
        // D-085: +50 HP/s within 50 m of the bed
        TickRunner.Run("TrollBedHeal", () => TrollBedHeal.Tick());
        // D-159: retry removing empty depots
        TickRunner.Run("TrollDepot", () => TrollDepot.Tick());
        // D-160: read-only health report (full backpacks, hub leash, stale hubs, stuck depots)
        TickRunner.Run("RuntimeHealth", () => RuntimeHealth.Tick());
        if (RuleLog.Due("ModTicks.World", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ModTicks.World", RuleLog.StatusSeconds, 
                $"ModTicks.World: 10 tick(s) run in frame {Time.frameCount}");
        }
    }

    // What the trolls do.
    internal static void Work()
    {
        TickRunner.Run("BackpackVisual", () => BackpackVisual.Tick());
        // T-008c: wood / ores / scrap within 50 m into the backpack
        TickRunner.Run("BackpackPickup", () => BackpackPickup.Tick());
        // D-065: attack key (Mouse 4)
        TickRunner.Run("TrollOrders", () => TrollOrders.Tick());
        // D-119: far trolls sent to die from the My trolls tab
        TickRunner.Run("TrollCommands", () => TrollCommands.Tick());
        // D-065 / D-084: creatures going for the player near a troll
        TickRunner.Run("TrollGuard", () => TrollGuard.Tick());
        // T-008e: slippers off -> own trolls wait at the bed
        TickRunner.Run("TrollHome", () => TrollHome.Tick());
        if (RuleLog.Due("ModTicks.Work", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ModTicks.Work", RuleLog.StatusSeconds, 
                $"ModTicks.Work: 6 tick(s) run in frame {Time.frameCount}");
        }
    }

    // The Troll Hub.
    internal static void Hubs()
    {
        // D-135: set bonus active once -> Troll Hub unlocked
        TickRunner.Run("HubPlacement", () => HubPlacement.Tick());
        // 2026-11-04: Costume / Troll Hub / troll tabs open when their first-time gate is met
        TickRunner.Run("HubTabs", () => HubTabs.Tick());
        // 2026-12-11: a troll inside the hubs stone is put on its platform
        TickRunner.Run("HubKeepOut", () => HubKeepOut.Tick());
        // D-135: half-speed notice
        TickRunner.Run("HubSpeed", () => HubSpeed.Tick());
        // D-135: Escape closes the sign editor
        TickRunner.Run("HubSignMenu", () => HubSignMenu.Tick());
        if (RuleLog.Due("ModTicks.Hubs", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ModTicks.Hubs", RuleLog.StatusSeconds, 
                $"ModTicks.Hubs: 5 tick(s) run in frame {Time.frameCount}");
        }
    }

    // Orders that end and trolls without a job.
    internal static void Orders()
    {
        // D-239: follow ends after 30 s without a command
        TickRunner.Run("TrollFollowTimeout", () => TrollFollowTimeout.Tick());
        // D-062: no job for 2 min -> farms on its own
        TickRunner.Run("TrollIdle", () => TrollIdle.Tick());
        // T-213: after a relog during a ride the troll is freed and sent back to work
        TickRunner.Run("RideRecovery", () => RideRecovery.Tick());
        if (RuleLog.Due("ModTicks.Orders", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ModTicks.Orders", RuleLog.StatusSeconds, 
                $"ModTicks.Orders: 3 tick(s) run in frame {Time.frameCount}");
        }
    }
}
