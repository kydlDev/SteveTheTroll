using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Application;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Backpack.Execution;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>
///     T-008c (D-062, user spec): every second, on the client that owns the troll, items lying within PickupRange (50
///     m) of a tamed troll go into its backpack when they are wood, ores, scrap iron or black metal scrap
///     (TrollFocus.PickupItems). Not while one of its chests is open. No room in any chest -> the backpack is full
///     (TrollFarmer walks home, D-062). D-173 (Architecture V2, P6): this class reads the game (trolls, drops, budget)
///     and acts; PickupPipeline decides per drop, PickupExecutor performs (troll-owner gated).
/// </summary>
internal static class BackpackPickup
{
    // D-142 (test run 235053: BackpackPickup took 64 - 102 ms in ONE frame, every few seconds): it walked every dropped
    // item in the world once per troll, built each item's prefab name as a string, and every pickup read and rewrote
    // the troll's chest data. Now: one pass over the drops for all trolls, the prefab check cached per item, at most
    // BudgetMs of work per tick (the rest follows a second later; the trolls take turns).
    private const double BudgetMs = 6.0;

    // 2026-11-27 (perf run t121-perf, 20 trolls: p99 5.3 ms, the collect phase of one pass took 3.5 - 4.7 ms for 10 -
    // 20 pickups): a pass starts no further troll's collecting once this much of the frame is used; the rest of the
    // trolls follow in the NEXT frame(s) (_resumeAt) without a new scan, so one frame stays near CollectBudgetMs.
    private const double CollectBudgetMs = 3.0;
    private static readonly HashSet<string> Allowed = new(TrollFocus.PickupItems);

    private static readonly FieldInfo
        InstancesField =
            AccessTools.Field(typeof(ItemDrop), "s_instances"); // static: FieldInfo, not a FieldRef (MISTAKES)

    private static readonly List<Character> Trolls = new();
    private static readonly List<Job> Jobs = new();

    private static readonly Dictionary<int, bool>
        AllowedDrop = new(); // per ItemDrop instance: is its prefab one of Allowed (the name needs string work)

    private static readonly Stopwatch Clock = new();
    private static float _next;
    private static int _rotate;

    private static int
        _resumeAt; // the job index the collect phase goes on at in the next frame (0 = no pass is waiting)

    private static int _passRotate; // the rotation of the pass being collected (the trolls take turns)
    private static float _nextAfterPass; // when the next pass starts once this one is through
    private static int _cursor; // where the drop scan stopped last tick (ScanBudget.StartIndex / NextCursor)

    // D-173: built once; the executor's delegates act on the drop / troll being worked on (no closure per item)
    private static readonly PickupPipeline Pipeline = new();
    private static readonly PickupExecutor Executor = new(RequestCurrent, TakeCurrent);
    private static readonly ViewOwnership TrollOwner = new();
    private static ItemDrop _drop;
    private static ZDO _zdo;
    private static Container _store;
    private static int _chest;

    private static void RequestCurrent()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"BackpackPickup.RequestCurrent: entered (tick {Environment.TickCount})");
        }

        if (_drop != null)
        {
            _drop.RequestOwn();
        }
    }

    private static bool TakeCurrent()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"BackpackPickup.TakeCurrent: entered (tick {Environment.TickCount})");
        }

        _chest = BackpackStore.TryAdd(_zdo, _drop.m_itemData, _store);
        if (_chest < 0)
        {
            {
                bool takeCurrent = _chest >= 0;
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.TakeCurrent:102", 2d))
                {
                    ModLog.Every("BackpackPickup.TakeCurrent:74", 2d,
                        $"BackpackPickup.TakeCurrent: returns {takeCurrent} (line 102)");
                }

                return takeCurrent;
            }
        }

        ZNetScene.instance.Destroy(_drop.gameObject);
        {
            bool takeCurrentResult = _chest >= 0;
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.TakeCurrent:115", 2d))
            {
                ModLog.Every("BackpackPickup.TakeCurrent:78", 2d,
                    $"BackpackPickup.TakeCurrent: returns {takeCurrentResult} (line 115)");
            }

            return takeCurrentResult;
        }
    }

    /// Plugin.Update. Expected outcome: how many items went into backpacks this time.
    internal static int Tick()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.Tick", 2d))
        {
            ModLog.Every("BackpackPickup.Tick", 2d, $"BackpackPickup.Tick: entered (tick {Environment.TickCount})");
        }

        if (Time.time < _next || !ModSettings.On)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.Tick:136", 2d))
                {
                    ModLog.Every("BackpackPickup.Tick:87", 2d,
                        $"BackpackPickup.Tick: returns 0 (line 136) (tick {Environment.TickCount})");
                }

                return 0;
            }
        }

        if (_resumeAt > 0)
        {
            // the last pass ran out of its frame budget in the collect phase: this frame goes on with the next trolls
            // (no new scan)
            Clock.Reset();
            Clock.Start();
            int more = CollectPhase(_resumeAt);
            {
                int returnedAtResume = more;
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.Tick:resume", 2d))
                {
                    ModLog.Every("BackpackPickup.Tick:resume", 2d,
                        $"BackpackPickup.Tick: resumed the collect phase, returns {returnedAtResume} " +
                        $"(jobs {Jobs.Count}, resume at {_resumeAt})");
                }

                return returnedAtResume;
            }
        }

        _next = Time.time + 1f;
        Clock.Reset();
        Clock.Start();
        Trolls.Clear();
        Jobs.Clear();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c != null && !c.IsDead() && c.IsTamed() && TrollTaming.IsTroll(c))
            {
                Trolls.Add(c);
            }
        }

        foreach (Character t in Trolls)
        {
            ZNetView view = t.GetComponent<ZNetView>();
            if (view == null || !view.IsValid())
            {
                continue;
            }

            // D-173: the troll-level checks are the pipeline's validation (owner / chest open / full); a drop-less
            // probe answers whether the troll collects at all
            OperationResponse<PickupAction> probe = Pipeline.Evaluate(new PickupInput(view.IsOwner(),
                view.IsOwner() && BackpackStore.Busy(BackpackStore.Store(t)),
                view.IsOwner() && BackpackStore.IsFullCached(view.GetZDO()), false, false, false));
            if (probe.Status != ResponseStatus.Success)
            {
                continue; // D-144: a full backpack takes nothing
            }

            Jobs.Add(new Job { Troll = t, At = t.transform.position });
        }

        if (Jobs.Count == 0)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.Tick:203", 2d))
                {
                    ModLog.Every("BackpackPickup.Tick:125", 2d,
                        $"BackpackPickup.Tick: returns 0 (line 203) (tick {Environment.TickCount})");
                }

                return 0;
            }
        }

        List<ItemDrop> all = InstancesField != null ? InstancesField.GetValue(null) as List<ItemDrop> : null;
        if (all == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.Tick:217", 2d))
                {
                    ModLog.Every("BackpackPickup.Tick:131", 2d,
                        $"BackpackPickup.Tick: returns 0 (line 217) (tick {Environment.TickCount})");
                }

                return 0;
            }
        }

        float r2 = ModSettings.PickupRange.Value * ModSettings.PickupRange.Value;
        if (AllowedDrop.Count > 6000)
        {
            AllowedDrop.Clear();
        }

        double sinceTrolls = Clock.Elapsed.TotalMilliseconds;
        // 2026-11-27 (user: "15 ms is a lot"): the scan over every dropped item was not under the budget; each NEW drop
        // costs string work (its prefab name), so the first passes after many drops appeared took ~10 ms in one frame.
        // Now the scan stops at the budget (ScanBudget, pure + tested) and the NEXT tick goes on where this one stopped
        // (the cursor), so no drop at the end of a long list is starved; the names cached so far stay.
        int dropCount = all.Count;
        int start = ScanBudget.StartIndex(_cursor, dropCount);
        int i = 0;
        for (; i < dropCount; i++)
        {
            if ((i & (ScanBudget.CheckEvery - 1)) == 0 && i > 0 &&
                ScanBudget.ShouldStop(i, Clock.Elapsed.TotalMilliseconds, BudgetMs))
            {
                break;
            }

            ItemDrop d = all[(start + i) % dropCount];
            if (d == null || d.m_itemData == null)
            {
                continue;
            }

            Vector3 pos = d.transform.position;
            bool? ok = null;
            foreach (Job j in Jobs)
            {
                if (!BackpackRules.InRange((pos - j.At).sqrMagnitude, r2))
                {
                    continue;
                }

                if (ok == null)
                {
                    ok = IsAllowed(d);
                }

                if (!ok.Value)
                {
                    break;
                }

                j.Near.Add(d);
            }
        }

        int scanned = i;
        _cursor = ScanBudget.NextCursor(start, scanned, dropCount);
        double afterScan = Clock.Elapsed.TotalMilliseconds;
        _nextAfterPass = _next;
        _passRotate = _rotate;
        int n = CollectPhase(0);
        double total = Clock.Elapsed.TotalMilliseconds;
        if (ScanBudget.IsSlow(total, ScanBudget.SlowPickupMs))
        {
            ModLog.Every("BackpackPickup.slow", 5d,
                $"BackpackPickup: slow pass {total:F1} ms - trolls {sinceTrolls:F1} ms, drop " +
                $"scan {afterScan - sinceTrolls:F1} ms ({scanned} of {all.Count} " +
                $"drops{(ScanBudget.Covered(scanned, dropCount) ? "" : ", pass goes on next tick")}," +
                $" {AllowedDrop.Count} names cached), collect {total - afterScan:F1} ms ({n} picked " +
                $"up, {Jobs.Count} troll(s))");
        }

        {
            int tickResult = n;
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.Tick:296", 2d))
            {
                ModLog.Every("BackpackPickup.Tick:296", 2d, $"BackpackPickup.Tick: returns {tickResult} (line 296)");
            }

            return tickResult;
        }
    }

    /// The collect phase of a pass from job `from` on. Stops starting new trolls once CollectBudgetMs of the frame is
    /// used;
    /// the rest is left for the next frame. Expected outcome: how many items went into backpacks; _resumeAt is 0 when
    /// every troll was done, else the job the next frame starts at.
    private static int CollectPhase(int from)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.CollectPhase", 2d))
        {
            ModLog.Every("BackpackPickup.CollectPhase", 2d,
                $"BackpackPickup.CollectPhase(from={from}) of {Jobs.Count} job(s), rotation {_passRotate}");
        }

        int n = 0;
        int k = from;
        int count = Jobs.Count;
        for (; k < count; k++)
        {
            if (k > from && ScanBudget.OutOfTime(Clock.Elapsed.TotalMilliseconds, CollectBudgetMs))
            {
                break;
            }

            n += Collect(Jobs[(k + _passRotate) % count]);
        }

        _resumeAt = k < count ? k : 0;
        if (_resumeAt == 0)
        {
            _rotate++;
            _next = _nextAfterPass;
        }
        else
        {
            _next = 0f; // the next frame goes on
        }

        {
            int returnedAtPhase = n;
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.CollectPhase:ret", 2d))
            {
                ModLog.Every("BackpackPickup.CollectPhase:ret", 2d,
                    $"BackpackPickup.CollectPhase: returns {returnedAtPhase} (resume at {_resumeAt} of {count} " +
                    $"job(s))");
            }

            return returnedAtPhase;
        }
    }

    private static bool IsAllowed(ItemDrop d)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.IsAllowed", 2d))
        {
            ModLog.Every("BackpackPickup.IsAllowed", 2d, $"BackpackPickup.IsAllowed(d={d})");
        }

        bool ok;
        int id = d.GetInstanceID();
        if (AllowedDrop.TryGetValue(id, out ok))
        {
            {
                bool isAllowed = ok;
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.IsAllowed:368", 2d))
                {
                    ModLog.Every("BackpackPickup.IsAllowed:193", 2d,
                        $"BackpackPickup.IsAllowed: returns {isAllowed} (line 368)");
                }

                return isAllowed;
            }
        }

        ok = Allowed.Contains(Utils.GetPrefabName(d.gameObject));
        AllowedDrop[id] = ok;
        {
            bool isAllowedResult = ok;
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.IsAllowed:382", 2d))
            {
                ModLog.Every("BackpackPickup.IsAllowed:198", 2d,
                    $"BackpackPickup.IsAllowed: returns {isAllowedResult} (line 382)");
            }

            return isAllowedResult;
        }
    }

    private static int Collect(Job job)
    {
        Character troll = job.Troll;
        int picked = 0;
        if (troll != null)
        {
            ZNetView view = troll.GetComponent<ZNetView>();
            TrollOwner.View = view;
            _store = BackpackStore.Store(troll);
            _zdo = view != null && view.IsValid() ? view.GetZDO() : null;
            foreach (ItemDrop d in job.Near)
            {
                int one = PickOne(d, troll);
                if (one < 0)
                {
                    break; // not the owner any more / chest opened / budget used / no room: the rest waits
                }

                picked += one;
            }

            TrollOwner.View = null;
            _zdo = null;
            _store = null;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.Collect:418", 2d))
        {
            ModLog.Every("BackpackPickup.Collect:0", 2d,
                $"BackpackPickup.Collect: returns {picked} (line 418) - inputs (job={job})");
        }

        return picked;
    }

    // One dropped item. Expected outcome: 1 when it was picked up, 0 when it was left, -1 when the pass must stop.
    private static int PickOne(ItemDrop d, Character troll)
    {
        ZNetView nv = d != null ? d.GetComponent<ZNetView>() : null;
        bool valid = nv != null && nv.IsValid();
        var input = new PickupInput(TrollOwner.IsOwner, BackpackStore.Busy(_store), false,
            Clock.Elapsed.TotalMilliseconds >= BudgetMs, valid, valid && nv.IsOwner());
        OperationResponse<PickupAction> decision = Pipeline.Evaluate(input);
        int result = -1;
        if (decision.Status == ResponseStatus.Success)
        {
            string what = valid && ModLog.DebugOn
                ? d.m_itemData.m_shared.m_name + " x" + d.m_itemData.m_stack
                : ""; // only the debug lines use it: no string per pickup in a normal game
            _drop = d;
            OperationResponse<PickupAction> done = Executor.Execute(TrollOwner, decision.Value);
            _drop = null;
            if (decision.Value != PickupAction.Take)
            {
                result = 0;
            }
            else if (!done.IsSuccess)
            {
                ModLog.Verbose("BackpackPickup: " + TrollTaming.Tag(troll) + " backpack has no room for " + what);
            }
            else
            {
                result = 1;
                ModLog.Verbose("BackpackPickup: " + TrollTaming.Tag(troll) + " picked up " + what + " into chest " +
                               (_chest + 1));
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.PickOne:460", 2d))
        {
            ModLog.Every("BackpackPickup.PickOne:0", 2d,
                $"BackpackPickup.PickOne: returns {result} (line 460) - inputs (d={d}, troll={troll})");
        }

        return result;
    }

    /// ITrollOwnership over the ZNetView currently worked on (reused - no allocation per troll).
    private sealed class ViewOwnership : ITrollOwnership
    {
        internal ZNetView View;
        public bool IsValid => View != null && View.IsValid();
        public bool IsOwner => IsValid && View.IsOwner();
    }

    private sealed class Job
    {
        internal readonly List<ItemDrop> Near = new();
        internal Vector3 At;
        internal Character Troll;
    }
}
