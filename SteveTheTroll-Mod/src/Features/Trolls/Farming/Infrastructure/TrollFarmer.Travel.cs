// TrollFarmer.Travel.cs - Part of TrollFarmer: the long walk to a remembered spot or home (split out so the ...

using System.Globalization;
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
    private const float Halved = 0.5f;

    internal void StartTravel(Vector3 to, bool toRememberedSpot = false)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.StartTravel", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.StartTravel", RuleLog.StatusSeconds,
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SetSpotWalk", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.SetSpotWalk", RuleLog.StatusSeconds, $"TrollFarmer.SetSpotWalk(on={on})");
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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ResumeSpotWalk:67", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollFarmer.ResumeSpotWalk:62", RuleLog.StatusSeconds,
                    $"TrollFarmer.ResumeSpotWalk: returns false (tick {Environment.TickCount})");
            }

            return false;
        }

        Vector3 spot;
        if (!Spots.Spot(out spot) || HubGeometry.Flat(spot - transform.position) <= TravelArriveMetres)
        {
            SetSpotWalk(false);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ResumeSpotWalk:82", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollFarmer.ResumeSpotWalk:69", RuleLog.StatusSeconds,
                    $"TrollFarmer.ResumeSpotWalk: returns false (tick {Environment.TickCount})");
            }

            return false;
        }

        StartTravel(spot, true);
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " walks on to its remembered spot " +
                    spot.ToString("F0", CultureInfo.InvariantCulture) + " (" + HubGeometry.Flat(spot - transform.position).ToString("F0", CultureInfo.InvariantCulture) +
                    " m, the walk survived a reload)");
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ResumeSpotWalk:97", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.ResumeSpotWalk:76", RuleLog.StatusSeconds,
                $"TrollFarmer.ResumeSpotWalk: returns true (tick {Environment.TickCount})");
        }

        return true;
    }

    private void EndTravel(bool failed)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.EndTravel", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.EndTravel", RuleLog.StatusSeconds, $"TrollFarmer.EndTravel(failed={failed})");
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
        bool result;
        if (d <= TravelArriveMetres)
        {
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " arrived at the far farm place " +
                        _travelTo.ToString("F0", CultureInfo.InvariantCulture) + " (" + (Time.time - _travelStart).ToString("F0", CultureInfo.InvariantCulture) +
                        " s) - searches there");
            TrollRecovery rr = GetComponent<TrollRecovery>();
            if (rr != null)
            {
                rr.Reached();
            }

            EndTravel(false);
            result = true;
        }
        else if (Time.time - _travelStart > TravelMaxSeconds)
        {
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " does not get to " + _travelTo.ToString("F0", CultureInfo.InvariantCulture) +
                        " (" + d.ToString("F0", CultureInfo.InvariantCulture) + " m left, walked too long) - gives that place up for " +
                        FarmSpotMemory.FarBadSeconds.ToString("0", CultureInfo.InvariantCulture) + " s");
            EndTravel(true);
            result = !Travelling;
        }
        else
        {
            result = Walk(dt, d);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Travel:166", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.Travel:166", RuleLog.StatusSeconds,
                $"TrollFarmer.Travel: returns {result} - inputs (dt={dt})");
        }

        return result;
    }

    // One step of the walk to the far place: the recovery drives it when stuck, a place that fails two complete cycles
    // is given up (D-167, spec 3: 120 s), else the troll walks on. Expected outcome: true while it is travelling.
    private bool Walk(float dt, float d)
    {
        // D-167: stuck detection, rage and detours are TrollRecovery
        long ka;
        long kb;
        RecoveryKeys.KeyOfPlace(_travelTo, out ka, out kb);
        var rec = TrollRecovery.Of(this);
        bool drove = rec.Tick(dt, _travelTo, ka, kb, true, true, null);
        bool result;
        if (drove)
        {
            result = true;
        }
        else if (rec.TakeAbandon())
        {
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " does not get to " + _travelTo.ToString("F0", CultureInfo.InvariantCulture) +
                        " (" + d.ToString("F0", CultureInfo.InvariantCulture) +
                        " m left, two complete recovery cycles failed) - gives that place up for " +
                        FarmSpotMemory.FarBadSeconds.ToString("0", CultureInfo.InvariantCulture) + " s");
            EndTravel(true);
            result = !Travelling;
        }
        else
        {
            Movement.MoveTo(dt, d > FarWalkMetres ? FarmHomeTrip.Waypoint(transform.position, _travelTo) : _travelTo,
                TravelArriveMetres * Halved, true);
            result = Travelling;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Walk:204", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.Walk:204", RuleLog.StatusSeconds,
                $"TrollFarmer.Walk: returns {result} - inputs (dt={dt}, d={d})");
        }

        return result;
    }
}
