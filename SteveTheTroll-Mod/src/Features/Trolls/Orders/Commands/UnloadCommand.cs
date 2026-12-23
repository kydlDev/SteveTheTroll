// UnloadCommand.cs - D-170 (D-143): walk to the hub / bed and empty the backpack into the depot

using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Orders.Commands;

/// <summary>D-170 (D-143): walk to the hub / bed and empty the backpack into the depot.</summary>
internal sealed class UnloadCommand : Command<bool>
{
    internal UnloadCommand(Character troll)
    {
        if (RuleLog.IsOn() && RuleLog.Due("UnloadCommand.UnloadCommand", RuleLog.StatusSeconds))
        {
            RuleLog.Every("UnloadCommand.UnloadCommand", RuleLog.StatusSeconds, $"UnloadCommand.UnloadCommand(troll={troll})");
        }

        Troll = troll;
    }

    internal Character Troll { get; }
}
