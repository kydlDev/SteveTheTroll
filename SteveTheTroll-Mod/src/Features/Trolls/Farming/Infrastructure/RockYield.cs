// RockYield.cs - Whether a rock or another breakable thing gives an item

using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>Whether a rock or another breakable thing gives an item.</summary>
internal static class RockYield
{
    // Not a tree or a log: a mine rock, an object that drops items when destroyed, or one that turns into another
    // object (D-126: giant_skull -> giant_skull_frac -> BlackMarble).
    internal static bool YieldsRock(GameObject source, string item, int depth)
    {
        bool yields;
        MineRock5 rock5 = source.GetComponent<MineRock5>();
        MineRock rock = rock5 != null ? null : source.GetComponent<MineRock>();
        if (rock5 != null)
        {
            yields = TrollFarming.Has(rock5.m_dropItems, item);
        }
        else if (rock != null)
        {
            yields = TrollFarming.Has(rock.m_dropItems, item);
        }
        else
        {
            DropOnDestroyed drop = source.GetComponent<DropOnDestroyed>();
            Destructible des = source.GetComponent<Destructible>();
            bool drops = drop != null && TrollFarming.Has(drop.m_dropWhenDestroyed, item);
            yields = drops || (des != null && des.m_spawnWhenDestroyed != null &&
                               TrollFarming.Yields(des.m_spawnWhenDestroyed, item, depth + 1));
        }

        if (RuleLog.Due("RockYield.YieldsRock:171", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RockYield.YieldsRock:171", RuleLog.StatusSeconds,
                $"RockYield.YieldsRock: returns {yields} - inputs (source={source}, item={item}, " +
                $"depth={depth})");
        }

        return yields;
    }
}
