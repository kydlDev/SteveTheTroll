using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Orders.Commands;

/// <summary>D-170 (T-008e): walk to the owner's bed / hub and wait there (silent).</summary>
internal sealed class SendHomeCommand : ICommand<bool>
{
    internal SendHomeCommand(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SendHomeCommand.SendHomeCommand", 2d))
        {
            ModLog.Every("SendHomeCommand.SendHomeCommand", 2d, $"SendHomeCommand.SendHomeCommand(troll={troll})");
        }

        Troll = troll;
    }

    internal Character Troll { get; }
}
