using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

// Size split of TrollRage (PROJECT_RULES 7): the members of TrollRage.cs that did not fit the 500-line limit, unchanged.
internal sealed partial class TrollRage
{

    // user 2026-12-11: the rage uses the secondary attack; a weapon without one swings its primary.
    private void Swing(Humanoid me, Character target)
    {
        ItemDrop.ItemData weapon = TrollWeapons.Pick(me, Attack.AttackType.Horizontal, false) ??
                                   TrollWeapons.Pick(me, Attack.AttackType.Vertical, false);
        if (weapon != null)
        {
            if (!me.IsItemEquiped(weapon))
            {
                me.EquipItem(weapon, false);
            }

            bool secondary = me.StartAttack(target, true);
            if (secondary || me.StartAttack(target, false))
            {
                _swings++;
                if (secondary)
                {
                    _secondarySwings++;
                }

                _next = Time.time + Gap;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Swing:0", 2d))
        {
            ModLog.Every("TrollRage.Swing:0", 2d, $"TrollRage.Swing: done - inputs (target={target}, weapon={weapon})");
        }
    }


    /// D-084: centre-to-centre distance from which the troll's swing reaches the other creature (both body radii +
    /// WeaponReach).
    internal static float ReachTo(Character me, Character other)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.ReachTo", 2d, $"TrollRage.ReachTo(me={me}, other={other})");
        }

        {
            float reachTo = RageRules.Reach(me != null ? me.GetRadius() : 1f, other != null ? other.GetRadius() : 0.5f);
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.ReachTo:508", 2d, $"TrollRage.ReachTo: returns {reachTo} (line 508)");
            }

            return reachTo;
        }
    }
}
