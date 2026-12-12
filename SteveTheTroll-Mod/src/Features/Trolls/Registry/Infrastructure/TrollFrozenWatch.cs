using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using KydlCore.Features.Diagnostics.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

/// <summary>
///     NEXT_STEPS item 4 (user 09:45 / 09:48): frozen-troll protection, ALWAYS on (not debug-gated). An own troll that
///     should be travelling (home, depot, its spot) and has not moved for FrozenRules.ReclaimSeconds counts as frozen.
///     Checked here, outside the AI step (a frozen troll's AI step does not run), from the ZDO position, so it also
///     works for a troll whose game object does not exist. The self-heal ladder, mildest first: keep its zone loaded
///     and re-claim its ZDO, rebuild its game object, move it along its route. The player is told once per freeze and
///     the map pin is highlighted (<see cref="IsFrozen" />). "Should be travelling" is written to the troll's ZDO
///     (stt_travel) by the client that owns it, so any client can judge a far troll.
/// </summary>
internal static class TrollFrozenWatch
{
    internal const string TravelKey = "stt_travel";
    private const float TickSeconds = 2f;

    private static readonly Dictionary<ZDOID, Watch> Watches = new();
    private static readonly HashSet<string> Frozen = new();
    private static readonly List<ZDOID> Ids = new();
    private static readonly HashSet<ZDOID> Seen = new();
    private static float _next;

    /// Test override (stt.forceTravelling): every own loaded troll counts as "should be travelling". Reset by
    /// stt.reset.
    internal static bool TestForceTravelling { get; set; }

    /// How many ownerless loaded own trolls this session's watch claimed (the farm-friend-detour tests read it).
    internal static int OwnerClaims { get; set; }

    /// Is this troll (our stt_id) frozen now? Expected outcome: true from the first rung on (the map pin shows it). Set
    /// by the riding feature: true for a troll that must not be watched (it is ridden). Expected outcome: null =
    /// nothing excluded.
    internal static Func<Character, bool> Excluded { get; set; }

    /// Test hook support: is the troll with this ZDO frozen now? Expected outcome: true from the first rung on.
    internal static bool IsFrozenZdo(ZDO z)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFrozenWatch.IsFrozenZdo", 2d))
        {
            ModLog.Every("TrollFrozenWatch.IsFrozenZdo", 2d, $"TrollFrozenWatch.IsFrozenZdo(z={z})");
        }

        {
            bool isFrozenZdo = z != null && IsFrozen(z.GetString(TrollRegistry.IdKey));
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFrozenWatch.IsFrozenZdo:71", 2d))
            {
                ModLog.Every("TrollFrozenWatch.IsFrozenZdo:47", 2d,
                    $"TrollFrozenWatch.IsFrozenZdo: returns {isFrozenZdo} (line 71)");
            }

            return isFrozenZdo;
        }
    }

    internal static bool IsFrozen(string sttId)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("Watch.IsFrozen", 2d))
        {
            ModLog.Every("Watch.IsFrozen", 2d, $"Watch.IsFrozen(sttId={sttId})");
        }

        {
            bool isFrozen = sttId != null && Frozen.Contains(sttId);
            if (RuleLog.IsOn() && ModLog.IsDue("Watch.IsFrozen:89", 2d))
            {
                ModLog.Every("Watch.IsFrozen:89", 2d, $"Watch.IsFrozen: returns {isFrozen} (line 89)");
            }

            return isFrozen;
        }
    }

    /// Plugin / TrollRegistry.Tick. Expected outcome: how many trolls are frozen now (-1 = nothing done this frame).
    internal static int Tick()
    {
        int result = -1;
        if (Time.time >= _next)
        {
            _next = Time.time + TickSeconds;
            Player p = Player.m_localPlayer;
            ZDOMan zm = ZDOMan.instance;
            if (p == null || zm == null || ZNetScene.instance == null || !ModSettings.On)
            {
                Watches.Clear();
                Frozen.Clear();
                result = 0;
            }
            else
            {
                Sweep(zm, p.GetPlayerID());
                result = Frozen.Count;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("Watch.Tick:120", 2d))
        {
            ModLog.Every("Watch.Tick:120", 2d, $"Watch.Tick: returns {result} (line 120) (tick {Environment.TickCount})");
        }

        return result;
    }

    // Checks every own troll (loaded ones and the tracked ones) and forgets the watches of trolls that are gone.
    private static void Sweep(ZDOMan zm, long me)
    {
        CollectIds();
        Frozen.Clear();
        foreach (ZDOID id in Ids)
        {
            Check(zm, id, me);
        }

        var drop = new List<ZDOID>();
        foreach (ZDOID id in Watches.Keys)
        {
            if (!Seen.Contains(id))
            {
                drop.Add(id);
            }
        }

        foreach (ZDOID id in drop)
        {
            Watches.Remove(id);
        }

        if (ModLog.IsDue("TrollFrozenWatch.status", 30d))
        {
            ModLog.Every("TrollFrozenWatch.status", 30d,
                "watching " + Watches.Count + " own troll(s), " + Frozen.Count + " frozen");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("Watch.Sweep:0", 2d))
        {
            ModLog.Every("Watch.Sweep:0", 2d, $"Watch.Sweep: done - {Ids.Count} troll(s) - inputs (me={me})");
        }
    }

    // The ZDO ids of the own trolls: the loaded tamed ones, then the tracked ones that are not loaded.
    private static void CollectIds()
    {
        Seen.Clear();
        Ids.Clear();
        foreach (Character c in Character.GetAllCharacters())
        {
            ZDO z = c != null && c.IsTamed() && TrollTaming.IsTroll(c) ? TrollTaming.Zdo(c) : null;
            if (z != null && Seen.Add(z.m_uid))
            {
                Ids.Add(z.m_uid);
            }
        }

        foreach (ZDOID id in TrollZones.TrackedTrolls)
        {
            if (Seen.Add(id))
            {
                Ids.Add(id);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("Watch.CollectIds:0", 2d))
        {
            ModLog.Every("Watch.CollectIds:0", 2d, $"Watch.CollectIds: done - {Ids.Count} troll(s)");
        }
    }

    private static void Check(ZDOMan zm, ZDOID id, long me)
    {
        ZDO z = zm.GetZDO(id);
        if (z == null || z.GetFloat(ZDOVars.s_health, 1f) <= 0f || z.GetLong(TrollTaming.OwnerKey) != me)
        {
            DropWatch(id, z);
        }
        else
        {
            Observe(z, id);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("Watch.Check:0", 2d))
        {
            ModLog.Every("Watch.Check:0", 2d, $"Watch.Check: done - inputs (zm={zm}, id={id}, me={me})");
        }
    }

    // The troll is gone, dead or no longer this player's: it leaves the watch (with the reason).
    private static void DropWatch(ZDOID id, ZDO z)
    {
        Watch dropped;
        if (Watches.TryGetValue(id, out dropped))
        {
            string leaveWhy = "it no longer belongs to this player";
            if (z == null)
            {
                leaveWhy = "its ZDO no longer exists (last known at " + dropped.Pos.ToString("F0") +
                           ", stage " + dropped.Stage + ")";
            }
            else if (z.GetFloat(ZDOVars.s_health, 1f) <= 0f)
            {
                leaveWhy = "it is dead";
            }

            ModLog.Info("TrollFrozenWatch: troll " + id + " [" + dropped.SttId + "] leaves the watch - " + leaveWhy);
        }

        Watches.Remove(id);
        if (RuleLog.IsOn() && ModLog.IsDue("Watch.DropWatch:0", 2d))
        {
            ModLog.Every("Watch.DropWatch:0", 2d, $"Watch.DropWatch: done - inputs (id={id}, z={z})");
        }
    }

    // A live troll of this player: claims it when nobody owns it, then follows its position.
    private static void Observe(ZDO z, ZDOID id)
    {
        ZNetView view = ZNetScene.instance.FindInstance(z);
        Character c = view != null ? view.GetComponent<Character>() : null;
        bool owner = Claim(z, c);
        // T-213: a troll the player rides stands still on purpose while the AI is off - not frozen (it was rebuilt
        // under the rider after 30 s and threw them off)
        if (c != null && Excluded != null && Excluded(c))
        {
            Watches.Remove(id);
        }
        else
        {
            Track(z, id, c, view, owner);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("Watch.Observe:0", 2d))
        {
            ModLog.Every("Watch.Observe:0", 2d, $"Watch.Observe: done - owner {owner} - inputs (id={id}, c={c})");
        }
    }

    // Loaded but unowned: this client claims it. Returns whether this client owns the ZDO now.
    private static bool Claim(ZDO z, Character c)
    {
        bool owner = z.IsOwner();
        if (c != null && !owner && FrozenRules.ShouldClaim(z.GetOwner()))
        {
            OwnerClaims++;
            ModLog.Info("TrollFrozenWatch: " + TrollTaming.Tag(c) + " is loaded but nobody owns it (" +
                        TrollOwnerDiag.Describe(z) + ") - this client claims it");
            z.SetOwner(ZDOMan.GetSessionID());
            owner = z.IsOwner();
            // 2026-11-06 (full lab run 163541: the same line every 2 s for 20+ s, the claim never stuck -
            // instruction-latency, backpack tests): is the claim itself refused, or does the game release it
            // afterwards?
            ModLog.Info("TrollFrozenWatch: " + TrollTaming.Tag(c) + " claim result - owner now " + z.GetOwner() +
                        ", this client owns it " + owner + ", persistent " + z.Persistent + ", ZDO sector " +
                        z.GetSector() + ", player zone " + ZoneSystem.GetZone(Player.m_localPlayer.transform.position));
        }

        if (RuleLog.IsOn() && ModLog.IsDue("Watch.Claim:279", 2d))
        {
            ModLog.Every("Watch.Claim:279", 2d, $"Watch.Claim: returns {owner} (line 279) - inputs (z={z}, c={c})");
        }

        return owner;
    }

    // Starts a watch for a new troll, else moves the existing one along.
    private static void Track(ZDO z, ZDOID id, Character c, ZNetView view, bool owner)
    {
        bool travelling = z.GetInt(TravelKey) == 1;
        if (c != null && owner)
        {
            travelling = IsTravelling(c);
            if (travelling != (z.GetInt(TravelKey) == 1))
            {
                z.Set(TravelKey, travelling ? 1 : 0);
            }
        }

        Vector3 pos = c != null ? c.transform.position : z.GetPosition();
        Watch w;
        if (Watches.TryGetValue(id, out w))
        {
            Advance(z, c, view, w, pos, travelling);
        }
        else
        {
            Watches[id] = new Watch { Pos = pos, StillSince = Time.time, SttId = z.GetString(TrollRegistry.IdKey) };
        }

        if (RuleLog.IsOn() && ModLog.IsDue("Watch.Track:0", 2d))
        {
            ModLog.Every("Watch.Track:0", 2d, $"Watch.Track: done - travelling {travelling} - inputs (id={id}, c={c}, owner={owner})");
        }
    }

    // A watched troll: moving (or travelling) resets the watch, standing still climbs the stages.
    private static void Advance(ZDO z, Character c, ZNetView view, Watch w, Vector3 pos, bool travelling)
    {
        float flat = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(w.Pos.x, w.Pos.z));
        if (FrozenRules.Moved(flat) || !travelling)
        {
            if (w.Stage != FrozenStage.None)
            {
                ModLog.State("troll " + z.m_uid, "frozen (" + w.Stage + ")", "moving",
                    "moved " + flat.ToString("F1") + " m after " + (Time.time - w.StillSince).ToString("F0") + " s");
            }

            w.Pos = pos;
            w.StillSince = Time.time;
            w.Stage = FrozenStage.None;
            w.NextCatchUp = 0f;
        }
        else
        {
            Escalate(z, c, view, w, pos);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("Watch.Advance:0", 2d))
        {
            ModLog.Every("Watch.Advance:0", 2d, $"Watch.Advance: done - inputs (c={c}, pos={pos}, travelling={travelling}, flat={flat})");
        }
    }

    // The troll stood still: records the freeze once it has a stage, climbs the stages and catches it up.
    private static void Escalate(ZDO z, Character c, ZNetView view, Watch w, Vector3 pos)
    {
        FrozenStage stage = FrozenRules.StageFor(true, Time.time - w.StillSince);
        if (stage != FrozenStage.None)
        {
            // 2026-11-07 (full run agent24-full4, frozen-troll-detected): the watch starts the moment the troll exists,
            // a moment before the registry gives it its id - the id read then was empty, so the freeze was detected
            // (evidence dumped, player told) but never recorded and the map pin / hook never showed it. Read the id
            // again when it was missing.
            if (string.IsNullOrEmpty(w.SttId))
            {
                w.SttId = z.GetString(TrollRegistry.IdKey);
            }

            if (!string.IsNullOrEmpty(w.SttId))
            {
                Frozen.Add(w.SttId);
            }

            if (stage > w.Stage)
            {
                Climb(z, c, view, w, stage, pos);
            }

            if (stage == FrozenStage.CatchUp && Time.time >= w.NextCatchUp)
            {
                w.NextCatchUp = Time.time + FrozenRules.CatchUpEvery;
                CatchUp(z, c, w, pos, z.GetLong(TrollTaming.OwnerKey));
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("Watch.Escalate:0", 2d))
        {
            ModLog.Every("Watch.Escalate:0", 2d, $"Watch.Escalate: done - stage {stage} - inputs (c={c}, pos={pos})");
        }
    }

    /// The troll should be on its way somewhere: walking back to a hub, going home with a full backpack or travelling
    /// to its spot. Expected outcome: true while it is.
    private static bool IsTravelling(Character c)
    {
        TrollFarmer f = c.GetComponent<TrollFarmer>();
        bool travelling = TestForceTravelling || c.GetComponent<TrollReturn>() != null ||
                          (f != null && (f.Travelling || f.GoingHome));
        TrollRecovery rec = c.GetComponent<TrollRecovery>();
        if (travelling && !TestForceTravelling && rec != null && rec.Recovering)
        {
            // 2026-11-09 (agent24-y5): blocked by a wall and climbing the recovery ladder (detours, ledge walk) is not
            // a freeze; rebuilding the troll threw the ladder away every 30 s
            ModLog.Every("TrollFrozenWatch.recovering." + c.GetInstanceID(), 30d,
                "TrollFrozenWatch: " + TrollTaming.Tag(c) +
                " is working through a recovery cycle - not counted as frozen");
            travelling = false;
        }

        // T-214 B1: standing still because the player looks at it (TrollHold), fighting or staggering is not a freeze
        {
            bool expectsMovement =
                FrozenRules.ExpectsMovement(travelling, TrollHold.IsHolding(c), c.InAttack(), c.IsStaggering());
            if (RuleLog.IsOn() && ModLog.IsDue("Watch.IsTravelling:405", 2d))
            {
                ModLog.Every("Watch.IsTravelling:405", 2d, $"Watch.IsTravelling: returns {expectsMovement} (line 405)");
            }

            return expectsMovement;
        }
    }

    private static void Climb(ZDO z, Character c, ZNetView view, Watch w, FrozenStage stage, Vector3 pos)
    {
        float still = Time.time - w.StillSince;
        string who = c != null ? TrollTaming.Tag(c) : "troll " + z.m_uid;
        ModLog.State("troll " + z.m_uid, w.Stage.ToString(), stage.ToString(), "not moved for " + still.ToString("F0") +
                                                                               " s at " + pos.ToString("F0") +
                                                                               ", loaded " + (c != null) +
                                                                               ", owner here " + z.IsOwner());
        w.Stage = stage;
        switch (stage)
        {
            case FrozenStage.Reclaim:
                ModLog.Info("TrollFrozenWatch: " + who + " has not moved for " + still.ToString("F0") +
                            " s although it should be travelling - evidence dumped, player told");
                FlightRecorder.Dump("TrollFrozenWatch: " + who + " has not moved for " + still.ToString("F0") +
                                    " s although it should be travelling (at " + pos.ToString("F0") + ")");
                Tell(w, pos, still);
                if (!z.IsOwner())
                {
                    z.SetOwner(ZDOMan.GetSessionID());
                }

                TrollZones.KeepAround(pos);
                break;
            case FrozenStage.Rebuild:
                if (view != null && view.IsValid())
                {
                    // T-214 B2: ZNetScene.Destroy(go) DESTROYS the ZDO of an owned object (the troll and its backpack
                    // were gone in cliff-walk-high-down) - only the instance may go; the ZDO stays and the game builds
                    // the troll again
                    ZDO zdo = view.GetZDO();
                    view.ClaimOwnership();
                    bool dropped = DropInstanceKeepZdo(view);
                    ModLog.Warn("TrollFrozenWatch: " + who +
                                (dropped
                                    ? " rebuilt from its ZDO (frozen for "
                                    : " could NOT be rebuilt, left as it is (frozen for ") + still.ToString("F0") +
                                " s); its ZDO " +
                                (zdo != null && ZDOMan.instance.GetZDO(zdo.m_uid) != null
                                    ? "is still there"
                                    : "IS GONE"));
                }
                else
                {
                    TrollZones.KeepAround(pos);
                }

                break;
            case FrozenStage.CatchUp:
                ModLog.Warn("TrollFrozenWatch: " + who + " still frozen after " + still.ToString("F0") +
                            " s - it is moved along its route");
                break;
        }
    }

    /// Removes the troll's scene object but keeps its ZDO (position, inventory, owner, tame state): the view lets go of
    /// the ZDO, the scene forgets the instance, then only the GameObject is destroyed. Expected outcome: true when
    /// done; false (nothing changed) when the scene's instance table cannot be reached.
    private static bool DropInstanceKeepZdo(ZNetView view)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("Watch.DropInstanceKeepZdo", 2d))
        {
            ModLog.Every("Watch.DropInstanceKeepZdo", 2d, $"Watch.DropInstanceKeepZdo(view={view})");
        }

        ZDO zdo = view.GetZDO();
        var instances =
            AccessTools.Field(typeof(ZNetScene), "m_instances")?.GetValue(ZNetScene.instance) as IDictionary;
        if (zdo == null || instances == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Watch.DropInstanceKeepZdo:486", 2d))
                {
                    ModLog.Every("Watch.DropInstanceKeepZdo:298", 2d,
                        $"Watch.DropInstanceKeepZdo: returns false (line 486) - inputs (view={view})");
                }

                return false;
            }
        }

        view.ResetZDO();
        instances.Remove(zdo);
        Object.Destroy(view.gameObject);
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Watch.DropInstanceKeepZdo:500", 2d))
            {
                ModLog.Every("Watch.DropInstanceKeepZdo:304", 2d,
                    $"Watch.DropInstanceKeepZdo: returns true (line 500) - inputs (view={view})");
            }

            return true;
        }
    }

    private static void CatchUp(ZDO z, Character c, Watch w, Vector3 pos, long me)
    {
        float d;
        HubInfo hub = HubRegistry.Nearest(me, pos, out d);
        if (hub == null || d <= 0f)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Watch.CatchUp:517", 2d))
                {
                    ModLog.Every("Watch.CatchUp:313", 2d,
                        $"Watch.CatchUp: returns (line 517) - inputs (z={z}, c={c}, w={w}, pos={pos}, me={me})");
                }

                return;
            } // no route known: the lower rungs and the player's message have to do
        }

        Vector3 dir = hub.Pos - pos;
        dir.y = 0f;
        Vector3 to = pos + dir.normalized * FrozenRules.CatchUpStep(d);
        if (ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(ZoneSystem.GetZone(to)))
        {
            to.y = ZoneSystem.instance.GetGroundHeight(to) + 0.5f;
        }
        else
        {
            to.y = pos.y;
        }

        if (!z.IsOwner())
        {
            z.SetOwner(ZDOMan.GetSessionID());
        }

        z.SetPosition(to);
        if (c != null)
        {
            c.transform.position = to;
        }

        w.Pos = to; // our own move does not end the freeze: the ladder goes on until the troll moves by itself
        ModLog.Decision("TrollFrozenWatch.catchUp",
            "moved " + FrozenRules.CatchUpStep(d).ToString("F0") + " m toward " + hub.Name, "from " +
            pos.ToString("F0") + " to " + to.ToString("F0") +
            ", " + d.ToString("F0") + " m from the hub");
    }

    private static void Tell(Watch w, Vector3 pos, float still)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("Watch.Tell", 2d))
        {
            ModLog.Every("Watch.Tell", 2d, $"Watch.Tell(w={w}, pos={pos}, still={still})");
        }

        TrollInfo info = TrollRegistry.Peek().Find(k => k.Id == w.SttId);
        string name = info != null ? info.Shown(k => Loc.T(k)) : "Troll";
        Notify.Show(
            Loc.T("stevethetroll_troll_stuck", name, pos.x.ToString("0"), pos.z.ToString("0"), still.ToString("0")),
            Notify.Kind.Farm);
    }

    private sealed class Watch
    {
        internal Vector3 Pos;
        internal FrozenStage Stage;
        internal float StillSince, NextCatchUp;
        internal string SttId = "";
    }
}
