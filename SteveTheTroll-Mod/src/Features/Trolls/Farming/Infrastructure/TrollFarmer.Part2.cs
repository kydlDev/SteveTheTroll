using System;
using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Farming.Application;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Farming.Execution;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>Part 2 of TrollFarmer (split out so the class stays under the size limit).</summary>
internal sealed partial class TrollFarmer
{
    private bool OnNoWeapon()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"TrollFarmer.OnNoWeapon: entered (tick {System.Environment.TickCount})");
        bool keep = _tool.Wait(_me);
        if (!keep)
        {
            Destroy(this);
        }

        { var returnedAt38 = keep; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnNoWeapon:38", 2d)) ModLog.Every("TrollFarmer.OnNoWeapon:38", 2d, $"TrollFarmer.OnNoWeapon: returns {returnedAt38} (line 38)"); return returnedAt38; }
    }

    // Search / travel / walk / swing (the work part of the old Step).
    private bool Work()
    {
        _tool.Found();
        float dt = _dt;
        if ((_target == null || _hit == null) && Time.time >= _nextSearch)
        {
            Search();
        }

        if (_home)
        {
            { var returnedAt53 = _home; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:53", 2d)) ModLog.Every("TrollFarmer.Work:53", 2d, $"TrollFarmer.Work: returns {returnedAt53} (line 53)"); return returnedAt53; }
        }

        if (_target == null || _hit == null)
        {
            { var returnedAt58 = _target != null || (Travelling && Travel(dt)); if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:58", 2d)) ModLog.Every("TrollFarmer.Work:58", 2d, $"TrollFarmer.Work: returns {returnedAt58} (line 58)"); return returnedAt58; }
        }

        FarmReservations.Hold(_target, Me);
        Vector3 point = FarmAim.Point(_target, ref _hit, transform.position);
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        float d = flat.magnitude;
        bool tree = _target.GetComponent<TreeBase>() != null;
        float reach = tree
            ? ModSettings.FarmReach.Value
            : Mathf.Min(Mathf.Max(1.5f, _weapon.m_shared.m_aiAttackRange), ModSettings.FarmReach.Value + 1f);
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogSeconds;
            ModLog.Verbose("TrollFarmer: " + TrollTaming.Tag(this) + " -> " + _target.name + " (" +
                           TrollFarming.KindOf(_target) + ", " + CurrentItem + ") " + d.ToString("F1") + " m, reach " +
                           reach.ToString("F1")
                           + " m, height diff " + (point.y - transform.position.y).ToString("F1") + " m, " + _ladder +
                           ", attacks " + Attacks + ", stuck " + _approach.StuckSeconds.ToString("F1") + " s");
        }

        if (d > reach && Time.time >= _stepUntil)
        {
            _approach.Update(d, dt);
        }

        ApproachAction how = ApproachRules.Decide(Time.time < _stepUntil, d, reach, _approach.StuckSeconds);
        if (how == ApproachAction.Stepping)
        {
            Movement.MoveTo(dt, _stepTo, 0.3f, false);
            { var returnedAt89 = how == ApproachAction.Stepping; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:89", 2d)) ModLog.Every("TrollFarmer.Work:89", 2d, $"TrollFarmer.Work: returns {returnedAt89} (line 89)"); return returnedAt89; }
        } // a step forward after a dry try (D-051)

        TrollRecovery rec = GetComponent<TrollRecovery>();
        if (how == ApproachAction.Walk)
        {
            // D-167 (user spec): stuck detection, rage, detours and the 120 s blacklist per troll + resource are TrollRecovery (replaces the 8 s give-up of D-063)
            long ka, kb;
            TrollRecovery.KeyOf(_target, out ka, out kb);
            rec = TrollRecovery.Of(this);
            if (rec.Tick(dt, point, ka, kb, true, !_friend.Active, _target)) // D-232: a detour around a friend is an intentional sidestep, not 'stuck'
            {
                { var returnedAt101 = how == ApproachAction.Walk; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:101", 2d)) ModLog.Every("TrollFarmer.Work:101", 2d, $"TrollFarmer.Work: returns {returnedAt101} (line 101)"); return returnedAt101; }
            }

            if (rec.TakeAbandon())
            {
                GiveUp("cannot reach it (" + d.ToString("F1") + " m, two complete recovery cycles failed)");
                { var returnedAt107 = _target == null; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:107", 2d)) ModLog.Every("TrollFarmer.Work:107", 2d, $"TrollFarmer.Work: returns {returnedAt107} (line 107)"); return returnedAt107; }
            }

            Vector3 around;
            if (_friend.Check(gameObject, point, _target.name, out around))
            {
                Movement.MoveTo(dt, around, 0.6f, false);
                { var returnedAt114 = how == ApproachAction.Walk; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:114", 2d)) ModLog.Every("TrollFarmer.Work:114", 2d, $"TrollFarmer.Work: returns {returnedAt114} (line 114)"); return returnedAt114; }
            } // D-151: around it, not into it

            Movement.MoveTo(dt, point, reach * 0.7f, false);
            { var returnedAt118 = how == ApproachAction.Walk; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:118", 2d)) ModLog.Every("TrollFarmer.Work:118", 2d, $"TrollFarmer.Work: returns {returnedAt118} (line 118)"); return returnedAt118; }
        }

        // D-062 (TEST-026): right at it and not getting closer for 0.5 s -> swings from here
        _approach.Reset();
        if (rec != null)
        {
            rec.Reached(); // D-167: at the resource: its failure counter starts again
        }

        Movement.Stop();
        Movement.LookAt(point);
        bool inAttack = _ctx.Capabilities.Combat.InAttack, waiting = Time.time < _nextAttack, looking = Movement.IsLookingAt(point, LookAngle);
        if (inAttack || waiting || !looking)
        {
            // 2026-11-06 (run 144859: a troll stood 2.6 m from a stump for 30 s without one swing and no line said why): every reason that holds the swing back, with its value
            ModLog.Every("TrollFarmer.swingGate." + GetInstanceID(), 3.0,
                "TrollFarmer: " + TrollTaming.Tag(this) + " is at " + _target.name + " (" + d.ToString("F1") + " m, reach " + reach.ToString("F1") + " m) but does not swing: InAttack " + inAttack +
                ", attack gap left " + Mathf.Max(0f, _nextAttack - Time.time).ToString("F2") + " s, looking at it " + looking + " (limit " + LookAngle.ToString("F0") + " deg), " + Attacks + " attack(s) so far, " + _ladder);
            { var returnedAt137 = how == ApproachAction.AtTarget; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:137", 2d)) ModLog.Every("TrollFarmer.Work:137", 2d, $"TrollFarmer.Work: returns {returnedAt137} (line 137)"); return returnedAt137; }
        }

        _stepTo = transform.position + flat.normalized * StepMetres;
        _aimDy = point.y - transform.position.y;
        OperationResponse<bool> swing = _executor.Execute(_ladder.Next(Revision()));
        { var returnedAt143 = swing.IsSuccess ? swing.Value : swing.IsSuccess; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Work:143", 2d)) ModLog.Every("TrollFarmer.Work:143", 2d, $"TrollFarmer.Work: returns {returnedAt143} (line 143)"); return returnedAt143; }
    }

    // ---- the swing ladder's actions ----

    /// 2026-11-09 (agent24-y4: an injected spot was replaced by the first swing at a NEW source, even when injected and filled in one call): true while the troll works on a source whose place it
    /// already remembered - nothing but a NEW source can replace the spot now, and a full pack is seen before the next source is chosen. Used by the test hooks. Expected outcome: false between sources.
    internal bool SpotSettled => _target != null && _target == _rememberedFor;

    private bool OnSwing()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"TrollFarmer.OnSwing: entered (tick {System.Environment.TickCount})");
        if (!_me.IsItemEquiped(_weapon))
        {
            _me.EquipItem(_weapon, false);
        }

        if (_me.StartAttack(null, false))
        {
            Attacks++;
            if (_target != null && _target != _rememberedFor)
            {
                _rememberedFor = _target; // the place it really worked on (D-163), written once per source
                Spots.Remember(_target.transform.position);
                FarmHomeTrip.Note(GetComponent<Character>(), TripGrammar.SpotRemembered, _target.name);
            }

            _ladder.Swung();
            _nextAttack = Time.time + MinAttackGap; // D-048: keep swinging
        }

        { var returnedAt174 = _target != null; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnSwing:174", 2d)) ModLog.Every("TrollFarmer.OnSwing:174", 2d, $"TrollFarmer.OnSwing: returns {returnedAt174} (line 174)"); return returnedAt174; }
    }

    private bool OnStepForward()
    {
        _stepUntil = Time.time + StepSeconds;
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " no damage on " + _target.name + " - steps " +
                    StepMetres + " m forward, " + _ladder);
        { var returnedAt182 = _stepUntil > Time.time; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnStepForward:182", 2d)) ModLog.Every("TrollFarmer.OnStepForward:182", 2d, $"TrollFarmer.OnStepForward: returns {returnedAt182} (line 182)"); return returnedAt182; }
    }

    private bool OnGiveUpDry()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"TrollFarmer.OnGiveUpDry: entered (tick {System.Environment.TickCount})");
        GiveUp(SwingLadder.Tries + " tries of " + SwingLadder.SwingsPerTry + " swings without damage (height diff " +
               _aimDy.ToString("F1") + " m)");
        { var returnedAt190 = _target == null; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnGiveUpDry:190", 2d)) ModLog.Every("TrollFarmer.OnGiveUpDry:190", 2d, $"TrollFarmer.OnGiveUpDry: returns {returnedAt190} (line 190)"); return returnedAt190; }
    }

    private uint Revision()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"TrollFarmer.Revision: entered (tick {System.Environment.TickCount})");
        ZNetView v = _target != null ? _target.GetComponent<ZNetView>() : null;
        ZDO z = v != null && v.IsValid() ? v.GetZDO() : null;
        { var returnedAt198 = z != null ? z.DataRevision : 0u; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Revision:198", 2d)) ModLog.Every("TrollFarmer.Revision:198", 2d, $"TrollFarmer.Revision: returns {returnedAt198} (line 198)"); return returnedAt198; }
    }

    private void ResetTries()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ResetTries", 2d)) ModLog.Every("TrollFarmer.ResetTries", 2d, $"TrollFarmer.ResetTries: entered (tick {System.Environment.TickCount})");
        _ladder.Reset();
        _approach.Reset();
        _stepUntil = 0f;
    }

    private void GiveUp(string why)
    {
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " gives up " + (_target != null ? _target.name : "?") +
                    ": " + why + " - tries another source");
        if (_target != null)
        {
            _bad[_target] = Time.time + BadSeconds;
        }

        Release();
        _target = null;
        _hit = null;
        ResetTries();
    }

    private bool IsBad(GameObject g)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsBad", 2d)) ModLog.Every("TrollFarmer.IsBad", 2d, $"TrollFarmer.IsBad(g={g})");
        float until;
        if (g != null && !IdleRules.Reachable(g.transform.position.y - transform.position.y))
        {
            { var returnedAt230 = g != null; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsBad:230", 2d)) ModLog.Every("TrollFarmer.IsBad:230", 2d, $"TrollFarmer.IsBad: returns {returnedAt230} (line 230)"); return returnedAt230; } // D-149: not across cliffs
        }

        if (g != null && FarmReservations.HeldByOther(g, Me))
        {
            { var returnedAt235 = g != null; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsBad:235", 2d)) ModLog.Every("TrollFarmer.IsBad:235", 2d, $"TrollFarmer.IsBad: returns {returnedAt235} (line 235)"); return returnedAt235; } // D-151: another troll already works on it
        }

        if (g != null && TrollRecovery.IsBlacklisted(GetComponent<Character>(), g))
        {
            { var returnedAt240 = g != null; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsBad:240", 2d)) ModLog.Every("TrollFarmer.IsBad:240", 2d, $"TrollFarmer.IsBad: returns {returnedAt240} (line 240)"); return returnedAt240; } // D-167: two failed recovery cycles for this troll + resource: 120 s
        }

        { var returnedAt243 = g != null && _bad.TryGetValue(g, out until) && Time.time < until; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsBad:243", 2d)) ModLog.Every("TrollFarmer.IsBad:243", 2d, $"TrollFarmer.IsBad: returns {returnedAt243} (line 243)"); return returnedAt243; }
    }

    private void Release()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Release", 2d)) ModLog.Every("TrollFarmer.Release", 2d, $"TrollFarmer.Release: entered (tick {System.Environment.TickCount})");
        FarmReservations.Release(_target, Me);
    }

    // D-051: focus first, then the other allowed items, within QuickRange -> FarmRange -> MaxRange of the troll (TargetSelection decides the order); then the long range.
    private void Search()
    {
        _nextSearch = Time.time + SearchSeconds;
        // 2026-11-08 (spot-return race, agent24 lab52c): the full check (2 s) and the search (3 s) run on separate timers - a full backpack must
        // end the search BEFORE it picks a new source, or the pick would overwrite where the troll worked with a spot next to the bed.
        if (!IsFull && Full())
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Search:260", 2d)) ModLog.Every("TrollFarmer.Search:260", 2d, $"TrollFarmer.Search: returns (line 260) (tick {System.Environment.TickCount})"); return; }
        }

        if (Travelling &&
            !TargetRules.NearSearchWhileTravelling(_toSpot, HubGeometry.Flat(_travelTo - transform.position)))
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Search:266", 2d)) ModLog.Every("TrollFarmer.Search:266", 2d, $"TrollFarmer.Search: returns (line 266) (tick {System.Environment.TickCount})"); return; } // D-174: on the way to the remembered spot
        }

        ResetTries();
        int tier = TamingRules.TamedToolTier; // D-059: tamed trolls break any tree / rock (TrollFarmHits)
        List<TrollFocus.Goal>
            goals = TrollFocus.SearchOrder(_focus); // D-058: focus item first, then the default priority
        TrollFarming.Gather(transform.position, ModSettings.FarmMaxRange.Value,
            _cands); // D-084: one pass over the scene per search
        // D-159: a troll with a hub does not farm further than HubRules.FarmLeash (950 m) from it
        HubInfo hub = HubRegistry.For(GetComponent<Character>());
        Func<GameObject, bool> skip = hub == null
            ? (Func<GameObject, bool>)IsBad
            : g => IsBad(g) || !HubRules.FarmAllowed(true, HubGeometry.FromEdge(hub.Pos, g.transform.position));
        float[] ranges = new[]
            { ModSettings.FarmQuickRange.Value, ModSettings.FarmRange.Value, ModSettings.FarmMaxRange.Value };
        OperationResponse<SelectionHit> hit = TargetSelection.FirstHit(ranges, goals, (range, goal) =>
        {
            _target = TrollFarming.FindIn(_cands, new TrollFarming.SearchSphere(transform.position, range), transform.position, goal, tier, out _hit,
                skip);
            { var returnedAt286 = _target != null; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Search:286", 2d)) ModLog.Every("TrollFarmer.Search:286", 2d, $"TrollFarmer.Search: returns {returnedAt286} (line 286)"); return returnedAt286; }
        });
        if (hit.IsSuccess)
        {
            string item = goals[hit.Value.GoalIndex].Item;
            float range = ranges[hit.Value.RangeIndex];
            string was = CurrentItem;
            CurrentItem = item;
            if (Travelling && _toSpot)
            {
                FarmHomeTrip.Note(GetComponent<Character>(), TripGrammar.SpotSource, _target != null ? _target.name : "");
                SetSpotWalk(false);
            }

            Travelling = false;
            if (!float.IsNaN(_exploreHeading))
            {
                ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " found a source after exploring " + _exploreSteps + " step(s)");
            }

            _exploreHeading = float.NaN;
            _exploreSteps = 0;
            _saidNothing = false;
            FarmReservations.Hold(_target, Me); // the spot is remembered with the first swing on it (OnSwing), not when the source is only picked
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " farms " + item +
                        (_focus.Length > 0 && item != _focus
                            ? " (no " + _focus + " found, farming something else)"
                            : "") + " from "
                        + _target.name + " (" + TrollFarming.KindOf(_target) + ") within " + range + " m" +
                        (was != item && was.Length > 0 ? ", was " + was : ""));
            if (_announce && IsMine())
            {
                Notify.Show(Loc.T("stevethetroll_farm_auto", Shown(), Loc.T(TrollFocus.KeyOf(item))), Notify.Kind.Farm);
            }

            _announce = false;
            { if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Search:322", 2d)) ModLog.Every("TrollFarmer.Search:322", 2d, $"TrollFarmer.Search: returns (line 322) (tick {System.Environment.TickCount})"); return; }
        }

        ModLog.Verbose("TrollFarmer: " + TrollTaming.Tag(this) + " near search: " + hit.Reason);
        // User 2026-10-31: nothing within FarmMaxRange -> the long-range search (FarmLongRange, 500 m) walks to the nearest source the game knows of; on the way the near search
        // above runs again every SearchSeconds (the zone loads around the troll) and takes over as soon as a source is in range.
        if (Travelling)
        {
            _target = null;
            _hit = null;
            { if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Search:332", 2d)) ModLog.Every("TrollFarmer.Search:332", 2d, $"TrollFarmer.Search: returns (line 332) (tick {System.Environment.TickCount})"); return; }
        }

        if (SearchFar(tier, goals, hub))
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Search:337", 2d)) ModLog.Every("TrollFarmer.Search:337", 2d, $"TrollFarmer.Search: returns (line 337) (tick {System.Environment.TickCount})"); return; }
        }

        if (ExploreStep(hub))
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Search:342", 2d)) ModLog.Every("TrollFarmer.Search:342", 2d, $"TrollFarmer.Search: returns (line 342) (tick {System.Environment.TickCount})"); return; }
        }

        CurrentItem = "";
        _announce = false;
        _nextSearch = Time.time + NothingWaitSeconds;
        // D-149 (user: "when no suitable resource exists, wait and search again" - not home, and not to the depot): stays where it is
        if (Time.time >= _nextNothingLog)
        {
            _nextNothingLog = Time.time + 60f;
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " finds nothing to farm within " +
                        ModSettings.FarmMaxRange.Value + " m - waits here and searches again in " +
                        NothingWaitSeconds.ToString("0") + " s");
        }

        // D-189 (user: the message says 950 m and suggests planting trees / moving the hub): once per farmed-out period, for ordered and automatic trolls alike
        if (IsMine() && !_saidNothing)
        {
            _saidNothing = true;
            Notify.Show(Loc.T("stevethetroll_farm_nothing", Shown(), (hub != null ? HubRules.FarmLeash : Mathf.Max(ModSettings.FarmMaxRange.Value, ModSettings.FarmLongRange.Value)).ToString("0")),
                Notify.Kind.Farm);
        }
    }

    // D-189 (user 2026-11-06): nothing within the near and long range -> the troll walks on (150 m at a time along its heading, turning at the 950 m leash round its hub), the zones load around it
    // (TrollZones keeps them), and the near search on the way takes over as soon as a source is in range. Only with a hub. Expected outcome: true = it walks to the next exploration point.
    private bool ExploreStep(HubInfo hub)
    {
        if (hub == null || !IsMine() || !TrollHome.OwnerWears(GetComponent<Character>()))
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ExploreStep:372", 2d)) ModLog.Every("TrollFarmer.ExploreStep:372", 2d, $"TrollFarmer.ExploreStep: returns false (line 372) - inputs (hub={hub})"); return false; } // no hub, not this client's troll, or slippers off (the trolls walk back to the bed then)
        }

        Vector3 p = transform.position;
        if (float.IsNaN(_exploreHeading))
        {
            Vector3 fwd = transform.forward;
            _exploreHeading = ExploreRules.StartHeading(p.x, p.z, hub.Pos.x, hub.Pos.z, Mathf.Atan2(fwd.z, fwd.x) * Mathf.Rad2Deg);
            _exploreSteps = 0;
        }

        float tx, tz, used;
        if (!ExploreRules.Next(p.x, p.z, hub.Pos.x, hub.Pos.z, _exploreHeading, HubRules.RadiusFromMiddle(HubRules.FarmLeash), (x, z) => Spots.IsBad(new Vector3(x, p.y, z)), out tx, out tz, out used))
        {
            if (Time.time >= _nextNothingLog)
            {
                ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " explored " + _exploreSteps + " step(s) and every direction up to " + HubRules.FarmLeash.ToString("0") + " m from the hub is spent");
            }

            { if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ExploreStep:391", 2d)) ModLog.Every("TrollFarmer.ExploreStep:391", 2d, $"TrollFarmer.ExploreStep: returns false (line 391) - inputs (hub={hub})"); return false; }
        }

        _exploreHeading = used;
        _exploreSteps++;
        ExploreStepsTotal++;
        Vector3 to = new Vector3(tx, p.y, tz);
        if (ZoneSystem.instance != null)
        {
            to.y = ZoneSystem.instance.GetGroundHeight(to);
        }

        TrollZones.KeepAround(to);
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " finds nothing to farm - explores on (step " + _exploreSteps + ", heading " + used.ToString("F0") + " deg) to " + to.ToString("F0") + ", " + HubGeometry.Flat(to - hub.Pos).ToString("F0") + " m from the hub");
        CurrentItem = "";
        StartTravel(to);
        { var returnedAt407 = Travelling; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.ExploreStep:407", 2d)) ModLog.Every("TrollFarmer.ExploreStep:407", 2d, $"TrollFarmer.ExploreStep: returns {returnedAt407} (line 407)"); return returnedAt407; }
    }

    // D-163: the long-range search. Expected outcome: true = the troll now walks to a far source.
    private bool SearchFar(int tier, IList<TrollFocus.Goal> goals, HubInfo hub)
    {
        float longRange = ModSettings.FarmLongRange.Value;
        if (longRange <= ModSettings.FarmMaxRange.Value)
        {
            { var returnedAt416 = longRange > ModSettings.FarmMaxRange.Value; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SearchFar:416", 2d)) ModLog.Every("TrollFarmer.SearchFar:416", 2d, $"TrollFarmer.SearchFar: returns {returnedAt416} (line 416)"); return returnedAt416; }
        }

        Vector3 farPos;
        string farItem;
        bool found = Spots.FindFar(transform.position, tier, goals, hub, out farPos, out farItem);
        if (!found)
        {
            { var returnedAt424 = found; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SearchFar:424", 2d)) ModLog.Every("TrollFarmer.SearchFar:424", 2d, $"TrollFarmer.SearchFar: returns {returnedAt424} (line 424)"); return returnedAt424; }
        }

        CurrentItem = farItem;
        Vector3 away = farPos - transform.position;
        away.y = 0f;
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " finds nothing within " +
                    ModSettings.FarmMaxRange.Value + " m - walks " + away.magnitude.ToString("F0") + " m to a " +
                    farItem + " source at " + farPos.ToString("F0"));
        if (_announce && IsMine())
        {
            Notify.Show(Loc.T("stevethetroll_farm_auto", Shown(), Loc.T(TrollFocus.KeyOf(farItem))), Notify.Kind.Farm);
        }

        _announce = false;
        StartTravel(farPos);
        { var returnedAt440 = Travelling; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.SearchFar:440", 2d)) ModLog.Every("TrollFarmer.SearchFar:440", 2d, $"TrollFarmer.SearchFar: returns {returnedAt440} (line 440)"); return returnedAt440; }
    }

    // D-062: a full backpack ends farming - the troll walks to the owner's bed (T-008e). Expected outcome: true = it is full.
    private bool Full()
    {
        _nextFullCheck = Time.time + FullCheckSeconds;
        ZNetView view = GetComponent<ZNetView>();
        if (view == null || !view.IsValid() || !BackpackStore.IsFull(view.GetZDO()))
        {
            { var returnedAt450 = IsFull; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Full:450", 2d)) ModLog.Every("TrollFarmer.Full:450", 2d, $"TrollFarmer.Full: returns {returnedAt450} (line 450)"); return returnedAt450; }
        }

        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " backpack is full - goes to " +
                    HubRegistry.DestinationName(GetComponent<Character>()));
        if (Travelling && _toSpot)
        {
            FarmHomeTrip.Note(GetComponent<Character>(), TripGrammar.SpotCancelled, "backpack full");
        }

        if (!IsFull)
        {
            FarmHomeTrip.Note(GetComponent<Character>(), TripGrammar.Full);
        }

        _home = true;
        Auto = true;
        IsFull = true;
        _target = null;
        _hit = null;
        CurrentItem = "";
        Travelling = false;
        if (IsMine())
        {
            Notify.Show(
                Loc.T("stevethetroll_backpack_full", Shown(), HubRegistry.DestinationName(GetComponent<Character>())),
                Notify.Kind.Farm);
        }

        { var returnedAt479 = IsFull; if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Full:479", 2d)) ModLog.Every("TrollFarmer.Full:479", 2d, $"TrollFarmer.Full: returns {returnedAt479} (line 479)"); return returnedAt479; }
    }

    internal bool IsMine()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsMine", 2d)) ModLog.Every("TrollFarmer.IsMine", 2d, $"TrollFarmer.IsMine: entered (tick {System.Environment.TickCount})");
        return TrollTaming.Owner(GetComponent<Character>()) ==
               (Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : -1L);
    }

    internal string Shown()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Shown", 2d)) ModLog.Every("TrollFarmer.Shown", 2d, $"TrollFarmer.Shown: entered (tick {System.Environment.TickCount})");
        { var returnedAt492 = TrollTaming.ShownName(this); if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Shown:492", 2d)) ModLog.Every("TrollFarmer.Shown:492", 2d, $"TrollFarmer.Shown: returns {returnedAt492} (line 492)"); return returnedAt492; }
    }

    /// The farmer removes itself (the game's AI runs again).
    internal void Remove()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Remove", 2d)) ModLog.Every("TrollFarmer.Remove", 2d, $"TrollFarmer.Remove: entered (tick {System.Environment.TickCount})");
        Destroy(this);
    }
}
