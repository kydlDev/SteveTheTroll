// AttackTargetCommand.cs - D-170 (D-065): attack this creature

using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Orders.Commands;

/// <summary>D-170 (D-065): attack this creature.</summary>
internal sealed class AttackTargetCommand : Command<bool>
{
    internal AttackTargetCommand(Character troll, Character target)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("AttackTargetCommand.AttackTargetCommand", RuleLog.StatusSeconds))
        {
            ModLog.Every("AttackTargetCommand.AttackTargetCommand", RuleLog.StatusSeconds,
                $"AttackTargetCommand.AttackTargetCommand(troll={troll}, target={target})");
        }

        Troll = troll;
        Target = target;
    }

    internal Character Troll { get; }
    internal Character Target { get; }
}
