using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Home.Domain;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     The way home of a farming troll: to the bed / Troll Hub (D-135), with a full backpack on to a depot (D-064) and
///     into its chests (D-106), afterwards back to the remembered farm spot (D-163). D-170: moved out of TrollFarmer
///     unchanged (class size); one per farmer, it drives through the farmer's movement capability.
/// </summary>
internal sealed class FarmHomeTrip
{
    private const float UnloadMetres = TripRules.UnloadMetres,
        UnloadStopMetres = 8f,
        UnloadWalkSeconds = 60f,
        StuckHomeSeconds = 8f;

    private const float WaypointMetres = 30f;
    private readonly TrollFarmer _f;
    private bool _arrivalHome;
    private float _nextArrivalLog;

    private string
        // 2026-11-08: GoingHome -> WalkingToDepot -> Unloaded (the log says which stage a stuck trip is in)
        _stage = "GoingHome";

    private Vector3 _unloadAt;
    private float _unloadStart, _homeBest = float.MaxValue, _homeBestAt;
    private bool _unloading;

    internal FarmHomeTrip(TrollFarmer farmer)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.FarmHomeTrip", 2d))
        {
            ModLog.Every("FarmHomeTrip.FarmHomeTrip", 2d, $"FarmHomeTrip.FarmHomeTrip(farmer={farmer})");
        }

        _f = farmer;
    }

    /// 2026-11-09 (agent25-rep02, spot-return: the depot walk ended 11.7 m short behind a log - the ledge walk refused
    /// every step, and while the recovery machine is busy the farmer lets IT drive and never calls GoHome, so the 60 s
    /// walk limit below was never looked at for 80 s; TrollFrozenWatch rebuilt the troll, the new trip announced
    /// DepotWalk a second time and the journal was illegal): the walk to the depot has used up its UnloadWalkSeconds.
    /// The farmer does not let a busy recovery drive past this point - the unload happens where the troll stands, as
    /// the limit has always promised (full11: 96 stacks delivered 12.9 m from the depot). Expected outcome: true only
    /// while unloading and past the limit. The troll walks to the depot and stands within the unload range: a running
    /// recovery walk (ledge, detour) no longer holds it back, the unload ends that walk as "arrived". Expected outcome:
    /// false when not on a depot walk.
    internal bool InUnloadRange
    {
        get
        {
            if (!_unloading)
            {
                return false;
            }

            Vector3 d = _unloadAt - _f.transform.position;
            d.y = 0f;
            return TripRules.InUnloadRange(d.magnitude);
        }
    }

    internal bool UnloadWalkExpired => _unloading && Time.time - _unloadStart > UnloadWalkSeconds;

    /// The ZDO id the unload ledger (and the test hooks) key a troll by. Expected outcome: "" without a ZDO.
    internal static string ZdoKey(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.ZdoKey", 2d))
        {
            ModLog.Every("FarmHomeTrip.ZdoKey", 2d, $"FarmHomeTrip.ZdoKey(troll={troll})");
        }

        ZDO z = TrollTaming.Zdo(troll);
        {
            string zdoKey = z != null ? z.m_uid.ToString() : "";
            if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.ZdoKey:97", 2d))
            {
                ModLog.Every("FarmHomeTrip.ZdoKey:97", 2d, $"FarmHomeTrip.ZdoKey: returns {zdoKey} (line 97)");
            }

            return zdoKey;
        }
    }

    private void Stage(string to, string reason)
    {
        string from = _stage;
        _stage = to;
        ModLog.State("FarmHomeTrip.stage " + TrollTaming.Tag(_f), from, to, reason);
        // 2026-11-09: the stages that tests care about are also journal events (an event cannot be missed between two
        // polls)
        if (to == "WalkingToDepot")
        {
            Note(_f.GetComponent<Character>(), TripGrammar.DepotWalk, reason);
        }
        else if (to == "Unloaded")
        {
            Note(_f.GetComponent<Character>(), TripGrammar.Unloaded, reason);
        }
    }

    /// 2026-11-09: one event of this troll's trip into TrollJournal (and the debug log). Expected outcome: none.
    internal static void Note(Character troll, string name, string detail = "")
    {
        string key = ZdoKey(troll);
        TrollJournal.Add(key, Time.time, name, detail);
        ModLog.Verbose("TrollJournal: " + (troll != null ? troll.name : "?") + " " + name +
                       (detail.Length > 0 ? " (" + detail + ")" : ""));
    }

    /// A point WaypointMetres ahead on the straight line to `to` (the game's path search fails for a far destination
    /// outside the loaded area; same idea as TrollReturn, D-164).
    internal static Vector3 Waypoint(Vector3 from, Vector3 to)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.Waypoint", 2d))
        {
            ModLog.Every("FarmHomeTrip.Waypoint", 2d, $"FarmHomeTrip.Waypoint(from={from}, to={to})");
        }

        Vector3 dir = to - from;
        dir.y = 0f;
        Vector3 point = from + dir.normalized * Mathf.Min(WaypointMetres, dir.magnitude);
        // 2026-11-07 (instruction-latency, full runs 1-5 + review of full3): the point was 30 m ahead at the troll's
        // OWN height. Uphill that is metres below the ground - the game's path search finds no path to a point that is
        // not on its navmesh, so MoveTo moved nothing and the troll stood still until the 3 s stuck rule sent it
        // sideways (a pass in full3 was 0.7 m "closer", rounded up to 1). The waypoint lies on the ground.
        ZoneSystem zs = ZoneSystem.instance;
        if (zs != null && zs.IsZoneLoaded(ZoneSystem.GetZone(point)))
        {
            point.y = zs.GetGroundHeight(point);
        }

        {
            Vector3 waypointResult = point;
            if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.Waypoint:157", 2d))
            {
                ModLog.Every("FarmHomeTrip.Waypoint:95", 2d,
                    $"FarmHomeTrip.Waypoint: returns {waypointResult} (line 157)");
            }

            return waypointResult;
        }
    }

    /// A new home trip (after ResumeAtSpot). Expected outcome: not unloading, no best distance.
    internal bool Reset()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.Reset", 2d))
        {
            ModLog.Every("FarmHomeTrip.Reset", 2d, $"FarmHomeTrip.Reset: entered (tick {Environment.TickCount})");
        }

        _unloading = false;
        _homeBest = float.MaxValue;
        _stage = "GoingHome";
        {
            bool reset = !_unloading;
            if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.Reset:179", 2d))
            {
                ModLog.Every("FarmHomeTrip.Reset:179", 2d, $"FarmHomeTrip.Reset: returns {reset} (line 179)");
            }

            return reset;
        }
    }

    /// One frame home. Expected outcome: whether the trip drove the troll (false = the farmer removed itself, the
    /// game's AI runs).
    internal bool GoHome(MonsterAI ai, float dt)
    {
        Character me = _f.GetComponent<Character>();
        PlayerProfile profile = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
        bool hasBed = profile != null && profile.HaveCustomSpawnPoint();
        // D-135: a Troll Hub (its owner's, chosen by hand or the nearest) replaces the bed as the place to go to,
        // unload and rest
        Vector3 bed;
        bool atHub = HubRegistry.Anchor(me, hasBed ? profile.GetCustomSpawnPoint() : Vector3.zero, out bed);
        bool goHome;
        if (!hasBed && !atHub)
        {
            GiveUpNoHome(ai);
            goHome = hasBed || atHub;
        }
        else if (_unloading)
        {
            goHome = Unload(ai, dt, bed);
        }
        else
        {
            goHome = WalkOrArrive(ai, dt, bed, atHub);
        }

        bool goHomeResult = goHome;
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.GoHome:215", 2d))
        {
            ModLog.Every("FarmHomeTrip.GoHome:215", 2d, $"FarmHomeTrip.GoHome: returns {goHomeResult} (line 215) - hasBed {hasBed}, atHub {atHub}, unloading {_unloading}");
        }

        return goHomeResult;
    }

    private void GiveUpNoHome(MonsterAI ai)
    {
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) + " has no bed or Troll Hub to go to - stays here");
        ai.SetPatrolPoint();
        _f.Remove();
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.GiveUpNoHome:0", 2d))
        {
            ModLog.Every("FarmHomeTrip.GiveUpNoHome:0", 2d, $"FarmHomeTrip.GiveUpNoHome: farm job removed - troll {TrollTaming.Tag(_f)}");
        }
    }

    // The troll is on its way to the hub / bed, or has just arrived. Returns whether it is still busy with the trip.
    private bool WalkOrArrive(MonsterAI ai, float dt, Vector3 bed, bool atHub)
    {
        float d = Vector3.Distance(_f.transform.position, bed);
        TrackClosest(d);
        float ringMax = TrollDepot.MaxFrom(bed); // D-225: the depot ring of a hub counts from the hub's outer edge
        bool stuck = IsStuck(d, ringMax);
        // D-097 (user: "as close as 15m from the bed, not right on top of the bed"): home = within HomeRadius, it waits
        // there
        float home = ModSettings.HomeRadius.Value;
        bool there = d <= home + 1f || (_f.IsFull && d <= ringMax) || stuck;
        LogArrival(there, atHub, d, home, ringMax, stuck);
        bool busy = !there;
        if (there)
        {
            busy = Arrive(ai, bed, atHub, d, there);
        }
        else
        {
            WalkHome(dt, bed, d, home);
        }

        bool busyResult = busy;
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.WalkOrArrive:257", 2d))
        {
            ModLog.Every("FarmHomeTrip.WalkOrArrive:257", 2d, $"FarmHomeTrip.WalkOrArrive: returns {busyResult} (line 257) - there {there}, d {d:F1} m");
        }

        return busyResult;
    }

    // D-095 (user: "5-25m from the bed ... don't just keep walking trying to get closer without being able to do so"): a
    // full troll unloads as soon as it is within the depot ring (25 m); any troll counts as home once within 25 m when it
    // stops getting closer (bed inside a house it cannot enter) for StuckHomeSeconds.
    private void TrackClosest(float d)
    {
        if (d < _homeBest - 0.5f)
        {
            _homeBest = d;
            _homeBestAt = Time.time;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.TrackClosest:0", 2d))
        {
            ModLog.Every("FarmHomeTrip.TrackClosest:0", 2d, $"FarmHomeTrip.TrackClosest: d {d:F1} m, closest {_homeBest:F1} m");
        }
    }

    private bool IsStuck(float d, float ringMax)
    {
        bool stuck = d <= ringMax && Time.time - _homeBestAt > StuckHomeSeconds;
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.IsStuck:285", 2d))
        {
            ModLog.Every("FarmHomeTrip.IsStuck:285", 2d, $"FarmHomeTrip.IsStuck: returns {stuck} (line 285) - d {d:F1} m, ring {ringMax:F0} m");
        }

        return stuck;
    }

    // On a change of verdict, else every 5 s (2026-11-06, 14-test cliff run: 2660 of these lines - the distance changes
    // every step, so the repeat filter never matched).
    private void LogArrival(bool there, bool atHub, float d, float home, float ringMax, bool stuck)
    {
        if (there != _arrivalHome || Time.time >= _nextArrivalLog)
        {
            _arrivalHome = there;
            _nextArrivalLog = Time.time + 5f;
            // T-214: why a troll walks or does not (a full troll within 25 m never walks)
            ModLog.Decision("FarmHomeTrip.arrival", there ? "home" : "walk", TrollTaming.Tag(_f) + " is " +
                            d.ToString("F1") + " m from the " + (atHub ? "hub" : "bed") + ", full " +
                            _f.IsFull + ", counts as home within " + (home + 1f).ToString("F0") +
                            " m (full: " + ringMax.ToString("F0") + " m), stuck-home " + stuck);
        }
    }

    // A far walk goes to a point 30 m ahead, renewed every step, and runs (D-164); D-167: stuck detection, rage and
    // detours are TrollRecovery, a hub is never abandoned.
    private void WalkHome(float dt, Vector3 bed, float d, float home)
    {
        long ka, kb;
        RecoveryKeys.KeyOfHub(bed, out ka, out kb);
        var rec = TrollRecovery.Of(_f);
        bool recoveryDrives = rec.Tick(dt, bed, ka, kb, false, true, null);
        if (!recoveryDrives)
        {
            if (d > TrollFarmer.FarWalkMetres)
            {
                _f.Movement.MoveTo(dt, Waypoint(_f.transform.position, bed), 0.5f, true);
            }
            else
            {
                _f.Movement.MoveTo(dt, bed, home, false);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.WalkHome:0", 2d))
        {
            ModLog.Every("FarmHomeTrip.WalkHome:0", 2d, $"FarmHomeTrip.WalkHome: recovery drives {recoveryDrives}, d {d:F1} m");
        }
    }

    // At the hub / bed: a full troll goes on to a depot, any other waits. Returns whether the trip goes on (to the depot).
    private bool Arrive(MonsterAI ai, Vector3 bed, bool atHub, float d, bool there)
    {
        Character me = _f.GetComponent<Character>();
        TrollRecovery rh = _f.GetComponent<TrollRecovery>();
        if (rh != null)
        {
            rh.Reached(); // D-167: at the hub: its counter starts again
        }

        if (IsStuck(d, TrollDepot.MaxFrom(bed)) && d > ModSettings.HomeRadius.Value + 1f && !_f.IsFull)
        {
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) + " gets no closer to the bed than " + d.ToString("F1") +
                        " m - counts as home");
        }

        bool busy = there;
        if (_f.IsFull && StartUnload(me, bed, atHub, d))
        {
            busy = _unloading;
        }
        else
        {
            if (_f.IsFull)
            {
                NoDepotSpot(me, atHub, d);
            }

            WaitAtDestination(ai, me, d);
        }

        bool arriveResult = busy;
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.Arrive:367", 2d))
        {
            ModLog.Every("FarmHomeTrip.Arrive:367", 2d, $"FarmHomeTrip.Arrive: returns {arriveResult} (line 367) - full {_f.IsFull}, d {d:F1} m");
        }

        return arriveResult;
    }

    // D-064: at the bed with a full backpack -> to a troll depot with room (built now when there is none). Returns
    // whether a depot spot was found.
    private bool StartUnload(Character me, Vector3 bed, bool atHub, float d)
    {
        Vector3 at;
        bool planned = TrollDepot.Plan(me, bed, TrollTaming.Owner(me), out at);
        if (planned)
        {
            _unloading = true;
            _unloadAt = at;
            _unloadStart = Time.time;
            Stage("WalkingToDepot",
                "reached the " + (atHub ? "hub" : "bed") + " area (" + d.ToString("F1") + " m), depot spot " +
                at.ToString("F1") + " is " + HubGeometry.Flat(at - _f.transform.position).ToString("F1") +
                " m away");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.StartUnload:392", 2d))
        {
            ModLog.Every("FarmHomeTrip.StartUnload:392", 2d, $"FarmHomeTrip.StartUnload: returns {planned} (line 392)");
        }

        return planned;
    }

    private void NoDepotSpot(Character me, bool atHub, float d)
    {
        ModLog.Verbose("FarmHomeTrip: " + TrollTaming.Tag(_f) + " is at the " + (atHub ? "hub" : "bed") + " (" +
                       d.ToString("F1") +
                       " m) with a full backpack but TrollDepot.Plan found no depot spot - retries soon");
        TrollIdle.RetrySoon(me);
        if (_f.IsMine())
        {
            Notify.Show(Loc.T("stevethetroll_depot_nospot", _f.Shown(), HubRegistry.DestinationName(me)),
                Notify.Kind.Warn);
        }
    }

    private void WaitAtDestination(MonsterAI ai, Character me, float d)
    {
        _f.Movement.Stop();
        ai.SetPatrolPoint();
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) + " is at its destination (" +
                    HubRegistry.DestinationName(me) + ", " + d.ToString("F1") + " m) - waits");
        if (!_f.Auto)
        {
            Notify.Show(Loc.T("stevethetroll_farm_home", _f.Shown(), HubRegistry.DestinationName(me)),
                Notify.Kind.Farm);
        }

        _f.Remove();
    }

    // D-064: walk to the depot (within UnloadMetres), then everything goes into its chests; gives up walking after
    // UnloadWalkSeconds.
    private bool Unload(MonsterAI ai, float dt, Vector3 bed)
    {
        Vector3 flat = _unloadAt - _f.transform.position;
        flat.y = 0f;
        bool late = UnloadWalkExpired;
        // D-106 (user: "empty their backpacks when they are 5-10m away from the depot, so that they don't all stumble
        // into each other"): unloads within UnloadMetres, walks only until UnloadStopMetres, never into the depot
        bool result = flat.magnitude > UnloadMetres && !late
            ? WalkToDepot(dt, flat)
            : UnloadAtDepot(ai, bed, flat, late);
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.Unload:441", 2d))
        {
            ModLog.Every("FarmHomeTrip.Unload:0", 2d,
                $"FarmHomeTrip.Unload: returns {result} (line 441) - inputs (ai={ai}, dt={dt}, bed={bed})");
        }

        return result;
    }

    // 2026-11-08 (agent24-full10b, far-troll-goes-home-obstacle-route: the troll stood 9 m from its hub behind
    // a wall line and tried to reach the depot chest 23 m away for 4 minutes - the game's path search has no
    // way round, BaseAI then stops in place, and this plain walk had no stuck detection, so only
    // TrollFrozenWatch's 10 s reclaim ever moved it; the test passed at ~100 s in full8 / full9 / full10 by
    // luck): the walk to the depot is a walk like the one to the hub - TrollRecovery sees "not getting
    // anywhere" and detours (a depot is never abandoned: the 60 s walk limit ends it)
    private bool WalkToDepot(float dt, Vector3 flat)
    {
        long ka, kb;
        RecoveryKeys.KeyOfPlace(_unloadAt, out ka, out kb);
        if (ModLog.IsDue("FarmHomeTrip.depotWalk." + GetHashCode(), 5.0))
        {
            // 2026-11-08 (full11 review): where a depot walk stands - distance, time used of the 60 s limit,
            // whether recovery is busy
            ModLog.Every("FarmHomeTrip.depotWalk." + GetHashCode(), 5.0,
                TrollTaming.Tag(_f) + " walks to the depot spot " + _unloadAt.ToString("F1") + ": " +
                flat.magnitude.ToString("F1") + " m to go (unloads within " + UnloadMetres.ToString("F0") +
                " m), walked " +
                (Time.time - _unloadStart).ToString("F0") + " of " + UnloadWalkSeconds.ToString("F0") +
                " s, recovery busy " + TrollRecovery.Of(_f).Busy + ", at " + _f.transform.position.ToString("F1"));
        }

        if (!TrollRecovery.Of(_f).Tick(dt, _unloadAt, ka, kb, false, true, null))
        {
            _f.Movement.MoveTo(dt, _unloadAt, UnloadStopMetres, false);
        }

        bool unloading = _unloading;
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.WalkToDepot:477", 2d))
        {
            ModLog.Every("FarmHomeTrip.WalkToDepot:477", 2d, $"FarmHomeTrip.WalkToDepot: returns {unloading} (line 477) - inputs (dt={dt}, flat={flat})");
        }

        return unloading;
    }

    // At the depot (or the walk ended): empties the backpack and decides what the troll does next.
    private bool UnloadAtDepot(MonsterAI ai, Vector3 bed, Vector3 flat, bool late)
    {
        TrollRecovery ru = _f.GetComponent<TrollRecovery>();
        if (ru != null)
        {
            ru.Reached(); // its counter starts again
            if (late)
            {
                // the walk was ended by the limit, not by arriving: a running rage / detour / ledge walk is cut
                // short, the next walk starts clean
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
            (late ? "the " + UnloadWalkSeconds.ToString("F0") + " s walk limit ended the walk, " : "") + moved +
            " stack(s) moved, " + left + " left, " + delivered + " delivered so far");
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) + " unloaded " + moved + " stack(s) at the depot (" +
                    flat.magnitude.ToString("F1") + " m" + (late ? ", walked too long" : "") + "), " + left + " left");
        if (_f.IsMine())
        {
            Notify.Show(
                left > 0
                    ? Loc.T("stevethetroll_depot_full", _f.Shown(), left.ToString())
                    : Loc.T("stevethetroll_depot_done", _f.Shown(), moved.ToString()),
                left > 0 ? Notify.Kind.Warn : Notify.Kind.Farm);
        }

        bool result = AfterUnloaded(me, left, moved);
        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.UnloadAtDepot:521", 2d))
        {
            ModLog.Every("FarmHomeTrip.UnloadAtDepot:521", 2d, $"FarmHomeTrip.UnloadAtDepot: returns {result} (line 521) - inputs (late={late}, moved={moved}, left={left})");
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
            // D-173: no slippers - home is where it waits; GoHome walks it on to the home radius (not full any
            // more) and the farmer ends there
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

        if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.AfterUnloaded:564", 2d))
        {
            ModLog.Every("FarmHomeTrip.AfterUnloaded:564", 2d, $"FarmHomeTrip.AfterUnloaded: returns {result} (line 564) - inputs (left={left}, moved={moved})");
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
            Note(self, TripGrammar.SpotSkipped, "TooClose " + away.magnitude.ToString("F0") + " m");
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) + " emptied its backpack - the remembered spot " +
                        spot.ToString("F0") + " is only " + away.magnitude.ToString("F0") + " m away (under " +
                        TripRules.SpotMinMetres.ToString("F0") + " m) - farms from here");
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
                        spot.ToString("F0") + " is " + HubGeometry.Flat(spot - hub.Pos).ToString("F0") +
                        " m from its hub, outside the farm leash - farms from here");
            return hub == null;
        }

        ZDO z = TrollTaming.Zdo(me);
        string focus = z != null ? TrollFocus.Normalize(z.GetString(TrollRegistry.FocusKey)) : "";
        Note(self, TripGrammar.SpotWalk, away.magnitude.ToString("F0") + " m");
        _f.Setup(focus, spot);
        _f.IsFull = false;
        Reset();
        _f.Auto = true;
        _f.StartTravel(spot, true);
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(_f) + " emptied its backpack - walks " +
                    away.magnitude.ToString("F0") + " m back to where it farmed (" + spot.ToString("F0") + ")" +
                    (focus.Length > 0 ? ", focus '" + focus + "'" : ""));
        {
            bool travelling = _f.Travelling;
            if (RuleLog.IsOn() && ModLog.IsDue("FarmHomeTrip.ResumeAtSpot:629", 2d))
            {
                ModLog.Every("FarmHomeTrip.ResumeAtSpot:383", 2d,
                    $"FarmHomeTrip.ResumeAtSpot: returns {travelling} (line 629)");
            }

            return travelling;
        }
    }
}
