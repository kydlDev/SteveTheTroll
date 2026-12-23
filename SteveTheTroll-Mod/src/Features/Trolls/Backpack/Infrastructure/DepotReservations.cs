// DepotReservations.cs - Which troll has a depot spot reserved

using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Application;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>Which troll has a depot spot reserved.</summary>
internal static class DepotReservations
{
    private const int NobodysId = 424242;
    private const int MostReserved = 100;

    internal static bool ReservedByOther(Container c, Character me)
    {
        if (RuleLog.Due("DepotReservations.ReservedByOther", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotReservations.ReservedByOther", RuleLog.StatusSeconds,
                $"DepotReservations.ReservedByOther(c={c}, me={me})");
        }

        KeyValuePair<int, float> r;
        return TrollDepot.Reserved.TryGetValue(c.GetInstanceID(), out r) &&
               DepotRules.ReservedByOther(r.Key, r.Value, me.GetInstanceID(), Time.time, TrollDepot.ReserveSeconds);
    }

    internal static void Reserve(Container c, Character me)
    {
        if (RuleLog.Due("DepotReservations.Reserve", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotReservations.Reserve", RuleLog.StatusSeconds,
                $"DepotReservations.Reserve(c={c}, me={me})");
        }

        if (TrollDepot.Reserved.Count > MostReserved)
        {
            TrollDepot.Reserved.Clear();
        }

        TrollDepot.Reserved[c.GetInstanceID()] = new KeyValuePair<int, float>(me.GetInstanceID(), Time.time);
    }

    /// D-160 (test hooks): reserves a chest for a troll that does not exist, as a troll on its way would.
    internal static void ReserveForTest(Container c)
    {
        if (RuleLog.Due("DepotReservations.ReserveForTest", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotReservations.ReserveForTest", RuleLog.StatusSeconds,
                $"DepotReservations.ReserveForTest(c={c})");
        }

        TrollDepot.Reserved[c.GetInstanceID()] = new KeyValuePair<int, float>(-NobodysId, Time.time);
    }

    internal static void Release(Character me)
    {
        if (RuleLog.Due("DepotReservations.Release", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotReservations.Release", RuleLog.StatusSeconds, $"DepotReservations.Release(me={me})");
        }

        int id = me.GetInstanceID();
        var mine = new List<int>();
        foreach (KeyValuePair<int, KeyValuePair<int, float>> kv in TrollDepot.Reserved)
        {
            if (kv.Value.Key == id)
            {
                mine.Add(kv.Key);
            }
        }

        foreach (int k in mine)
        {
            TrollDepot.Reserved.Remove(k);
        }
    }
}
