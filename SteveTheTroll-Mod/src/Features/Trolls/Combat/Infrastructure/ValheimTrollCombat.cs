using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;
using SteveTheTroll.Core;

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
        if (RuleLog.IsOn() && ModLog.IsDue("ValheimTrollCombat.ValheimTrollCombat", 2d)) ModLog.Every("ValheimTrollCombat.ValheimTrollCombat", 2d, $"ValheimTrollCombat.ValheimTrollCombat(me={me})");
        _me = me;
    }

    public bool InAttack => _me.InAttack();
    public bool IsStaggering => _me.IsStaggering();
    public bool IsDead => _me == null || _me.IsDead();

    /// Same weapon choice as D-167 rage: a vertical swing for a low target (horizontal as fall-back), else horizontal (vertical as fall-back).
    public bool SwingAt(GameObject target, bool low)
    {
        if (target == null)
        {
            { var returnedAt32 = target != null; if (RuleLog.IsOn() && ModLog.IsDue("ValheimTrollCombat.SwingAt:32", 2d)) ModLog.Every("ValheimTrollCombat.SwingAt:32", 2d, $"ValheimTrollCombat.SwingAt: returns {returnedAt32} (line 32)"); return returnedAt32; }
        }

        ItemDrop.ItemData weapon =
            TrollWeapons.Pick(_me, low ? Attack.AttackType.Vertical : Attack.AttackType.Horizontal, true)
            ?? TrollWeapons.Pick(_me, low ? Attack.AttackType.Horizontal : Attack.AttackType.Vertical, false);
        if (weapon == null)
        {
            ModLog.Verbose("ValheimTrollCombat: " + TrollTaming.Tag(_me) + " has no weapon for a " +
                           (low ? "low" : "high") + " swing at " + target.name);
            { var returnedAt42 = weapon != null; if (RuleLog.IsOn() && ModLog.IsDue("ValheimTrollCombat.SwingAt:42", 2d)) ModLog.Every("ValheimTrollCombat.SwingAt:42", 2d, $"ValheimTrollCombat.SwingAt: returns {returnedAt42} (line 42)"); return returnedAt42; }
        }

        if (!_me.IsItemEquiped(weapon))
        {
            _me.EquipItem(weapon, false);
        }

        bool started = _me.StartAttack(target.GetComponentInParent<Character>(), false);
        ModLog.Verbose("ValheimTrollCombat: " + TrollTaming.Tag(_me) + " swings (" + (low ? "low" : "high") + ") at " +
                       target.name + " - started " + started);
        { var returnedAt53 = started; if (RuleLog.IsOn() && ModLog.IsDue("ValheimTrollCombat.SwingAt:53", 2d)) ModLog.Every("ValheimTrollCombat.SwingAt:53", 2d, $"ValheimTrollCombat.SwingAt: returns {returnedAt53} (line 53)"); return returnedAt53; }
    }
}
