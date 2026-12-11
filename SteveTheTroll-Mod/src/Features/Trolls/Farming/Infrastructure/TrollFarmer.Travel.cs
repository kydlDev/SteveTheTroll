using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     Part of TrollFarmer: the long walk to a remembered spot or home (split out so the class stays under the size
///     limit).
/// </summary>
internal sealed partial class TrollFarmer
{
    internal void StartTravel(Vector3 to, bool toRememberedSpot = false)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.StartTravel", 2d))
        {
            ModLog.Every("TrollFarmer.StartTravel", 2d,
                $"TrollFarmer.StartTravel(to={to}, toRememberedSpot={toRememberedSpot})");
        }

        Travelling = true;
        _travelTo = to;
        _travelStart = Time.time;
        _toSpot = toRememberedSpot;
        if (toRememberedSpot)
        {
            SetSpotWalk(true); // D-175: survives the troll's object being re-created on the way (zone reload)
        }

        _nextSearch =
            // the normal search runs every SearchSeconds on the way: the zone loads, the near sources show up
            Time.time + SearchSeconds;
    }

    private void SetSpotWalk(bool on)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SetSpotWalk", 2d))
        {
            ModLog.Every("TrollFarmer.SetSpotWalk", 2d, $"TrollFarmer.SetSpotWalk(on={on})");
        }

        ZNetView v = GetComponent<ZNetView>();
        if (v != null && v.IsValid() && v.IsOwner() && v.GetZDO().GetBool(SpotWalkKey) != on)
        {
            v.GetZDO().Set(SpotWalkKey, on);
        }
    }

    /// D-175: a walk back to the remembered spot was running when this farmer was made (the object was re-created):
    /// walk on. Expected outcome: true when it resumed.
    internal bool ResumeSpotWalk()
    {
        ZNetView v = GetComponent<ZNetView>();
        if (v == null || !v.IsValid() || !v.GetZDO().GetBool(SpotWalkKey))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ResumeSpotWalk:62", 2d))
                {
                    ModLog.Every("TrollFarmer.ResumeSpotWalk:62", 2d,
                        $"TrollFarmer.ResumeSpotWalk: returns false (line 62) (tick {Environment.TickCount})");
                }

                return false;
            }
        }

        Vector3 spot;
        if (!Spots.Spot(out spot) || HubGeometry.Flat(spot - transform.position) <= TravelArriveMetres)
        {
            SetSpotWalk(false);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ResumeSpotWalk:69", 2d))
                {
                    ModLog.Every("TrollFarmer.ResumeSpotWalk:69", 2d,
                        $"TrollFarmer.ResumeSpotWalk: returns false (line 69) (tick {Environment.TickCount})");
                }

                return false;
            }
        }

        StartTravel(spot, true);
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " walks on to its remembered spot " +
                    spot.ToString("F0") + " (" + HubGeometry.Flat(spot - transform.position).ToString("F0") +
                    " m, the walk survived a reload)");
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ResumeSpotWalk:76", 2d))
            {
                ModLog.Every("TrollFarmer.ResumeSpotWalk:76", 2d,
                    $"TrollFarmer.ResumeSpotWalk: returns true (line 76) (tick {Environment.TickCount})");
            }

            return true;
        }
    }

    private void EndTravel(bool failed)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.EndTravel", 2d))
        {
            ModLog.Every("TrollFarmer.EndTravel", 2d, $"TrollFarmer.EndTravel(failed={failed})");
        }

        if (_toSpot && Travelling)
        {
            FarmHomeTrip.Note(GetComponent<Character>(), failed ? TripGrammar.SpotGaveUp : TripGrammar.SpotArrived);
        }

        if (_toSpot)
        {
            SetSpotWalk(false);
        }

        if (failed)
        {
            Spots.GiveUp(_travelTo);
        }

        Travelling = false;
        _nextSearch = failed ? Time.time + NothingWaitSeconds : 0f;
    }

    // Walking to a far source / back to the farm spot. Expected outcome: true = the walk drove the troll this frame.
    private bool Travel(float dt)
    {
        Vector3 flat = _travelTo - transform.position;
        flat.y = 0f;
        float d = flat.magnitude;
        if (d <= TravelArriveMetres)
        {
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " arrived at the far farm place " +
                        _travelTo.ToString("F0") + " (" + (Time.time - _travelStart).ToString("F0") +
                        " s) - searches there");
            TrollRecovery rr = GetComponent<TrollRecovery>();
            if (rr != null)
            {
                rr.Reached();
            }

            EndTravel(false);
            {
                bool travel = d <= TravelArriveMetres;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Travel:119", 2d))
                {
                    ModLog.Every("TrollFarmer.Travel:119", 2d,
                        $"TrollFarmer.Travel: returns {travel} (line 119)");
                }

                return travel;
            }
        }

        if (Time.time - _travelStart > TravelMaxSeconds)
        {
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " does not get to " + _travelTo.ToString("F0") +
                        " (" + d.ToString("F0") + " m left, walked too long) - gives that place up for " +
                        FarmSpotMemory.FarBadSeconds.ToString("0") + " s");
            EndTravel(true);
            {
                bool travelResult = !Travelling;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Travel:128", 2d))
                {
                    ModLog.Every("TrollFarmer.Travel:128", 2d,
                        $"TrollFarmer.Travel: returns {travelResult} (line 128)");
                }

                return travelResult;
            }
        }

        // D-167: stuck detection, rage and detours are TrollRecovery; a far place that fails two complete cycles is
        // given up (spec 3: 120 s)
        long ka, kb;
        RecoveryKeys.KeyOfPlace(_travelTo, out ka, out kb);
        var rec = TrollRecovery.Of(this);
        bool drove = rec.Tick(dt, _travelTo, ka, kb, true, true, null);
        if (drove)
        {
            {
                bool droveResult = drove;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Travel:138", 2d))
                {
                    ModLog.Every("TrollFarmer.Travel:138", 2d,
                        $"TrollFarmer.Travel: returns {droveResult} (line 138)");
                }

                return droveResult;
            }
        }

        if (rec.TakeAbandon())
        {
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " does not get to " + _travelTo.ToString("F0") +
                        " (" + d.ToString("F0") +
                        " m left, two complete recovery cycles failed) - gives that place up for " +
                        FarmSpotMemory.FarBadSeconds.ToString("0") + " s");
            EndTravel(true);
            {
                bool travelValue = !Travelling;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Travel:148", 2d))
                {
                    ModLog.Every("TrollFarmer.Travel:148", 2d,
                        $"TrollFarmer.Travel: returns {travelValue} (line 148)");
                }

                return travelValue;
            }
        }

        Movement.MoveTo(dt, d > FarWalkMetres ? FarmHomeTrip.Waypoint(transform.position, _travelTo) : _travelTo,
            TravelArriveMetres * 0.5f, true);
        {
            bool travelling = Travelling;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Travel:153", 2d))
            {
                ModLog.Every("TrollFarmer.Travel:153", 2d, $"TrollFarmer.Travel: returns {travelling} (line 153)");
            }

            return travelling;
        }
    }
}
