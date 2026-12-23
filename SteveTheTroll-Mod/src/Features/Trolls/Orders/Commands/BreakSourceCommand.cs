// BreakSourceCommand.cs - D-170 (T-008d / D-065): break THIS source first, then farm on with the focus

using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Orders.Commands;

/// <summary>D-170 (T-008d / D-065): break THIS source first, then farm on with the focus.</summary>
internal sealed class BreakSourceCommand : Command<bool>
{
    internal BreakSourceCommand(Character troll, GameObject source, string focus)
    {
        if (RuleLog.IsOn() && RuleLog.Due("BreakSourceCommand.BreakSourceCommand", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakSourceCommand.BreakSourceCommand", RuleLog.StatusSeconds,
                $"BreakSourceCommand.BreakSourceCommand(troll={troll}, source={source}, focus={focus})");
        }

        Troll = troll;
        Source = source;
        Focus = focus ?? "";
    }

    internal Character Troll { get; }
    internal GameObject Source { get; }
    internal string Focus { get; }
}
