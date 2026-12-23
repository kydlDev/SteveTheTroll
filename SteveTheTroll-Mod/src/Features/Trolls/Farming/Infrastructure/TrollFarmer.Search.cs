// TrollFarmer.Search.cs - The search for the next job of the farming troll (a part of TrollFarmer, split out of ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     The search for the next job of the farming troll (a part of TrollFarmer, split out of Part2, release gate G04).
/// </summary>
internal sealed partial class TrollFarmer
{

    // D-051: focus first, then the other allowed items, within QuickRange -> FarmRange -> MaxRange of the troll
    // (TargetSelection decides the order); then the long range.
    private void Search()
    {
        _nextSearch = Time.time + SearchSeconds;
        // 2026-11-08 (spot-return race, agent24 lab52c): the full check (2 s) and the search (3 s) run on separate
        // timers - a full backpack must end the search BEFORE it picks a new source, or the pick would overwrite where
        // the troll worked with a spot next to the bed. D-174: on the way to the remembered spot the near search only
        // runs close to it
        bool skipped = (!IsFull && Full()) || (Travelling &&
                                               !TargetRules.NearSearchWhileTravelling(_toSpot,
                                                   HubGeometry.Flat(_travelTo - transform.position)));
        if (!skipped)
        {
            SearchNow();
        }

        if (RuleLog.Due("TrollFarmer.Search", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.Search", RuleLog.StatusSeconds,
                $"TrollFarmer.Search: skipped {skipped}, travelling {Travelling} (tick {Environment.TickCount})");
        }
    }

    private void SearchNow()
    {
        ResetTries();
        const int tier = TamingRules.TamedToolTier; // D-059: tamed trolls break any tree / rock (TrollFarmHits)
        // D-058: focus item first, then the default priority
        List<TrollFocus.Goal> goals = TrollFocus.SearchOrder(Focus);
        // D-084: one pass over the scene per search
        FarmGather.Gather(transform.position, ModSettings.FarmMaxRange.Value, _cands);
        HubInfo hub = HubRegistry.For(GetComponent<Character>());
        float[] ranges = new[]
            { ModSettings.FarmQuickRange.Value, ModSettings.FarmRange.Value, ModSettings.FarmMaxRange.Value };
        OperationResponse<SelectionHit> hit = PickNear(tier, goals, hub, ranges);
        if (hit.IsSuccess)
        {
            Found(goals[hit.Value.GoalIndex].Item, ranges[hit.Value.RangeIndex]);
        }
        else
        {
            ModLog.Verbose("TrollFarmer: " + TrollTaming.Tag(this) + " near search: " + hit.Reason);
            LongSearch(tier, goals, hub);
        }

        if (RuleLog.Due("TrollFarmer.SearchNow", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.SearchNow", RuleLog.StatusSeconds,
                $"TrollFarmer.SearchNow: found {hit.IsSuccess}, {goals.Count} goal(s), tier {tier}");
        }
    }

    private OperationResponse<SelectionHit> PickNear(int tier, List<TrollFocus.Goal> goals, HubInfo hub, float[] ranges)
    {
        // D-159: a troll with a hub does not farm further than HubRules.FarmLeash (1950 m) from it
        Func<GameObject, bool> skip = hub == null
            ? (Func<GameObject, bool>)IsBad
            : g => IsBad(g) || !HubRules.FarmAllowed(true, HubGeometry.FromEdge(hub.Pos, g.transform.position));
        OperationResponse<SelectionHit> hit = TargetSelection.FirstHit(ranges, goals, (range, goal) =>
        {
            Target = TrollFarming.FindIn(_cands, new TrollFarming.SearchSphere(transform.position, range),
                transform.position, goal, tier, out _hit,
                skip);
            bool searchResult = Target != null;
            if (RuleLog.Due("TrollFarmer.PickNear:92", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollFarmer.PickNear:92", RuleLog.StatusSeconds, $"TrollFarmer.PickNear: returns {searchResult}");
            }

            return searchResult;
        });
        if (RuleLog.Due("TrollFarmer.PickNear:99", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.PickNear:99", RuleLog.StatusSeconds, $"TrollFarmer.PickNear: returns {hit.IsSuccess}");
        }

        return hit;
    }

    /// A source is in range: the troll farms it. `item` is what it farms, `range` how far it was found.
    private void Found(string item, float range)
    {
        string was = CurrentItem;
        CurrentItem = item;
        if (Travelling && _toSpot)
        {
            FarmHomeTrip.Note(GetComponent<Character>(), TripGrammar.SpotSource, Target != null ? Target.name : "");
            SetSpotWalk(false);
        }

        Travelling = false;
        _explorer.Found();
        // the spot is remembered with the first swing on it (OnSwing), not when the source is only picked
        FarmReservations.Hold(Target, Me);
        SayFarms(item, was, range);
        if (_announce && IsMine())
        {
            Notify.Show(Loc.T("stevethetroll_farm_auto", Shown(), Loc.T(TrollFocus.KeyOf(item))), Notify.Kind.Farm);
        }

        _announce = false;
        if (RuleLog.Due("TrollFarmer.Found", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.Found", RuleLog.StatusSeconds, $"TrollFarmer.Found: {item} within {range} m, was '{was}'");
        }
    }

    private void SayFarms(string item, string was, float range)
    {
        string other = Focus.Length > 0 && item != Focus ? " (no " + Focus + " found, farming something else)" : "";
        string before = was != item && was.Length > 0 ? ", was " + was : "";
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " farms " + item + other + " from " + Target.name + " (" +
                    KindOfTarget + ") within " + range + " m" + before);
        if (RuleLog.Due("TrollFarmer.SayFarms", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.SayFarms", RuleLog.StatusSeconds, $"TrollFarmer.SayFarms: {item} from {Target.name}");
        }
    }

    // User 2026-10-31: nothing within FarmMaxRange -> the long-range search (FarmLongRange, 500 m) walks to the nearest
    // source the game knows of; on the way the near search above runs again every SearchSeconds (the zone loads around
    // the troll) and takes over as soon as a source is in range.
    private void LongSearch(int tier, List<TrollFocus.Goal> goals, HubInfo hub)
    {
        if (Travelling)
        {
            Target = null;
            _hit = null;
        }
        else if (!SearchFar(tier, goals, hub) && !ExploreStep(hub))
        {
            NothingFound(hub);
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("TrollFarmer.LongSearch", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.LongSearch", RuleLog.StatusSeconds,
                $"TrollFarmer.LongSearch: travelling {Travelling}, item '{CurrentItem}'");
        }
    }

    private void NothingFound(HubInfo hub)
    {
        CurrentItem = "";
        _announce = false;
        _nextSearch = Time.time + NothingWaitSeconds;
        _explorer.NothingHere(hub, NothingWaitSeconds);
        if (RuleLog.Due("TrollFarmer.NothingFound", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.NothingFound", RuleLog.StatusSeconds,
                $"TrollFarmer.NothingFound: next search in {NothingWaitSeconds} s");
        }
    }

    // D-189: nothing within the near and long range. Expected outcome: true = it walks to the next exploration point.
    private bool ExploreStep(HubInfo hub)
    {
        Vector3? to = _explorer.Next(hub);
        if (to == null)
        {
            return RuleLog.Decision("TrollFarmer.ExploreStep.None", false);
        }

        CurrentItem = "";
        StartTravel(to.Value);
        return RuleLog.Decision("TrollFarmer.ExploreStep", Travelling);
    }

    // D-163: the long-range search. Expected outcome: true = the troll now walks to a far source.
    private bool SearchFar(int tier, IList<TrollFocus.Goal> goals, HubInfo hub)
    {
        float longRange = ModSettings.FarmLongRange.Value;
        if (longRange <= ModSettings.FarmMaxRange.Value)
        {
            bool searchFar = longRange > ModSettings.FarmMaxRange.Value;
            if (RuleLog.Due("TrollFarmer.SearchFar:304", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollFarmer.SearchFar:304", RuleLog.StatusSeconds,
                    $"TrollFarmer.SearchFar: returns {searchFar}");
            }

            return searchFar;
        }

        Vector3 farPos;
        string farItem;
        bool found = Spots.FindFar(transform.position, tier, goals, hub, out farPos, out farItem);
        if (!found)
        {
            bool searchFarResult = found;
            if (RuleLog.Due("TrollFarmer.SearchFar:321", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollFarmer.SearchFar:321", RuleLog.StatusSeconds,
                    $"TrollFarmer.SearchFar: returns {searchFarResult}");
            }

            return searchFarResult;
        }

        CurrentItem = farItem;
        Vector3 away = farPos - transform.position;
        away.y = 0f;
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " finds nothing within " +
                    ModSettings.FarmMaxRange.Value + " m - walks " + away.magnitude.ToString("F0", CultureInfo.InvariantCulture) + " m to a " +
                    farItem + " source at " + farPos.ToString("F0", CultureInfo.InvariantCulture));
        if (_announce && IsMine())
        {
            Notify.Show(Loc.T("stevethetroll_farm_auto", Shown(), Loc.T(TrollFocus.KeyOf(farItem))), Notify.Kind.Farm);
        }

        _announce = false;
        StartTravel(farPos);
        bool travelling = Travelling;
        if (RuleLog.Due("TrollFarmer.SearchFar:346", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.SearchFar:346", RuleLog.StatusSeconds,
                $"TrollFarmer.SearchFar: returns {travelling}");
        }

        return travelling;
    }
}
