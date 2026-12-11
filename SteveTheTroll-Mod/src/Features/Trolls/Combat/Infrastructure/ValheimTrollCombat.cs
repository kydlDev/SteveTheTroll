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
        if (RuleLog.IsOn() && ModLog.IsDue("ValheimTrollCombat.ValheimTrollCombat", 2d))
        {
            ModLog.Every("ValheimTrollCombat.ValheimTrollCombat", 2d,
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
        if (target == null)
        {
            {
                bool swingAt = target != null;
                if (RuleLog.IsOn() && ModLog.IsDue("ValheimTrollCombat.SwingAt:32", 2d))
                {
                    ModLog.Every("ValheimTrollCombat.SwingAt:32", 2d,
                        $"ValheimTrollCombat.SwingAt: returns {swingAt} (line 32)");
                }

                return swingAt;
            }
        }

        ItemDrop.ItemData weapon =
            TrollWeapons.Pick(_me, low ? Attack.AttackType.Vertical : Attack.AttackType.Horizontal, true)
            ?? TrollWeapons.Pick(_me, low ? Attack.AttackType.Horizontal : Attack.AttackType.Vertical, false);
        if (weapon == null)
        {
            ModLog.Verbose("ValheimTrollCombat: " + TrollTaming.Tag(_me) + " has no weapon for a " +
                           (low ? "low" : "high") + " swing at " + target.name);
            {
                bool swingAtResult = weapon != null;
                if (RuleLog.IsOn() && ModLog.IsDue("ValheimTrollCombat.SwingAt:42", 2d))
                {
                    ModLog.Every("ValheimTrollCombat.SwingAt:42", 2d,
                        $"ValheimTrollCombat.SwingAt: returns {swingAtResult} (line 42)");
                }

                return swingAtResult;
            }
        }

        if (!_me.IsItemEquiped(weapon))
        {
            _me.EquipItem(weapon, false);
        }

        bool started = _me.StartAttack(target.GetComponentInParent<Character>(), false);
        ModLog.Verbose("ValheimTrollCombat: " + TrollTaming.Tag(_me) + " swings (" + (low ? "low" : "high") + ") at " +
                       target.name + " - started " + started);
        {
            bool startedResult = started;
            if (RuleLog.IsOn() && ModLog.IsDue("ValheimTrollCombat.SwingAt:53", 2d))
            {
                ModLog.Every("ValheimTrollCombat.SwingAt:53", 2d,
                    $"ValheimTrollCombat.SwingAt: returns {startedResult} (line 53)");
            }

            return startedResult;
        }
    }
}
