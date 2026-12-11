using System;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;

namespace SteveTheTroll.Features.Trolls.Combat.Execution;

/// <summary>
///     D-175 (Architecture V2, P5 combat slice): performs "attack this creature" for the troll / creature the adapter
///     is working on. `forceTarget` = TrollGuard.Order (the FORCED target TrollGuard.Keep puts back before every AI
///     step, D-082); when that refuses, `setTarget` = the game's SetTarget + Alert. Ownership of the troll is checked
///     HERE. The delegates are bound once (no closure per call). Game-free, unit-tested.
/// </summary>
internal sealed class CombatExecutor
{
    internal const string NotOwner = "not the troll's owner - nothing performed",
        Forced = "forced target",
        Plain = "target set";

    private readonly Func<bool> _forceTarget;
    private readonly Action _setTarget;

    internal CombatExecutor(Func<bool> forceTarget, Action setTarget)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"CombatExecutor.CombatExecutor(forceTarget={forceTarget}, setTarget={setTarget})");
        }

        _forceTarget = forceTarget;
        _setTarget = setTarget;
    }

    /// Expected outcome: Success("forced target" / "target set") when issued, Rejected when this client does not own
    /// the troll (nothing ran).
    internal OperationResponse<string> Attack(ITrollOwnership troll)
    {
        if (RuleLog.Due("CombatExecutor.Attack", 2d))
        {
            RuleLog.Every("CombatExecutor.Attack", 2d, $"CombatExecutor.Attack(troll={troll})");
        }

        if (troll == null || !troll.IsOwner)
        {
            {
                var rejected = OperationResponse<string>.Rejected(NotOwner);
                if (RuleLog.Due("CombatExecutor.Attack:38", 2d))
                {
                    RuleLog.Every("CombatExecutor.Attack:38", 2d,
                        $"CombatExecutor.Attack: returns {rejected} (line 38)");
                }

                return rejected;
            }
        }

        if (_forceTarget != null && _forceTarget())
        {
            {
                var success = OperationResponse<string>.Success(Forced);
                if (RuleLog.Due("CombatExecutor.Attack:43", 2d))
                {
                    RuleLog.Every("CombatExecutor.Attack:43", 2d,
                        $"CombatExecutor.Attack: returns {success} (line 43)");
                }

                return success;
            }
        }

        if (_setTarget != null)
        {
            _setTarget();
        }

        {
            var attackResult = OperationResponse<string>.Success(Plain);
            if (RuleLog.Due("CombatExecutor.Attack:51", 2d))
            {
                RuleLog.Every("CombatExecutor.Attack:51", 2d,
                    $"CombatExecutor.Attack: returns {attackResult} (line 51)");
            }

            return attackResult;
        }
    }
}
