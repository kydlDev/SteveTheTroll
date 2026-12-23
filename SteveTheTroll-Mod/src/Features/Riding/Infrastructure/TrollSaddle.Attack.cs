// TrollSaddle.Attack.cs - The rider's mouse buttons swing the troll's own weapon

using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Riding.Domain;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>The rider's mouse buttons swing the troll's own weapon.</summary>
internal sealed partial class TrollSaddle
{
    // The mouse buttons attack with the troll's own weapon; held = keeps attacking.
    private void FireAttack()
    {
        bool primary = ZInput.GetButton("Attack") || ZInput.GetButton("JoyAttack") || TestAttack;
        bool secondary = ZInput.GetButton("SecondaryAttack") ||
                         (ZInput.GetButton("JoyAltKeys") && ZInput.GetButton("JoyAttack"));
        if ((primary || secondary) && !_human.InAttack())
        {
            Swing(secondary);
        }

        if (RuleLog.Due("TrollSaddle.FireAttack:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.FireAttack:0", RuleLog.StatusSeconds,
                $"TrollSaddle.FireAttack: done - primary {primary}, secondary {secondary}");
        }
    }

    // The troll's attacks are its items, not the weapon's secondary mode: left = a horizontal swing (punch / log
    // swing), secondary = the overhead / chopping one when it has one.
    private void Swing(bool secondary)
    {
        ItemDrop.ItemData weapon = secondary
            ? TrollWeapons.Pick(_human, Attack.AttackType.Vertical, true) ??
              TrollWeapons.Pick(_human, Attack.AttackType.Vertical, false)
            : TrollWeapons.Pick(_human, Attack.AttackType.Horizontal, false);
        if (weapon != null && !_human.IsItemEquiped(weapon))
        {
            _human.EquipItem(weapon, false);
        }

        Attacking = true;
        bool started = weapon != null && _human.StartAttack(null, false);
        Attacking = false;

        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollSaddle.attack", 1d,
                $"TrollSaddle: {(secondary ? "secondary" : "primary")} attack asked - started {started}, weapon " +
                $"{(weapon != null ? weapon.m_shared.m_name : "none")}");
        }

        if (RuleLog.Due("TrollSaddle.Swing:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.Swing:0", RuleLog.StatusSeconds,
                $"TrollSaddle.Swing: done - started {started} - inputs (secondary={secondary})");
        }
    }
}
