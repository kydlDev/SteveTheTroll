// TrollCombatFacts.cs - Attacks and resistances of a troll, as the My trolls page shows them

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

/// <summary>Attacks and resistances of a troll, as the My trolls page shows them.</summary>
internal static class TrollCombatFacts
{
    // "name~Blunt=180,Chop=300~4;..." for the Trolls tab: each attack item's damage x the level and tamed factors, and
    // its AI interval.
    internal static string AttacksOf(Character c)
    {
        if (RuleLog.Due("TrollCombatFacts.AttacksOf", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCombatFacts.AttacksOf", RuleLog.StatusSeconds, $"TrollCombatFacts.AttacksOf(c={c})");
        }

        var h = c as Humanoid;
        var parts = new List<string>();
        if (h != null)
        {
            float factor = (1f + Math.Max(0, c.GetLevel() - 1) * 0.5f) * ModSettings.TamedDamageFactor.Value;
            foreach (ItemDrop.ItemData it in h.GetInventory().GetAllItems())
            {
                string part = AttackPart(it, factor);
                if (part != null)
                {
                    parts.Add(part);
                }
            }
        }

        string joined = string.Join(";", parts.ToArray());
        if (ModLog.DebugOn)
        {
            ModLog.Every("TrollCombatFacts.AttacksOf:242", RuleLog.StatusSeconds,
                $"TrollCombatFacts.AttacksOf: returns {joined} from {parts.Count} attack(s)");
        }

        return joined;
    }

    // One attack as "name~type=damage,...~interval"; null for an item without damage.
    internal static string AttackPart(ItemDrop.ItemData it, float factor)
    {
        HitData.DamageTypes d = it.m_shared.m_damages;
        float[] v =
        {
            d.m_blunt, d.m_slash, d.m_pierce, d.m_chop, d.m_pickaxe, d.m_fire, d.m_frost, d.m_lightning, d.m_poison,
            d.m_spirit
        };
        var dmg = new List<string>();
        for (int i = 0; i < v.Length; i++)
        {
            if (v[i] > 0f)
            {
                dmg.Add(TrollRegistry.DamageNames[i] + "=" + (v[i] * factor).ToString("0",
                    CultureInfo.InvariantCulture));
            }
        }

        string part = null;
        if (dmg.Count > 0)
        {
            string name = Localization.instance != null
                ? Localization.instance.Localize(it.m_shared.m_name)
                : it.m_shared.m_name;
            part = name.Replace("~", "-").Replace(";", ",") + "~" + string.Join(",", dmg.ToArray()) + "~" +
                   it.m_shared.m_aiAttackInterval.ToString("0.#", CultureInfo.InvariantCulture);
        }

        if (RuleLog.Due("TrollCombatFacts.AttackPart:357", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCombatFacts.AttackPart:357", RuleLog.StatusSeconds,
                $"TrollCombatFacts.AttackPart: returns {part}");
        }

        return part;
    }

    internal static string ResistsOf(Character c)
    {
        if (RuleLog.Due("TrollCombatFacts.ResistsOf", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCombatFacts.ResistsOf", RuleLog.StatusSeconds, $"TrollCombatFacts.ResistsOf(c={c})");
        }

        HitData.DamageModifiers m = c.GetDamageModifiers();
        HitData.DamageModifier[] v =
        {
            m.m_blunt, m.m_slash, m.m_pierce, m.m_chop, m.m_pickaxe, m.m_fire, m.m_frost, m.m_lightning, m.m_poison,
            m.m_spirit
        };
        var parts = new List<string>();
        for (int i = 0; i < v.Length; i++)
        {
            parts.Add(TrollRegistry.DamageNames[i] + "=" + v[i]);
        }

        string join = string.Join(",", parts.ToArray());
        if (RuleLog.Due("TrollCombatFacts.ResistsOf:387", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCombatFacts.ResistsOf:387", RuleLog.StatusSeconds,
                $"TrollCombatFacts.ResistsOf: returns {join}");
        }

        return join;
    }
}
