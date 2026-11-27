using KydlCore.Core;
using SteveTheTroll.Core;
using KydlCore.Common;

namespace SteveTheTroll.Features.Trolls.Orders.Commands;

/// <summary>D-170 (D-143): walk to the hub / bed and empty the backpack into the depot.</summary>
internal sealed class UnloadCommand : ICommand<bool>
{
    internal UnloadCommand(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("UnloadCommand.UnloadCommand", 2d)) ModLog.Every("UnloadCommand.UnloadCommand", 2d, $"UnloadCommand.UnloadCommand(troll={troll})");
        Troll = troll;
    }

    internal Character Troll { get; }
}
