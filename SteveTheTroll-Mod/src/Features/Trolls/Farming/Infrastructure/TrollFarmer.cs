using System;
using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Farming.Application;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Farming.Execution;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     The farming state of one tamed troll (owner client; T-008d, D-048..D-051). Search (D-051, user): quick check
///     within QuickRange of the troll - the focus item first, then the other allowed items ("Farming now" changes);
///     none -> FarmRange, then MaxRange, then the long-range search (D-163); nothing -> it waits and searches again
///     (D-149). Hitting (D-051): a try = up to 2 swings; no damage -> step forward and try again, 4 tries, then give
///     the source up (skipped BadSeconds). A follow order or a dead troll ends farming; a fight (target creature) hands
///     the AI back for that frame. D-170 (Architecture V2, farming slice): the Infrastructure adapter. It reads the
///     facts into a FarmGateInput, FarmingPipeline decides (owner check, then the priority order of FarmGateRules),
///     FarmingExecutor performs (owner checked again); the approach (ApproachRules / ApproachMeter), the dry-swing
///     ladder (SwingLadder) and the search order (TargetSelection) are game-free domain code. Movement goes through
///     TrollContext's capability; reservations, aim, friendly-troll detour, spot memory and the home trip are helpers
///     in this folder.
/// </summary>
internal sealed partial class TrollFarmer : MonoBehaviour
{
    private const float SearchSeconds = 3f,
        LogSeconds = 5f,
        LookAngle = 25f,
        MinAttackGap = 0.3f,
        BadSeconds = 120f,
        StepMetres = 2f,
        StepSeconds = 2.5f,
        FullCheckSeconds = 2f;

    private const float TravelArriveMetres = 12f, TravelMaxSeconds = 420f, NothingWaitSeconds = 20f;
    internal const float FarWalkMetres = 80f;

    /// D-163: the remembered farm spot (ZDO key; FarmSpotMemory reads / writes it).
    internal const string SpotKey = FarmSpotMemory.SpotKey;

    /// D-150 (test run 014829: the game destroyed and re-created far trolls and the troll wandered for the 90 s of the
    /// idle wait): the ZDO remembers that this troll was farming.
    internal const string FarmingKey = "stt_farming";

    // D-175 (run 181331: walking back to its remembered spot the troll crossed into a reloaded zone, its object was
    // re-created, the new TrollFarmer knew nothing of the walk and farmed where it stood, 60 m short): the walk is
    // flagged in the troll's ZDO (owner write); a new farm job with the flag set resumes the walk.
    internal const string SpotWalkKey = "stt_spot_walk";
    internal static int ExploreStepsTotal { get; set; } // D-189: the lab reads it
    private readonly ApproachMeter _approach = new();

    private readonly Dictionary<GameObject, float> _bad = new();
    private readonly List<TrollFarming.Candidate> _cands = new();
    private readonly FarmFriendDetour _friend = new();
    private readonly SwingLadder _ladder = new();
    private MonsterAI _ai;
    private bool _announce, _saidNothing, _toSpot;
    private TrollContext _ctx;

    private float
        // the frame being executed (the bound actions read it); height of the aim point above the troll (m)
        _dt, _aimDy;

    private FarmingExecutor _executor;

    private float
        _exploreHeading = float.NaN; // D-189: the direction a farmed-out troll walks on in (NaN = not exploring)

    private int _exploreSteps;
    private Collider _hit;
    private Humanoid _me;
    private float _nextSearch, _nextAttack, _nextLog, _stepUntil, _nextFullCheck, _travelStart, _nextNothingLog;
    private GameObject _ordered; // the source an order named (Force) - kept across fights (Retarget)
    private FarmingPipeline _pipeline;

    private GameObject _rememberedFor; // the source whose place was written as the spot (once per source)
    private Vector3 _stepTo, _travelTo;
    private FarmTool _tool;
    private FarmHomeTrip _trip;
    private ItemDrop.ItemData _weapon;

    /// The source this farmer works on now (null = none). D-177: read by the stt.farmersOn test hook.
    internal GameObject Target { get; private set; }

    /// The farmer walks home / waits there (the home order or slippers off). D-180: read by the stt.goingHome test
    /// hook.
    internal bool GoingHome { get; private set; }

    internal FarmSpotMemory Spots { get; private set; }
    internal ITrollMovement Movement => _ctx.Capabilities.Movement;

    /// Full backpack: on its way to unload (D-062).
    internal bool IsFull { get; set; }

    /// Went farming on its own (D-058 / D-062: no "nothing found" / "home" messages).
    internal bool Auto { get; set; }

    /// D-240: what it was told to farm and around where - the rage notes it to put the job back.
    internal string Focus { get; private set; } = "";

    internal Vector3 Centre { get; private set; }

    /// Walking to a far source or back to the remembered spot (test hooks and the status text).
    internal bool Travelling { get; private set; }

    /// D-159: on its way to unload (hub / bed -> depot).
    internal bool Unloading => GoingHome && IsFull;

    internal string CurrentItem { get; private set; } = "";

    /// Swings started since this farmer exists (TestLab hook stt.farmAttacks).
    internal int Attacks { get; private set; }

    private int Me => GetInstanceID();

    private void Awake()
    {
        _ctx = new TrollContext(GetComponent<Character>());
        Spots = new FarmSpotMemory(this);
        _trip = new FarmHomeTrip(this);
        _tool = new FarmTool(this);
        _pipeline = new FarmingPipeline();
        // the executor owns the actions: bound once here (method groups), never per frame
        _executor = new FarmingExecutor(_ctx, new FarmingActions
        {
            Stop = OnStop,
            StopFollow = OnStopFollow,
            YieldToFight = OnYieldToFight,
            RecoveryDrives = OnRecovery,
            CheckFull = Full,
            GoHome = OnGoHome,
            NoWeapon = OnNoWeapon,
            Work = Work,
            Swing = OnSwing,
            StepForward = OnStepForward,
            GiveUp = OnGiveUpDry
        });
        ModLog.Verbose("TrollFarmer: " + TrollTaming.Tag(this) +
                       " set up (Architecture V2: farming pipeline + executor, capabilities complete " +
                       _ctx.Capabilities.Complete + ")");
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnDestroy: entered (tick {Environment.TickCount})");
        }

        CurrentItem = "";
        Release();
        TrollRecovery rc = GetComponent<TrollRecovery>();
        if (rc != null)
        {
            rc.Forget();
        }
    }

    /// `announce` (D-058): the troll starts on its own after waiting without orders - its owner gets a message with the
    /// item it found.
    internal void Setup(string focus, Vector3 centre, bool announce = false)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Setup", 2d))
        {
            ModLog.Every("TrollFarmer.Setup", 2d,
                $"TrollFarmer.Setup(focus={focus}, centre={centre}, announce={announce})");
        }

        if (Travelling && _toSpot)
        {
            FarmHomeTrip.Note(GetComponent<Character>(), TripGrammar.SpotCancelled, "new setup / order");
        }

        if (!announce)
        {
            SetSpotWalk(
                // D-175: an order (or ResumeAtSpot, which starts a new walk right after) ends an old walk to the spot
                false);
        }

        Focus = focus ?? "";
        Centre = centre;
        Target = null;
        _ordered = null; // a new order / setup ends the old ordered source
        _hit = null;
        _nextSearch = 0f;
        CurrentItem = "";
        GoingHome = false;
        _announce = announce;
        Auto = announce;
        Travelling = false;
        ResetTries();
        MarkFarming(true);
    }

    private void MarkFarming(bool on)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.MarkFarming", 2d))
        {
            ModLog.Every("TrollFarmer.MarkFarming", 2d, $"TrollFarmer.MarkFarming(on={on})");
        }

        ZNetView view = GetComponent<ZNetView>();
        if (view != null && view.IsValid() && view.IsOwner())
        {
            view.GetZDO().Set(FarmingKey, on);
        }
    }

    /// D-084: after a fight - look for the nearest source again from where the troll stands now. 2026-11-05 (gate run
    /// 1, recovery-walled-tree: a Greyling attacked the owner mid-order, the guard chase ended and the troll farmed
    /// random trees for 6 minutes): a troll that had been ORDERED to break a source goes back to it when it still
    /// exists and the backpack is not full. Expected outcome: true = back to the ordered source.
    internal bool Retarget()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Retarget", 2d))
        {
            ModLog.Every("TrollFarmer.Retarget", 2d, $"TrollFarmer.Retarget: entered (tick {Environment.TickCount})");
        }

        GameObject ordered = _ordered;
        Target = null;
        _hit = null;
        _nextSearch = 0f;
        GoingHome = IsFull;
        ResetTries();
        Centre = transform.position;
        {
            bool retarget = ordered != null && !IsFull && Force(ordered);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Retarget:246", 2d))
            {
                ModLog.Every("TrollFarmer.Retarget:217", 2d,
                    $"TrollFarmer.Retarget: returns {retarget} (line 246)");
            }

            return retarget;
        } // Unity null: a source broken meanwhile is gone -> the normal search
    }

    /// D-143 (user 2026-10-31: after the logout Steve 1 ran around the base until he got an order instead of emptying
    /// his backpack): to the hub / bed and into the depot, the same way as a full backpack, then it is done (the next
    /// idle check sends it farming). Expected outcome: none.
    internal void SetupUnload()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.SetupUnload: entered (tick {Environment.TickCount})");
        }

        Setup("", transform.position, true);
        MarkFarming(false);
        GoingHome = true;
        IsFull = true;
    }

    /// T-008e: no farming, straight to the bed (silent).
    internal void SetupHome()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.SetupHome: entered (tick {Environment.TickCount})");
        }

        Setup("", transform.position, true);
        MarkFarming(false);
        GoingHome = true;
    }

    /// D-065: the attack key named this source. Expected outcome: whether it became the target (it must be breakable
    /// for the troll).
    internal bool Force(GameObject source)
    {
        Collider col = source != null ? TrollFarming.Biggest(source) : null;
        if (col == null)
        {
            ModLog.Warn("TrollFarmer: " + TrollTaming.Tag(this) + " cannot farm " +
                        (source != null ? source.name : "?") + " (no collider)");
            {
                bool force = col != null;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Force:295", 2d))
                {
                    ModLog.Every("TrollFarmer.Force:295", 2d, $"TrollFarmer.Force: returns {force} (line 295)");
                }

                return force;
            }
        }

        string item =
            ReadableName.FromPrefab(
                Utils.GetPrefabName(source)); // D-214: English words when it yields none of the known items
        foreach (TrollFocus.Goal g in TrollFocus.DefaultOrder)
        {
            if (TrollFarming.Yields(source, g.Item))
            {
                item = g.Item;
                break;
            }
        }

        Target = source;
        _ordered = source;
        _hit = col;
        CurrentItem = item;
        GoingHome = false;
        Travelling = false;
        Spots.Remember(source.transform.position);
        ResetTries();
        _nextSearch = Time.time + SearchSeconds;
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " ordered to break " + source.name + " (" +
                    TrollFarming.KindOf(source) + ", " + item + ")");
        {
            bool forceResult = Target == source;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Force:329", 2d))
            {
                ModLog.Every("TrollFarmer.Force:329", 2d, $"TrollFarmer.Force: returns {forceResult} (line 329)");
            }

            return forceResult;
        }
    }

    /// The facts the farming gate decides on (D-170), read in one place for Step and for PeekGate. Expected outcome:
    /// the input as Step has always built it.
    private FarmGateInput GateInput(bool alive, bool follow, bool fighting, TrollRecovery rec, bool hasWeapon)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.GateInput", 2d))
        {
            ModLog.Every("TrollFarmer.GateInput", 2d,
                $"TrollFarmer.GateInput(alive={alive}, follow={follow}, fighting={fighting}, rec={rec}, " +
                $"hasWeapon={hasWeapon})");
        }

        return new FarmGateInput
        {
            Alive = alive,
            IsOwner = _ctx.IsOwner,
            FollowOrder = follow,
            Unloading = GoingHome && IsFull,
            Fighting = fighting,
            RecoveryBusy = rec != null && rec.Busy && !_trip.UnloadWalkExpired && !_trip.InUnloadRange,
            FullCheckDue = Time.time >= _nextFullCheck && !IsFull,
            Home = GoingHome,
            HasWeapon = hasWeapon
        };
    }

    /// 2026-11-09 (analysis of instruction-latency: "home flag set" is not "the troll is allowed to walk home"): what
    /// the farming gate would decide for this troll now, and the facts behind it, WITHOUT driving anything (read-only,
    /// for the stt.gateGoesHome test hook). A fight target, a follow order or a running recovery manoeuvre come before
    /// GoHome in FarmGateRules.Decide, so a home order given then is accepted and the flag is set, but the troll does
    /// not walk - this tells a test which of the two failed. Expected outcome: "GoHome (...)" when the troll walks
    /// home.
    internal string PeekGate()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.PeekGate: entered (tick {Environment.TickCount})");
        }

        MonsterAI ai = GetComponent<MonsterAI>();
        Humanoid me = _ctx.Humanoid;
        bool alive = me != null && !me.IsDead() && ai != null;
        Character target = alive ? ai.GetTargetCreature() : null;
        FarmGateInput input = GateInput(alive, alive && ai.GetFollowTarget() != null, target != null,
            GetComponent<TrollRecovery>(), true);
        FarmAction action = FarmGateRules.Decide(input);
        if (action == FarmAction.CheckFull)
        {
            input = input
                // a full check that finds the backpack not full changes nothing else (Step does the same)
                .Without(action);
            action = FarmGateRules.Decide(input);
        }

        {
            string peekGate = action + " (" + input + ", target " + (target != null ? target.name : "none") + ")";
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.PeekGate:394", 2d))
            {
                ModLog.Every("TrollFarmer.PeekGate:311", 2d,
                    $"TrollFarmer.PeekGate: returns {peekGate} (line 394)");
            }

            return peekGate;
        }
    }

    /// One AI step. Expected outcome: returns whether farming drove the troll this frame (true = the game's AI is
    /// skipped: no
    /// idling, no feeding animation, D-048);
    /// false = fighting / done -> the game's AI runs.
    internal bool Step(MonsterAI ai, float dt)
    {
        bool result = false;
        // T-217 R1: never farms, walks or recovers under a rider (false = farming did not drive the troll)
        if (RiddenGate.Refuses(_ctx.Humanoid, "TrollFarmer.Step"))
        {
            _lastStep = Time.time; // the Part3 watchdog: a ridden troll is not a stalled farmer
        }
        else
        {
            LogResumed();
            result = Decide(ai, dt);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Step:422", 2d))
        {
            ModLog.Every("TrollFarmer.Step:0", 2d,
                $"TrollFarmer.Step: returns {result} (line 422) - inputs (ai={ai}, dt={dt})");
        }

        return result;
    }

    // Says when the farming step runs again after a stall.
    private void LogResumed()
    {
        if (_stallLogged)
        {
            _stallLogged = false;
            ZNetView view = GetComponent<ZNetView>();
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " farming step RESUMED after " +
                        (Time.time - _lastStep).ToString("F1") + " s without one - target " +
                        (Target != null ? Target.name : "none") +
                        ", " + TrollOwnerDiag.Describe(view != null && view.IsValid() ? view.GetZDO() : null));
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.LogResumed:0", 2d))
        {
            ModLog.Every("TrollFarmer.LogResumed:0", 2d, $"TrollFarmer.LogResumed: done - stall logged {_stallLogged}");
        }
    }

    // The gate input of this step, then the passes of decide / perform.
    private bool Decide(MonsterAI ai, float dt)
    {
        _lastStep = Time.time; // the Part3 watchdog
        _ai = ai;
        _dt = dt;
        _me = _ctx.Humanoid;
        TrollRecovery rec = GetComponent<TrollRecovery>();
        bool alive = _me != null && !_me.IsDead();
        bool home = GoingHome,
            follow = alive && ai.GetFollowTarget() != null,
            fighting = alive && ai.GetTargetCreature() != null;
        // the weapon is read only when the gate can get that far (as before D-170: not while dead, following, fighting
        // or going home)
        _weapon = alive && !home && !follow && !fighting ? _tool.For(_me, Target) : null;
        bool result = RunPasses(GateInput(alive, follow, fighting, rec, _weapon != null));
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Decide:465", 2d))
        {
            ModLog.Every("TrollFarmer.Decide:465", 2d, $"TrollFarmer.Decide: returns {result} (line 465) - inputs (ai={ai}, dt={dt})");
        }

        return result;
    }

    // D-170: decide, then perform; RecoveryDrives / CheckFull that did not drive fall through to the next priority
    // (as the old code did).
    private bool RunPasses(FarmGateInput input)
    {
        bool result = GoingHome;
        bool finished = false;
        for (int pass = 0; pass < 3 && !finished; pass++)
        {
            OperationResponse<FarmAction> decision = _pipeline.Evaluate(input);
            if (!decision.IsSuccess)
            {
                LogRefused(decision);
                result = decision.IsSuccess;
                finished = true;
            }
            else
            {
                OperationResponse<bool> done = _executor.Execute(decision.Value);
                if (done.Status == ResponseStatus.Rejected)
                {
                    result = done.IsSuccess;
                    finished = true;
                }
                else if (done.Value || !FarmGateRules.MayFallThrough(decision.Value))
                {
                    result = done.Value;
                    finished = true;
                }
                else
                {
                    input = input.Without(decision.Value); // Full() that found the backpack not full changed nothing else
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.RunPasses:508", 2d))
        {
            ModLog.Every("TrollFarmer.RunPasses:508", 2d, $"TrollFarmer.RunPasses: returns {result} (line 508) - inputs (input={input})");
        }

        return result;
    }

    private void LogRefused(OperationResponse<FarmAction> decision)
    {
        if (ModLog.IsDue("TrollFarmer.step." + GetInstanceID(), 5d))
        {
            ModLog.Decision("TrollFarmer.step", "game AI runs",
                TrollTaming.Tag(this) + ": farming " + decision.Status + ", " + decision.Reason);
            ModLog.Every("TrollFarmer.step." + GetInstanceID(), 5d, "step refused: " + decision.Status);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.LogRefused:0", 2d))
        {
            ModLog.Every("TrollFarmer.LogRefused:0", 2d, $"TrollFarmer.LogRefused: done - status {decision.Status}");
        }
    }

    // ---- the gate's actions (D-170: bound once in Awake) ----

    private bool OnStop()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnStop: entered (tick {Environment.TickCount})");
        }

        Destroy(this);
        {
            bool onStop = _me != null && !_me.IsDead();
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnStop:543", 2d))
            {
                ModLog.Every("TrollFarmer.OnStop:543", 2d, $"TrollFarmer.OnStop: returns {onStop} (line 543)");
            }

            return onStop;
        }
    }

    private bool OnStopFollow()
    {
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " got a follow order - stops farming");
        Destroy(this);
        {
            bool onStopFollow = _ai.GetFollowTarget() == null;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnStopFollow:559", 2d))
            {
                ModLog.Every("TrollFarmer.OnStopFollow:389", 2d,
                    $"TrollFarmer.OnStopFollow: returns {onStopFollow} (line 559)");
            }

            return onStopFollow;
        }
    }

    private bool OnYieldToFight()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnYieldToFight: entered (tick {Environment.TickCount})");
        }

        {
            bool onYieldToFight = _ai.GetTargetCreature() == null;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnYieldToFight:578", 2d))
            {
                ModLog.Every("TrollFarmer.OnYieldToFight:395", 2d,
                    $"TrollFarmer.OnYieldToFight: returns {onYieldToFight} (line 578)");
            }

            return onYieldToFight;
        }
    } // fighting (D-042 defend): the game's AI drives

    private bool OnRecovery()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnRecovery: entered (tick {Environment.TickCount})");
        }

        TrollRecovery rec = GetComponent<TrollRecovery>();
        {
            bool onRecovery = rec != null && rec.Continue(_dt);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnRecovery:598", 2d))
            {
                ModLog.Every("TrollFarmer.OnRecovery:402", 2d,
                    $"TrollFarmer.OnRecovery: returns {onRecovery} (line 598)");
            }

            return onRecovery;
        }
    } // D-167: a running rage / detour of the shared recovery drives first

    private bool OnGoHome()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnGoHome: entered (tick {Environment.TickCount})");
        }

        {
            bool goHome = _trip.GoHome(_ai, _dt);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnGoHome:617", 2d))
            {
                ModLog.Every("TrollFarmer.OnGoHome:408", 2d,
                    $"TrollFarmer.OnGoHome: returns {goHome} (line 617)");
            }

            return goHome;
        }
    }
}
