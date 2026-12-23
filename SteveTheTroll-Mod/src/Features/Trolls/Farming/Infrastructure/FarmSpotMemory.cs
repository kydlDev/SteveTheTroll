// FarmSpotMemory.cs - User 2026-10-31 (D-163): (1) beyond FarmMaxRange the troll walks to the nearest source ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     User 2026-10-31 (D-163): (1) beyond FarmMaxRange the troll walks to the nearest source the game knows of, (2) it
///     remembers where it farmed last (ZDO key stt_spot, so the memory survives a re-created troll and a new farmer
///     component) and goes back there after emptying its backpack. Far places it could not reach are skipped for a
///     while. D-170: moved out of TrollFarmer unchanged (class size). One per farmer.
/// </summary>
internal sealed class FarmSpotMemory
{
    internal const string SpotKey = "stt_spot";
    internal const float FarBadSeconds = 120f;
    internal const float FarBadRadius = 30f;
    private readonly List<KeyValuePair<Vector3, float>> _badFar = new();
    private readonly Component _troll;

    internal FarmSpotMemory(Component troll)
    {
        if (RuleLog.IsOn() && RuleLog.Due("FarmSpotMemory.FarmSpotMemory", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmSpotMemory.FarmSpotMemory", RuleLog.StatusSeconds, $"FarmSpotMemory.FarmSpotMemory(troll={troll})");
        }

        _troll = troll;
    }

    /// The place of the last source this troll worked on (its ZDO). Expected outcome: false when it has none.
    internal bool Spot(out Vector3 spot)
    {
        if (RuleLog.IsOn() && RuleLog.Due("FarmSpotMemory.Spot", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmSpotMemory.Spot", RuleLog.StatusSeconds, $"FarmSpotMemory.Spot: entered (tick {Environment.TickCount})");
        }

        spot = Vector3.zero;
        ZNetView view = _troll.GetComponent<ZNetView>();
        if (view == null || !view.IsValid())
        {
            bool spotResult = spot != Vector3.zero;
            if (RuleLog.IsOn() && RuleLog.Due("FarmSpotMemory.Spot:44", RuleLog.StatusSeconds))
            {
                RuleLog.Every("FarmSpotMemory.Spot:44", RuleLog.StatusSeconds,
                    $"FarmSpotMemory.Spot: returns {spotResult}");
            }

            return spotResult;
        }

        spot = view.GetZDO().GetVec3(SpotKey, Vector3.zero);
        bool spotValue = spot != Vector3.zero;
        if (RuleLog.IsOn() && RuleLog.Due("FarmSpotMemory.Spot:48", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmSpotMemory.Spot:48", RuleLog.StatusSeconds, $"FarmSpotMemory.Spot: returns {spotValue}");
        }

        return spotValue;
    }

    /// Remembers `at` (owner only - never a network write on another client). Expected outcome: whether it was written.
    internal bool Remember(Vector3 at)
    {
        ZNetView view = _troll.GetComponent<ZNetView>();
        bool mine = view != null && view.IsValid() && view.IsOwner();
        if (mine)
        {
            Vector3 previous;
            if (Spot(out previous) && HubGeometry.Flat(previous - at) > 1f)
            {
                // 2026-11-09 (agent24-y2: an injected spot was replaced 0.1 s later by a swing at a new source and
                // nothing in the log said so)
                ModLog.Verbose("FarmSpotMemory: " + TrollTaming.Tag(_troll) + " spot " + previous.ToString("F0", CultureInfo.InvariantCulture) +
                               " replaced by " + at.ToString("F0", CultureInfo.InvariantCulture) + " (" +
                               HubGeometry.Flat(previous - at).ToString("F0", CultureInfo.InvariantCulture) + " m apart)");
            }

            view.GetZDO().Set(SpotKey, at);
        }
        else
        {
            ModLog.Verbose("FarmSpotMemory: " + TrollTaming.Tag(_troll) + " spot " + at.ToString("F0", CultureInfo.InvariantCulture) +
                           " not written (not the owner)");
        }

        bool remember = mine;
        if (RuleLog.IsOn() && RuleLog.Due("FarmSpotMemory.Remember:73", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmSpotMemory.Remember:73", RuleLog.StatusSeconds,
                $"FarmSpotMemory.Remember: returns {remember}");
        }

        return remember;
    }

    /// `p` is within FarBadRadius of a far place given up less than FarBadSeconds ago. Expected outcome: false for a
    /// fresh place.
    internal bool IsBad(Vector3 p)
    {
        if (RuleLog.IsOn() && RuleLog.Due("FarmSpotMemory.IsBad", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmSpotMemory.IsBad", RuleLog.StatusSeconds, $"FarmSpotMemory.IsBad(p={p})");
        }

        for (int i = _badFar.Count - 1; i >= 0; i--)
        {
            if (Time.time >= _badFar[i].Value)
            {
                _badFar.RemoveAt(i);
                continue;
            }

            Vector3 d = _badFar[i].Key - p;
            d.y = 0f;
            if (d.sqrMagnitude <= FarBadRadius * FarBadRadius)
            {
                if (RuleLog.IsOn() && RuleLog.Due("FarmSpotMemory.IsBad:92", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("FarmSpotMemory.IsBad:92", RuleLog.StatusSeconds,
                        $"FarmSpotMemory.IsBad: returns true - inputs (p={p})");
                }

                return true;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("FarmSpotMemory.IsBad:96", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmSpotMemory.IsBad:96", RuleLog.StatusSeconds,
                $"FarmSpotMemory.IsBad: returns false - inputs (p={p})");
        }

        return false;
    }

    /// D-163: the nearest source beyond FarmMaxRange (up to FarmLongRange) the game knows of, outside the bed's no-hit
    /// ring, inside the hub's farm leash, not a given-up place. Expected outcome: true with its position and item when
    /// one exists.
    internal bool FindFar(Vector3 from, int tier, IList<TrollFocus.Goal> goals, HubInfo hub, out Vector3 pos,
        out string item)
    {
        var noHitCircles =
            new List<NoHitCircle>(TrollNoHit
                // D-214: the bed's circle and every Troll Hub's (a copy - the shared list is rebuilt by every zone
                // check)
                .Circles());
        Func<Vector3, bool> farSkip = p => IsBad(p)
                                           || TrollNoHit.InsideAny(noHitCircles, p)
                                           || (hub != null &&
                                               !HubRules.FarmAllowed(true, HubGeometry.FromEdge(hub.Pos, p)));
        bool found = TrollFarming.FindFar(from,
            new TrollFarming.SearchRange(ModSettings.FarmLongRange.Value, ModSettings.FarmMaxRange.Value), tier,
            goals, farSkip, out pos, out item);
        ModLog.Verbose("TrollFarmer: " + TrollTaming.Tag(_troll) + " long-range search: " + TrollFarming.LastFar);
        return found;
    }

    /// Gives a far place up for FarBadSeconds. Expected outcome: one more bad place.
    internal int GiveUp(Vector3 p)
    {
        _badFar.Add(new KeyValuePair<Vector3, float>(p, Time.time + FarBadSeconds));
        ModLog.Verbose("FarmSpotMemory: " + TrollTaming.Tag(_troll) + " skips " + p.ToString("F0", CultureInfo.InvariantCulture) + " for " +
                       FarBadSeconds.ToString("0", CultureInfo.InvariantCulture) + " s (" + _badFar.Count + " bad far place(s))");
        int count = _badFar.Count;
        if (RuleLog.IsOn() && RuleLog.Due("FarmSpotMemory.GiveUp:121", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmSpotMemory.GiveUp:121", RuleLog.StatusSeconds,
                $"FarmSpotMemory.GiveUp: returns {count}");
        }

        return count;
    }
}
