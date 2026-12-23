// SendHomeCommand.cs - D-170 (T-008e): walk to the owner's bed / hub and wait there (silent)

using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Orders.Commands;

/// <summary>D-170 (T-008e): walk to the owner's bed / hub and wait there (silent).</summary>
internal sealed class SendHomeCommand : Command<bool>
{
    internal SendHomeCommand(Character troll)
    {
        if (RuleLog.IsOn() && RuleLog.Due("SendHomeCommand.SendHomeCommand", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SendHomeCommand.SendHomeCommand", RuleLog.StatusSeconds, $"SendHomeCommand.SendHomeCommand(troll={troll})");
        }

        Troll = troll;
    }

    internal Character Troll { get; }
}
