// TrollWeapons.cs - The troll's melee attacks (punch / log swing, never the throw): the one of the wanted ...

using System;
using KydlCore.Common;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     The troll's melee attacks (punch / log swing, never the throw): the one of the wanted swing direction first.
/// </summary>
internal static class TrollWeapons
{
    /// Expected outcome: the melee item swinging `want` (else any horizontal / vertical melee item, else any melee
    /// item), or null. `tool` = only items with chop or pickaxe damage (farming).
    internal static ItemDrop.ItemData Pick(Humanoid me, Attack.AttackType want, bool tool)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollWeapons.Pick", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWeapons.Pick", RuleLog.StatusSeconds, $"TrollWeapons.Pick(me={me}, want={want}, tool={tool})");
        }

        ItemDrop.ItemData best = null;
        if (me != null)
        {
            foreach (ItemDrop.ItemData it in me.GetInventory().GetAllItems())
            {
                if (Usable(it, tool) && Better(best, it, want))
                {
                    best = it;
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollWeapons.Pick:37", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWeapons.Pick:37", RuleLog.StatusSeconds, $"TrollWeapons.Pick: returns {best}");
        }

        return best;
    }

    // A melee item with an attack (and chop / pickaxe damage when a tool is wanted).
    private static bool Usable(ItemDrop.ItemData it, bool tool)
    {
        ItemDrop.ItemData.SharedData s = it.m_shared;
        bool usable = s.m_attack != null && (!tool || s.m_damages.m_chop + s.m_damages.m_pickaxe > 0f) &&
                      s.m_attack.m_attackType != Attack.AttackType.Projectile &&
                      s.m_attack.m_attackType != Attack.AttackType.TriggerProjectile;
        if (RuleLog.IsOn() && RuleLog.Due("TrollWeapons.Usable:52", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWeapons.Usable:52", RuleLog.StatusSeconds,
                $"TrollWeapons.Usable: returns {usable} - inputs (tool={tool})");
        }

        return usable;
    }

    // The candidate replaces the best one when there is none yet, it has the wanted attack type, or it is a plain swing
    // and the best one is not of the wanted type.
    private static bool Better(ItemDrop.ItemData best, ItemDrop.ItemData it, Attack.AttackType want)
    {
        Attack.AttackType type = it.m_shared.m_attack.m_attackType;
        bool better = best == null || type == want || (best.m_shared.m_attack.m_attackType != want &&
                                                       (type == Attack.AttackType.Horizontal ||
                                                        type == Attack.AttackType.Vertical));
        if (RuleLog.IsOn() && RuleLog.Due("TrollWeapons.Better:68", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWeapons.Better:68", RuleLog.StatusSeconds,
                $"TrollWeapons.Better: returns {better} - inputs (want={want})");
        }

        return better;
    }

    /// Steve (the log / club troll). Expected outcome: true when it carries a troll_log item.
    internal static bool HasClub(Humanoid me)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollWeapons.HasClub", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWeapons.HasClub", RuleLog.StatusSeconds, $"TrollWeapons.HasClub(me={me})");
        }

        bool has = false;
        if (me != null)
        {
            foreach (ItemDrop.ItemData it in me.GetInventory().GetAllItems())
            {
                if (it.m_dropPrefab != null && it.m_dropPrefab.name.StartsWith("troll_log", StringComparison.Ordinal))
                {
                    has = true;
                    break;
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollWeapons.HasClub:97", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWeapons.HasClub:97", RuleLog.StatusSeconds,
                $"TrollWeapons.HasClub: returns {has} - inputs (me={me})");
        }

        return has;
    }
}
