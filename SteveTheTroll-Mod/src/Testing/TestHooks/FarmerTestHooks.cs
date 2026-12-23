// FarmerTestHooks.cs - Test hooks: what the farming trolls work on

using System.Linq;
using SteveTheTroll.Core;
using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>Test hooks: what the farming trolls work on.</summary>
internal static class FarmerTestHooks
{
    private static int _maxOnOne = -1;
    private static float _watchStart = -1f;
    private static string _maxWhere = "";

    /// D-180 (instruction-latency, analysis option A: the order's latency is a STATE, not a distance): the troll's
    /// farmer is in its home mode.
    [TestHook("stt.goingHome")]
    internal static bool GoingHome(GameObject troll)
    {
        TrollFarmer f = troll.GetComponent<TrollFarmer>();
        return f != null && f.GoingHome;
    }

    /// 2026-11-09 (analysis of instruction-latency: separate "order accepted / home mode set" from "the troll is
    /// allowed to walk"): true when the farming gate would now choose GoHome for this troll (FarmGatePeek.Of,
    /// read-only). False when a fight target, a follow order or a running recovery manoeuvre comes first - the reason
    /// is logged (once per second) so a failed test says which one it was. Expected outcome: true after a home order on
    /// a troll that is not fighting, following or recovering.
    [TestHook("stt.gateGoesHome")]
    internal static bool GateGoesHome(GameObject troll)
    {
        TrollFarmer f = troll.GetComponent<TrollFarmer>();
        if (f == null)
        {
            return false;
        }

        string gate = FarmGatePeek.Of(f);
        bool goes = gate.StartsWith("GoHome", StringComparison.Ordinal);
        if (!goes && ModLog.IsDue("stt.gateGoesHome", 1d))
        {
            ModLog.Info("FarmerTestHooks: the farming gate would not walk the troll home: " + gate);
        }

        return goes;
    }

    /// The most own farmers working on ONE source right now (0 = none farms anything). Logs which source when 2 or more
    /// share one.
    [TestHook("stt.farmersOnOneSource")]
    internal static int FarmersOnOneSource()
    {
        var on = new Dictionary<GameObject, int>();
        foreach (TrollFarmer f in Object.FindObjectsByType<TrollFarmer>(FindObjectsSortMode.None))
        {
            GameObject g = f != null ? f.Target : null;
            if (g != null)
            {
                int n;
                on[g] = on.TryGetValue(g, out n) ? n + 1 : 1;
            }
        }

        int most = 0;
        foreach (KeyValuePair<GameObject, int> kv in on)
        {
            if (kv.Value > most)
            {
                most = kv.Value;
                _maxWhere = kv.Key.name + " at " + kv.Key.transform.position.ToString("F0",
                    CultureInfo.InvariantCulture);
            }
        }

        if (most > _maxOnOne)
        {
            _maxOnOne = most;
            if (most > 1)
            {
                ModLog.Info("FarmerTestHooks: " + most + " trolls work on the same source " + _maxWhere);
            }
        }

        return most;
    }

    /// Polls stt.farmersOnOneSource every frame of a `wait until` for `seconds` (the highest is kept for
    /// stt.farmersOnOneSourceMax), then answers true.
    [TestHook("stt.watchFarmers")]
    internal static bool WatchFarmers(float seconds)
    {
        if (_watchStart < 0f)
        {
            _watchStart = Time.time;
            _maxOnOne = -1;
        }

        FarmersOnOneSource();
        if (Time.time - _watchStart < seconds)
        {
            return false;
        }

        _watchStart = -1f;
        return true;
    }

    /// The highest number of farmers seen on one source during the last stt.watchFarmers.
    [TestHook("stt.farmersOnOneSourceMax")]
    internal static int FarmersOnOneSourceMax()
    {
        return _maxOnOne;
    }
}
