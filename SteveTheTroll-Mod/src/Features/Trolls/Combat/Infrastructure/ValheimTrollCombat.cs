// ValheimTrollCombat.cs - Architecture V2 (D-169): ITrollCombat on the game's Humanoid - the troll's own weapons ...

using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     Architecture V2 (D-169): ITrollCombat on the game's Humanoid - the troll's own weapons (TrollWeapons.Pick),
///     equip, StartAttack.
/// </summary>
internal sealed class ValheimTrollCombat : ITrollCombat
{
    private readonly Humanoid _me;

    internal ValheimTrollCombat(Humanoid me)
    {
        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollCombat.ValheimTrollCombat", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollCombat.ValheimTrollCombat", RuleLog.StatusSeconds,
                $"ValheimTrollCombat.ValheimTrollCombat(me={me})");
        }

        _me = me;
    }

    public bool InAttack => _me.InAttack();
    public bool IsStaggering => _me.IsStaggering();
    public bool IsDead => _me == null || _me.IsDead();

    /// Same weapon choice as D-167 rage: a vertical swing for a low target (horizontal as fall-back), else horizontal
    /// (vertical as fall-back).
    public bool SwingAt(GameObject target, bool low)
    {
        bool started = false;
        if (target != null)
        {
            ItemDrop.ItemData weapon = WeaponFor(low);
            if (weapon == null)
            {
                ModLog.Verbose("ValheimTrollCombat: " + TrollTaming.Tag(_me) + " has no weapon for a " +
                               (low ? "low" : "high") + " swing at " + target.name);
            }
            else
            {
                started = Swing(target, weapon, low);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollCombat.SwingAt:57", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollCombat.SwingAt:57", RuleLog.StatusSeconds,
                $"ValheimTrollCombat.SwingAt: returns {started} - inputs (target={target}, low={low})");
        }

        return started;
    }

    // The weapon for the swing: the preferred attack type first, the other as fall-back. Null when it has none.
    private ItemDrop.ItemData WeaponFor(bool low)
    {
        ItemDrop.ItemData weapon =
            TrollWeapons.Pick(_me, low ? Attack.AttackType.Vertical : Attack.AttackType.Horizontal, true)
            ?? TrollWeapons.Pick(_me, low ? Attack.AttackType.Horizontal : Attack.AttackType.Vertical, false);
        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollCombat.WeaponFor:72", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollCombat.WeaponFor:72", RuleLog.StatusSeconds,
                $"ValheimTrollCombat.WeaponFor: returns {weapon} - inputs (low={low})");
        }

        return weapon;
    }

    // Equips the weapon if needed and starts the attack. Expected outcome: whether the attack started.
    private bool Swing(GameObject target, ItemDrop.ItemData weapon, bool low)
    {
        if (!_me.IsItemEquiped(weapon))
        {
            _me.EquipItem(weapon, false);
        }

        bool started = _me.StartAttack(target.GetComponentInParent<Character>(), false);
        ModLog.Verbose("ValheimTrollCombat: " + TrollTaming.Tag(_me) + " swings (" + (low ? "low" : "high") + ") at " +
                       target.name + " - started " + started);
        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollCombat.Swing:91", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollCombat.Swing:91", RuleLog.StatusSeconds, $"ValheimTrollCombat.Swing: returns {started}");
        }

        return started;
    }
}
