// FarmTool.cs - The farming troll's tool (D-061 / D-149), moved out of TrollFarmer unchanged (D-170, ...

using System.Globalization;
using System.Text;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     The farming troll's tool (D-061 / D-149), moved out of TrollFarmer unchanged (D-170, class size). One per
///     farmer. A melee troll attack with chop or pickaxe damage (punch / log swing), not the throw. D-061 (user:
///     Steve's log "went through" logs without hitting): the game's melee hit check of a HORIZONTAL swing runs at the
///     attack height (chest), so it passes over a log lying on the ground; low targets (everything but a standing tree)
///     get the VERTICAL swing, standing trees the horizontal one.
/// </summary>
internal sealed class FarmTool
{
    private const float GiveUpNoWeaponSeconds = 15f;
    private readonly Component _troll;
    private ItemDrop.ItemData _last;
    private float _noWeaponSince = -1f;
    private bool _triedDefaults;

    internal FarmTool(Component troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FarmTool.FarmTool", RuleLog.StatusSeconds))
        {
            ModLog.Every("FarmTool.FarmTool", RuleLog.StatusSeconds, $"FarmTool.FarmTool(troll={troll})");
        }

        _troll = troll;
    }

    /// The tool for `target` (null target: the last tool, else the horizontal one). Expected outcome: null when the
    /// troll carries no fitting melee item.
    internal ItemDrop.ItemData For(Humanoid me, GameObject target)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FarmTool.For", RuleLog.StatusSeconds))
        {
            ModLog.Every("FarmTool.For", RuleLog.StatusSeconds, $"FarmTool.For(me={me}, target={target})");
        }

        ItemDrop.ItemData result = target != null
            ? Pick(me, target.GetComponent<TreeBase>() == null)
            : _last ?? Pick(me, false);
        if (RuleLog.IsOn() && ModLog.IsDue("FarmTool.For:54", RuleLog.StatusSeconds))
        {
            ModLog.Every("FarmTool.For:54", RuleLog.StatusSeconds, $"FarmTool.For: returns {result}");
        }

        return result;
    }

    /// The troll has a tool again: the no-weapon timer stops.
    internal void Found()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"FarmTool.Found: entered (tick {Environment.TickCount})");
        }

        _noWeaponSince = -1f;
    }

    private ItemDrop.ItemData Pick(Humanoid me, bool low)
    {
        Attack.AttackType want = low ? Attack.AttackType.Vertical : Attack.AttackType.Horizontal;
        ItemDrop.ItemData best = TrollWeapons.Pick(me, want, true);
        if (best != null && best != _last)
        {
            _last = best;
            ModLog.Verbose("TrollFarmer: " + TrollTaming.Tag(_troll) + " swings " + best.m_shared.m_name + " (" +
                           best.m_shared.m_attack.m_attackType + ", wanted " + want + " for a "
                           + (low ? "low target" : "standing tree") + ")");
        }

        ItemDrop.ItemData pick = best;
        if (RuleLog.IsOn() && ModLog.IsDue("FarmTool.Pick:88", RuleLog.StatusSeconds))
        {
            ModLog.Every("FarmTool.Pick:88", RuleLog.StatusSeconds, $"FarmTool.Pick: returns {pick}");
        }

        return pick;
    }

    /// D-149 (test run 011447: Steve 1 had no club, the farmer stayed attached for 10 minutes and the idle check saw "a
    /// job"): list what the troll carries, try the game's default items ONCE, and after GiveUpNoWeaponSeconds without a
    /// tool the farmer stops (the idle check tries again after its normal wait). Expected outcome: true = keep the
    /// farmer (it waits for a tool this frame); false = the farmer must remove itself.
    internal bool Wait(Humanoid me)
    {
        if (_noWeaponSince < 0f)
        {
            _noWeaponSince = Time.time;
        }

        bool keep;
        if (!_triedDefaults)
        {
            _triedDefaults = true;
            TryDefaults(me);
            keep = _triedDefaults;
        }
        else
        {
            keep = Time.time - _noWeaponSince < GiveUpNoWeaponSeconds;
            if (!keep)
            {
                ModLog.Warn("TrollFarmer: " + TrollTaming.Tag(_troll) + " still has no tool after " +
                            GiveUpNoWeaponSeconds.ToString("0", CultureInfo.InvariantCulture) + " s - stops farming (tries again later)");
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("FarmTool.Wait:125", RuleLog.StatusSeconds))
        {
            ModLog.Every("FarmTool.Wait:125", RuleLog.StatusSeconds, $"FarmTool.Wait: returns {keep} - inputs (me={me})");
        }

        return keep;
    }

    // First time without a tool: says what the troll carries and asks the game for its default items.
    private void TryDefaults(Humanoid me)
    {
        var items = new StringBuilder();
        foreach (ItemDrop.ItemData it in me.GetInventory().GetAllItems())
        {
            items.Append(it.m_shared.m_name).Append(" (chop ").Append(it.m_shared.m_damages.m_chop.ToString("F0", CultureInfo.InvariantCulture))
                .Append(", pickaxe ").Append(it.m_shared.m_damages.m_pickaxe.ToString("F0", CultureInfo.InvariantCulture))
                .Append(", attack ")
                .Append(it.m_shared.m_attack != null ? it.m_shared.m_attack.m_attackType.ToString() : "none")
                .Append("); ");
        }

        ModLog.Warn("TrollFarmer: " + TrollTaming.Tag(_troll) +
                    " has no melee item with chop / pickaxe damage - carries: " +
                    (items.Length > 0 ? items.ToString() : "nothing") + " - asks the game for its default items");
        try
        {
            me.GiveDefaultItems();
        }
        catch (Exception e)
        {
            ModLog.Warn("TrollFarmer: " + TrollTaming.Tag(_troll) + " GiveDefaultItems failed: " +
                        e.GetType().Name);
        } // last resort: the game's own item setup

        // D-175 (review): "tried" means an attempt was made, not that a tool came back - say which one the troll has
        // now (the farmer still waits GiveUpNoWeaponSeconds for it)
        ItemDrop.ItemData got = TrollWeapons.Pick(me, Attack.AttackType.Vertical, true) ??
                                TrollWeapons.Pick(me, Attack.AttackType.Horizontal, true);
        if (got != null)
        {
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_troll) + " default items gave it " +
                        got.m_shared.m_name + " - a usable farming tool");
        }
        else
        {
            ModLog.Warn("TrollFarmer: " + TrollTaming.Tag(_troll) +
                        " default items gave it no usable farming tool - waits up to " +
                        GiveUpNoWeaponSeconds.ToString("0", CultureInfo.InvariantCulture) + " s");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("FarmTool.TryDefaults:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("FarmTool.TryDefaults:0", RuleLog.StatusSeconds, $"FarmTool.TryDefaults: tool {got} - inputs (me={me})");
        }
    }
}
