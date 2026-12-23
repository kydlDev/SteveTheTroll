// ReturnEnd.cs - The troll is back at its hub: its player is told and it goes to work again

using Object = UnityEngine.Object;
using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using KydlCore.Core;
using KydlCore.Features.Diagnostics.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Application;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>The troll is back at its hub: its player is told and it goes to work again.</summary>
internal static class ReturnEnd
{
    internal static void FarmAgain(Character c, string name)
    {
        if (Player.m_localPlayer != null && TrollTaming.Owner(c) == Player.m_localPlayer.GetPlayerID())
        {
            Notify.Show(Loc.T("stevethetroll_hub_return_done", TrollTaming.ShownName(c), name), Notify.Kind.Farm);
        }

        ZDO z = TrollTaming.Zdo(c);
        string focus = z != null ? TrollFocus.Normalize(z.GetString(TrollRegistry.FocusKey)) : "";
        bool full = z != null && BackpackStore.IsFullCached(z);
        ModLog.Verbose($"ReturnEnd.FarmAgain: {TrollTaming.Tag(c)} at {name}, backpack full {full}, focus '{focus}'");
        if (full)
        {
            TrollOrderService.Send(new UnloadCommand(c));
        }
        else
        {
            TrollOrderService.Send(new FarmFocusCommand(c, focus, true));
        }
    }
}
