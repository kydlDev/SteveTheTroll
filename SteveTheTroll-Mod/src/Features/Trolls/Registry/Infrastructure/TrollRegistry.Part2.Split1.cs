using System;
using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

// Size split of TrollRegistry (PROJECT_RULES 7): the members of TrollRegistry.Part2.cs that did not fit the 500-line limit, unchanged.
internal static partial class TrollRegistry
{

    private static void Save()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.Save", 2d))
        {
            ModLog.Every("TrollRegistry.Save", 2d, $"TrollRegistry.Save: entered (tick {Environment.TickCount})");
        }

        Player p = Player.m_localPlayer;
        if (p == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.Save:487", 2d))
                {
                    ModLog.Every("TrollRegistry.Save:316", 2d,
                        $"TrollRegistry.Save: returns (line 487) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        var lines = new List<string>(Known.Count);
        foreach (TrollInfo t in Known)
        {
            lines.Add(t.Encode());
        }

        p.m_customData[DataKey] = string.Join("\n", lines.ToArray());
    }


    // Harmony hook: src/Integrations/Harmony/TrollsRegistryPatches.cs, TrollRegistry_Death (MIGRATION_DECISIONS A5)
    internal static class Death
    {
        internal static void Postfix(Tameable __instance)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Death.Postfix", 2d))
            {
                ModLog.Every("Death.Postfix", 2d, $"Death.Postfix(__instance={__instance})");
            }

            Character c = __instance != null ? __instance.GetComponent<Character>() : null;
            if (c == null || !TrollTaming.IsTroll(c) || Player.m_localPlayer == null ||
                TrollTaming.Owner(c) != Player.m_localPlayer.GetPlayerID())
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Death.Postfix:521", 2d))
                    {
                        ModLog.Every("Death.Postfix:338", 2d,
                            $"Death.Postfix: returns (line 521) - inputs (__instance={__instance})");
                    }

                    return;
                }
            }

            ZDO zdo = TrollTaming.Zdo(c);
            string id = zdo != null ? zdo.GetString(IdKey) : "";
            if (id.Length > 0)
            {
                MarkDead(id);
            }
        }
    }
}
