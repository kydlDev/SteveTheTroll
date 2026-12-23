// TrollRegistry.Part2.Split1.cs - Size split of TrollRegistry (PROJECT_RULES 7): the members of TrollRegistry.Part2.cs ...

using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

// Size split of TrollRegistry (PROJECT_RULES 7): the members of TrollRegistry.Part2.cs that did not fit the 500-line
// limit, unchanged.
internal static partial class TrollRegistry
{
    private static void Save()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Save", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.Save", RuleLog.StatusSeconds, $"TrollRegistry.Save: entered (tick {Environment.TickCount})");
        }

        Player p = Player.m_localPlayer;
        if (p == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Save:487", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollRegistry.Save:487", RuleLog.StatusSeconds,
                    $"TrollRegistry.Save: returns (tick {Environment.TickCount})");
            }

            return;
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
            if (RuleLog.IsOn() && RuleLog.Due("Death.Postfix", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Death.Postfix", RuleLog.StatusSeconds, $"Death.Postfix(__instance={__instance})");
            }

            Character c = __instance != null ? __instance.GetComponent<Character>() : null;
            if (c == null || !TrollTaming.IsTroll(c) || Player.m_localPlayer == null ||
                TrollTaming.Owner(c) != Player.m_localPlayer.GetPlayerID())
            {
                if (RuleLog.IsOn() && RuleLog.Due("Death.Postfix:521", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("Death.Postfix:521", RuleLog.StatusSeconds,
                        $"Death.Postfix: returns - inputs (__instance={__instance})");
                }

                return;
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
