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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollWeapons.Pick", 2d))
        {
            ModLog.Every("TrollWeapons.Pick", 2d, $"TrollWeapons.Pick(me={me}, want={want}, tool={tool})");
        }

        ItemDrop.ItemData best = null;
        if (me == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollWeapons.Pick:30", 2d))
                {
                    ModLog.Every("TrollWeapons.Pick:16", 2d,
                        $"TrollWeapons.Pick: returns null (line 30) - inputs (me={me}, want={want}, tool={tool})");
                }

                return null;
            }
        }

        foreach (ItemDrop.ItemData it in me.GetInventory().GetAllItems())
        {
            ItemDrop.ItemData.SharedData s = it.m_shared;
            if (s.m_attack == null || (tool && s.m_damages.m_chop + s.m_damages.m_pickaxe <= 0f))
            {
                continue;
            }

            Attack.AttackType type = s.m_attack.m_attackType;
            if (type == Attack.AttackType.Projectile || type == Attack.AttackType.TriggerProjectile)
            {
                continue;
            }

            if (best == null || type == want || (best.m_shared.m_attack.m_attackType != want &&
                                                 (type == Attack.AttackType.Horizontal ||
                                                  type == Attack.AttackType.Vertical)))
            {
                best = it;
            }
        }

        {
            ItemDrop.ItemData pick = best;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollWeapons.Pick:63", 2d))
            {
                ModLog.Every("TrollWeapons.Pick:63", 2d, $"TrollWeapons.Pick: returns {pick} (line 63)");
            }

            return pick;
        }
    }

    /// Steve (the log / club troll). Expected outcome: true when it carries a troll_log item.
    internal static bool HasClub(Humanoid me)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollWeapons.HasClub", 2d))
        {
            ModLog.Every("TrollWeapons.HasClub", 2d, $"TrollWeapons.HasClub(me={me})");
        }

        bool has = false;
        if (me != null)
        {
            foreach (ItemDrop.ItemData it in me.GetInventory().GetAllItems())
            {
                if (it.m_dropPrefab != null && it.m_dropPrefab.name.StartsWith("troll_log"))
                {
                    has = true;
                    break;
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollWeapons.HasClub:93", 2d))
        {
            ModLog.Every("TrollWeapons.HasClub:93", 2d, $"TrollWeapons.HasClub: returns {has} (line 93) - inputs (me={me})");
        }

        return has;
    }
}
