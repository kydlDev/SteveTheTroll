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
    private const float NothingLogPause = 60f;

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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Search", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.Search", RuleLog.StatusSeconds,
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
        TrollFarming.Gather(transform.position, ModSettings.FarmMaxRange.Value, _cands);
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SearchNow", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.SearchNow", RuleLog.StatusSeconds,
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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.PickNear:92", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollFarmer.PickNear:92", RuleLog.StatusSeconds, $"TrollFarmer.PickNear: returns {searchResult}");
            }

            return searchResult;
        });
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.PickNear:99", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.PickNear:99", RuleLog.StatusSeconds, $"TrollFarmer.PickNear: returns {hit.IsSuccess}");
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
        EndExploring();
        // the spot is remembered with the first swing on it (OnSwing), not when the source is only picked
        FarmReservations.Hold(Target, Me);
        SayFarms(item, was, range);
        if (_announce && IsMine())
        {
            Notify.Show(Loc.T("stevethetroll_farm_auto", Shown(), Loc.T(TrollFocus.KeyOf(item))), Notify.Kind.Farm);
        }

        _announce = false;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Found", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.Found", RuleLog.StatusSeconds, $"TrollFarmer.Found: {item} within {range} m, was '{was}'");
        }
    }

    private void EndExploring()
    {
        if (!float.IsNaN(_exploreHeading))
        {
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " found a source after exploring " +
                        _exploreSteps + " step(s)");
        }

        _exploreHeading = float.NaN;
        _exploreSteps = 0;
        _saidNothing = false;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.EndExploring", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.EndExploring", RuleLog.StatusSeconds,
                $"TrollFarmer.EndExploring: {ExploreStepsTotal} step(s) explored in total");
        }
    }

    private void SayFarms(string item, string was, float range)
    {
        string other = Focus.Length > 0 && item != Focus ? " (no " + Focus + " found, farming something else)" : "";
        string before = was != item && was.Length > 0 ? ", was " + was : "";
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " farms " + item + other + " from " + Target.name + " (" +
                    TrollFarming.KindOf(Target) + ") within " + range + " m" + before);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SayFarms", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.SayFarms", RuleLog.StatusSeconds, $"TrollFarmer.SayFarms: {item} from {Target.name}");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.LongSearch", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.LongSearch", RuleLog.StatusSeconds,
                $"TrollFarmer.LongSearch: travelling {Travelling}, item '{CurrentItem}'");
        }
    }

    private void NothingFound(HubInfo hub)
    {
        CurrentItem = "";
        _announce = false;
        _nextSearch = Time.time + NothingWaitSeconds;
        // D-149 (user: "when no suitable resource exists, wait and search again" - not home, and not to the depot):
        // stays where it is
        if (Time.time >= _nextNothingLog)
        {
            _nextNothingLog = Time.time + NothingLogPause;
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " finds nothing to farm within " +
                        ModSettings.FarmMaxRange.Value + " m - waits here and searches again in " +
                        NothingWaitSeconds.ToString("0", CultureInfo.InvariantCulture) + " s");
        }

        // D-189 (user: the message says 1950 m and suggests planting trees / moving the hub): once per farmed-out
        // period, for ordered and automatic trolls alike
        if (IsMine() && !_saidNothing)
        {
            _saidNothing = true;
            float reach = hub != null
                ? HubRules.FarmLeash
                : Mathf.Max(ModSettings.FarmMaxRange.Value, ModSettings.FarmLongRange.Value);
            Notify.Show(Loc.T("stevethetroll_farm_nothing", Shown(), reach.ToString("0", CultureInfo.InvariantCulture)), Notify.Kind.Farm);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.NothingFound", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.NothingFound", RuleLog.StatusSeconds,
                $"TrollFarmer.NothingFound: said nothing {_saidNothing}, next search in {NothingWaitSeconds} s");
        }
    }

    // D-189 (user 2026-11-06): nothing within the near and long range -> the troll walks on (150 m at a time along its
    // heading, turning at the 1950 m leash round its hub), the zones load around it (TrollZones keeps them), and the
    // near search on the way takes over as soon as a source is in range. Only with a hub. Expected outcome: true = it
    // walks to the next exploration point.
    private bool ExploreStep(HubInfo hub)
    {
        if (hub == null || !IsMine() || !TrollHome.OwnerWears(GetComponent<Character>()))
        {
            // no hub, not this client's troll, or slippers off (the trolls walk back to the bed then)
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ExploreStep:227", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollFarmer.ExploreStep:372", RuleLog.StatusSeconds,
                    $"TrollFarmer.ExploreStep: returns false - inputs (hub={hub})");
            }

            return false;
        }

        Vector3 p = transform.position;
        if (float.IsNaN(_exploreHeading))
        {
            Vector3 fwd = transform.forward;
            _exploreHeading = ExploreRules.StartHeading(p.x, p.z, hub.Pos.x, hub.Pos.z,
                Mathf.Atan2(fwd.z, fwd.x) * Mathf.Rad2Deg);
            _exploreSteps = 0;
        }

        float tx;
        float tz;
        float used;
        if (!ExploreRules.Next(new ExploreStart(p.x, p.z, _exploreHeading),
                new ExploreHub(hub.Pos.x, hub.Pos.z, HubRules.RadiusFromMiddle(HubRules.FarmLeash)),
                (x, z) => Spots.IsBad(new Vector3(x, p.y, z)), out tx,
                out tz, out used))
        {
            if (Time.time >= _nextNothingLog)
            {
                ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " explored " + _exploreSteps +
                            " step(s) and every direction up to " + HubRules.FarmLeash.ToString("0", CultureInfo.InvariantCulture) +
                            " m from the hub is spent");
            }

            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ExploreStep:259", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollFarmer.ExploreStep:391", RuleLog.StatusSeconds,
                    $"TrollFarmer.ExploreStep: returns false - inputs (hub={hub})");
            }

            return false;
        }

        _exploreHeading = used;
        _exploreSteps++;
        ExploreStepsTotal++;
        var to = new Vector3(tx, p.y, tz);
        if (ZoneSystem.instance != null)
        {
            to.y = ZoneSystem.instance.GetGroundHeight(to);
        }

        TrollZones.KeepAround(to);
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " finds nothing to farm - explores on (step " +
                    _exploreSteps + ", heading " + used.ToString("F0", CultureInfo.InvariantCulture) + " deg) to " + to.ToString("F0", CultureInfo.InvariantCulture) + ", " +
                    HubGeometry.Flat(to - hub.Pos).ToString("F0", CultureInfo.InvariantCulture) + " m from the hub");
        CurrentItem = "";
        StartTravel(to);
        bool travelling = Travelling;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ExploreStep:286", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.ExploreStep:407", RuleLog.StatusSeconds,
                $"TrollFarmer.ExploreStep: returns {travelling}");
        }

        return travelling;
    }

    // D-163: the long-range search. Expected outcome: true = the troll now walks to a far source.
    private bool SearchFar(int tier, IList<TrollFocus.Goal> goals, HubInfo hub)
    {
        float longRange = ModSettings.FarmLongRange.Value;
        if (longRange <= ModSettings.FarmMaxRange.Value)
        {
            bool searchFar = longRange > ModSettings.FarmMaxRange.Value;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SearchFar:304", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollFarmer.SearchFar:416", RuleLog.StatusSeconds,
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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SearchFar:321", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollFarmer.SearchFar:424", RuleLog.StatusSeconds,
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SearchFar:346", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.SearchFar:440", RuleLog.StatusSeconds,
                $"TrollFarmer.SearchFar: returns {travelling}");
        }

        return travelling;
    }
}
