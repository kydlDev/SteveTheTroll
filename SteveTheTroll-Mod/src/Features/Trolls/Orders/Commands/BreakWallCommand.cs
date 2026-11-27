using KydlCore.Core;
using UnityEngine;
using SteveTheTroll.Core;
using KydlCore.Common;

namespace SteveTheTroll.Features.Trolls.Orders.Commands;

/// <summary>D-170 (D-124): break a fortress wall (2-star trolls only - TrollWalls decides).</summary>
internal sealed class BreakWallCommand : ICommand<bool>
{
    internal BreakWallCommand(Character troll, GameObject wall, string focus)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BreakWallCommand.BreakWallCommand", 2d)) ModLog.Every("BreakWallCommand.BreakWallCommand", 2d, $"BreakWallCommand.BreakWallCommand(troll={troll}, wall={wall}, focus={focus})");
        Troll = troll;
        Wall = wall;
        Focus = focus ?? "";
    }

    internal Character Troll { get; }
    internal GameObject Wall { get; }
    internal string Focus { get; }
}
