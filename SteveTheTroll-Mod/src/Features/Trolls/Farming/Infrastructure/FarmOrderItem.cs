// FarmOrderItem.cs - What a source gives that a troll was ordered to break

using SteveTheTroll.Features.Trolls.Orders.Domain;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>What a source gives that a troll was ordered to break.</summary>
internal static class FarmOrderItem
{
    /// The first known item it yields; its readable prefab name when it yields none of them (D-214).
    internal static string Of(GameObject source)
    {
        string item = ReadableName.FromPrefab(Utils.GetPrefabName(source));
        foreach (TrollFocus.Goal goal in TrollFocus.DefaultOrder)
        {
            if (TrollFarming.Yields(source, goal.Item))
            {
                item = goal.Item;
                break;
            }
        }

        return RuleLog.Decision("FarmOrderItem.Of", item);
    }
}
