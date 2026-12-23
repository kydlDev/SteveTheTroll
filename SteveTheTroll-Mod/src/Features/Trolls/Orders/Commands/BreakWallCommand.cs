// BreakWallCommand.cs - D-170 (D-124): break a fortress wall (2-star trolls only - TrollWalls decides)

using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Orders.Commands;

/// <summary>D-170 (D-124): break a fortress wall (2-star trolls only - TrollWalls decides).</summary>
internal sealed class BreakWallCommand : Command<bool>
{
    internal BreakWallCommand(Character troll, GameObject wall, string focus)
    {
        if (RuleLog.IsOn() && RuleLog.Due("BreakWallCommand.BreakWallCommand", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakWallCommand.BreakWallCommand", RuleLog.StatusSeconds,
                $"BreakWallCommand.BreakWallCommand(troll={troll}, wall={wall}, focus={focus})");
        }

        Troll = troll;
        Wall = wall;
        Focus = focus ?? "";
    }

    internal Character Troll { get; }
    internal GameObject Wall { get; }
    internal string Focus { get; }
}
