// FarmHomeTrip.Split1.cs - Farm Home Trip

using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Domain;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

// Size split of FarmHomeTrip (PROJECT_RULES 7): the members of FarmHomeTrip.cs that did not fit the 500-line limit,
// unchanged.
internal sealed partial class FarmHomeTrip
{
    // At the depot (or the walk ended): empties the backpack and decides what the troll does next.
    private bool UnloadAtDepot(MonsterAI ai, Vector3 bed, Vector3 flat, bool late)
    {
        TrollRecovery ru = _f.GetComponent<TrollRecovery>();
        if (ru != null)
        {
            ru.Reached(); // its counter starts again
            if (late)
            {
                // the walk was ended by the limit, not by arriving: a running rage / detour / ledge walk is cut short,
                // the next walk starts clean
                ru.Forget();
            }
        }

        _f.Movement.Stop();
        ai.SetPatrolPoint();
        Character me = _f.GetComponent<Character>();
        int left;
        int moved = TrollDepot.Unload(me, bed, TrollTaming.Owner(me), out left);
        int delivered = FarmUnloadLedger.Record(ZdoKey(me), moved, left);
        Stage("Unloaded",
            (late
                ? "the " + UnloadWalkSeconds.ToString("F0", CultureInfo.InvariantCulture)
                         + " s walk limit ended the walk, "
                : "") + moved +
            " stack(s) moved, " + left + " left, " + delivered + " delivered so far");
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) + " unloaded " + moved + " stack(s) at the depot (" +
                    flat.magnitude.ToString("F1", CultureInfo.InvariantCulture) + " m"
                    + (late ? ", walked too long" : "") + "), " + left + " left");
        if (_f.IsMine())
        {
            Notify.Show(
                left > 0
                    ? Loc.T("stevethetroll_depot_full", _f.Shown(), left.ToString())
                    : Loc.T("stevethetroll_depot_done", _f.Shown(), moved.ToString()),
                left > 0 ? Notify.Kind.Warn : Notify.Kind.Farm);
        }

        bool result = AfterUnloaded(me, left, moved);
        if (RuleLog.Due("FarmHomeTrip.UnloadAtDepot:521", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmHomeTrip.UnloadAtDepot:521", RuleLog.StatusSeconds,
                $"FarmHomeTrip.UnloadAtDepot: returns {result} - inputs (late={late}, moved={moved}, left={left})");
        }

        return result;
    }


    // What follows an unload: resume the farm spot, stay home (no slippers), or finish and let the idle check go on.
    // ResumeAtSpot writes its own journal decision (SpotWalk / SpotSkipped), every other way out writes TripDone.
    private bool AfterUnloaded(Character me, int left, int moved)
    {
        AfterUnload next = HomeRules.AfterUnloading(left, TrollHome.OwnerWears(me));
        bool result;
        if (next == AfterUnload.ResumeSpot && ResumeAtSpot())
        {
            result = true;
        }
        else if (next == AfterUnload.StayHome)
        {
            Note(me, TripGrammar.TripDone, "stays home (owner wears no slippers)");
            // D-173: no slippers - home is where it waits; GoHome walks it on to the home radius (not full any more)
            // and the farmer ends there
            _f.IsFull = false;
            _unloading = false;
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) +
                        " emptied its backpack at home - the owner wears no slippers, it stays home");
            result = true;
        }
        else
        {
            if (next != AfterUnload.ResumeSpot)
            {
                Note(me, TripGrammar.TripDone, left + " stack(s) left");
            }

            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) + " is done unloading (" + left +
                        " stack(s) left, owner wears the slippers " + TrollHome.OwnerWears(me) +
                        ") - the idle check sends it on from here");
            _f.Remove();
            result = moved >= 0;
        }

        if (RuleLog.Due("FarmHomeTrip.AfterUnloaded:564", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmHomeTrip.AfterUnloaded:564", RuleLog.StatusSeconds,
                $"FarmHomeTrip.AfterUnloaded: returns {result} - inputs (left={left}, moved={moved})");
        }

        return result;
    }


    // User 2026-10-31 ("have trolls remember the spot where they've farmed before coming home to empty the backpack"):
    // an emptied troll walks back to where it last worked and farms on from there (focus from its ZDO). Too close to
    // bother (SpotMinMetres), out of the hub's farm leash or no spot known -> false (the idle check sends it farming
    // from here).
    private bool ResumeAtSpot()
    {
        Vector3 spot;
        Character self = _f.GetComponent<Character>();
        if (!_f.Spots.Spot(out spot))
        {
            Note(self, TripGrammar.SpotSkipped, "NoSpot");
            // 2026-11-08 (agent24-lab52c, spot-return: once the troll did not walk back although the test had
            // remembered a spot 150 m away, and nothing in the log said why): every way out says so
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) +
                        " emptied its backpack - no spot to walk back to (none remembered, or it has expired), farms " +
                        "from here");
            return spot != Vector3.zero;
        }

        Vector3 away = spot - _f.transform.position;
        away.y = 0f;
        if (TripRules.Resume(true, away.magnitude, true) == ResumeDecision.TooClose)
        {
            Note(self, TripGrammar.SpotSkipped, "TooClose "
                                                + away.magnitude.ToString("F0", CultureInfo.InvariantCulture) + " m");
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) + " emptied its backpack - the remembered spot " +
                        spot.ToString("F0", CultureInfo.InvariantCulture) + " is only "
                        + away.magnitude.ToString("F0", CultureInfo.InvariantCulture) + " m away (under " +
                        TripRules.SpotMinMetres.ToString("F0", CultureInfo.InvariantCulture) + " m) - farms from here");
            return away.magnitude >= TripRules.SpotMinMetres;
        }

        Character me = _f.GetComponent<Character>();
        HubInfo hub = HubRegistry.For(me);
        if (TripRules.Resume(true, away.magnitude,
                hub == null || HubRules.FarmAllowed(true, HubGeometry.FromEdge(hub.Pos, spot))) ==
            ResumeDecision.OutsideLeash)
        {
            Note(self, TripGrammar.SpotSkipped, "OutsideLeash");
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) + " emptied its backpack - the remembered spot " +
                        spot.ToString("F0", CultureInfo.InvariantCulture) + " is "
                        + HubGeometry.Flat(spot - hub.Pos).ToString("F0", CultureInfo.InvariantCulture) +
                        " m from its hub, outside the farm leash - farms from here");
            return hub == null;
        }

        ZDO z = TrollTaming.Zdo(me);
        string focus = z != null ? TrollFocus.Normalize(z.GetString(TrollRegistry.FocusKey)) : "";
        Note(self, TripGrammar.SpotWalk, away.magnitude.ToString("F0", CultureInfo.InvariantCulture) + " m");
        _f.Setup(focus, spot);
        _f.IsFull = false;
        Reset();
        _f.Auto = true;
        _f.StartTravel(spot, true);
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) + " emptied its backpack - walks " +
                    away.magnitude.ToString("F0", CultureInfo.InvariantCulture) + " m back to where it farmed ("
                    + spot.ToString("F0", CultureInfo.InvariantCulture) + ")" +
                    (focus.Length > 0 ? ", focus '" + focus + "'" : ""));
        bool travelling = _f.Travelling;
        if (RuleLog.Due("FarmHomeTrip.ResumeAtSpot:629", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmHomeTrip.ResumeAtSpot:629", RuleLog.StatusSeconds,
                $"FarmHomeTrip.ResumeAtSpot: returns {travelling}");
        }

        return travelling;
    }
}
