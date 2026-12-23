// TrollRegistry.cs - D-043: the local player's tamed trolls for the F6 tabs, kept in the player's profile ...

using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

/// <summary>
///     D-043: the local player's tamed trolls for the F6 tabs, kept in the player's profile (Player.m_customData, one
///     TrollInfo line each) so far-away trolls show their last known values (user answer 2026-10-27). Every
///     RefreshSeconds the loaded own trolls are read live; a focus chosen while a troll is far (or owned by another
///     client) waits in PendingFocus and is written when this client owns its ZDO. Troll id = our own id in the troll's
///     ZDO (stt_id, made at taming or on first sight) - stable across reloads.
/// </summary>
internal static partial class TrollRegistry
{
    private const int IdLength = 12;
    private const double SlowLogSeconds = 5d;

    internal const string DataKey = "stevethetroll_trolls";
    internal const string IdKey = "stt_id";
    internal const string FocusKey = "stt_focus";
    private const float RefreshSeconds = 2f;

    // D-142 (test run 235053: the refresh took 20 - 38 ms every 2 s with six trolls): the cheap values (health,
    // position, status, focus, name) are read every refresh, the costly ones only now and then - attack / resistance
    // texts (localised strings) every SlowSeconds, the backpack fill every BackpackSeconds, the biome when the troll
    // moved BiomeMoveMeters. Opening a tab (force) reads everything.
    private const float SlowSeconds = 30f;
    private const float BackpackSeconds = 6f;
    private const float BiomeMoveMeters = 48f;

    // 2026-11-27 (perf run t121-perf, 20 trolls: "refresh + save" 12 - 20 ms every ~30 s): every troll's attack /
    // resistance texts fell due in the SAME refresh (they all started together), so 20 trolls' localised strings were
    // built in one frame. The costly reads (texts, backpack fill, biome) now stop at HeavyBudgetMs of the refresh; a
    // troll that was skipped is still due and goes first in the next refresh (2 s later), so the trolls spread over a
    // few refreshes by themselves. A forced refresh reads everything.
    private const double HeavyBudgetMs = 2.0;
    private static readonly Stopwatch RefreshClock = new();
    private static double _lastReadMs;
    private static double _lastSaveMs;
    private static readonly List<TrollInfo> Known = new();
    private static readonly Dictionary<string, string> PendingFocus = new();
    private static long _loadedFor;
    private static float _next;
    private static int _lastLiveCount = -1;
    private static readonly Dictionary<string, float> SlowAt = new();
    private static readonly Dictionary<string, float> PackAt = new();
    private static readonly Dictionary<string, Vector3> BiomeFrom = new();
    private static bool _forceRead;

    private static readonly string[] DamageNames =
        { "Blunt", "Slash", "Pierce", "Chop", "Pickaxe", "Fire", "Frost", "Lightning", "Poison", "Spirit" };

    /// The list (refreshed first). Expected outcome: never null.
    internal static List<TrollInfo> Trolls()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Trolls", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.Trolls", RuleLog.StatusSeconds, $"TrollRegistry.Trolls: entered (tick {Environment.TickCount})");
        }

        Refresh(true);
        List<TrollInfo> trollsResult = Known;
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Trolls:72", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.Trolls:72", RuleLog.StatusSeconds, $"TrollRegistry.Trolls: returns {trollsResult}");
        }

        return trollsResult;
    }

    /// D-081: the list as the last refresh left it (no refresh, no log - for the map pins every 2 s). Expected outcome:
    /// never null.
    internal static List<TrollInfo> Peek()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Peek", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.Peek", RuleLog.StatusSeconds, $"TrollRegistry.Peek: entered (tick {Environment.TickCount})");
        }

        Load();
        List<TrollInfo> peek = Known;
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Peek:93", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.Peek:93", RuleLog.StatusSeconds, $"TrollRegistry.Peek: returns {peek}");
        }

        return peek;
    }

    /// D-084: the player's living tamed trolls in total (near or far, from the saved list). Expected outcome: 0 or
    /// more.
    internal static int LivingCount()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.LivingCount", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.LivingCount", RuleLog.StatusSeconds,
                $"TrollRegistry.LivingCount: entered (tick {Environment.TickCount})");
        }

        Load();
        int n = 0;
        foreach (TrollInfo t in Known)
        {
            if (t.DiedTicks <= 0)
            {
                n++;
            }
        }

        int livingCount = n;
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.LivingCount:125", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.LivingCount:125", RuleLog.StatusSeconds,
                $"TrollRegistry.LivingCount: returns {livingCount}");
        }

        return livingCount;
    }

    /// Plugin.Update. Expected outcome: returns whether a refresh ran this frame.
    internal static bool Tick()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Tick", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.Tick", RuleLog.StatusSeconds, $"TrollRegistry.Tick: entered (tick {Environment.TickCount})");
        }

        if (Player.m_localPlayer == null || !ModSettings.On)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Tick:146", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollRegistry.Tick:146", RuleLog.StatusSeconds,
                    $"TrollRegistry.Tick: returns false (tick {Environment.TickCount})");
            }

            return false;
        }

        long t0 = Stopwatch.GetTimestamp();
        // performance 2026-11-17: the ledger's world scan, one small slice per frame (it was one big scan in a single
        // frame)
        TrollLedger.ScanStep();
        long t1 = Stopwatch.GetTimestamp();
        if (Time.time < _next)
        {
            SlowStages(t0, t1, t1, t1, t1);
            if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Tick:165", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollRegistry.Tick:165", RuleLog.StatusSeconds,
                    $"TrollRegistry.Tick: returns false (tick {Environment.TickCount})");
            }

            return false;
        }

        _next = Time.time + RefreshSeconds;
        TrollFrozenWatch.Tick(); // item 4: always on, own 2 s timer
        long t2 = Stopwatch.GetTimestamp();
        TrollLedger.Tick();
        long t3 = Stopwatch.GetTimestamp();
        bool tickResult = Refresh(false);
        SlowStages(t0, t1, t2, t3, Stopwatch.GetTimestamp());
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Tick:182", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.Tick:182", RuleLog.StatusSeconds, $"TrollRegistry.Tick: returns {tickResult}");
        }

        return tickResult;
    }

    /// 2026-11-27 (user: "15 ms is a lot"; Plugin.Meter warned 15 - 31 ms for this tick): when one frame of the tick
    /// took 5 ms or more, ONE line names the slow stage, so the next run shows whether it is the ledger scan slice, the
    /// frozen watch, the ledger tick or the refresh (and its save).
    private static void SlowStages(long start, long scanDone, long frozenDone, long ledgerDone, long refreshDone)
    {
        double f = 1000d / Stopwatch.Frequency;
        double total = (refreshDone - start) * f;
        if (ScanBudget.IsSlow(total, ScanBudget.SlowTickMs))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRegistry.slow", SlowLogSeconds,
                    $"TrollRegistry: slow tick {total:F1} ms - ledger scan slice {(scanDone - start) * f:F1} ms, frozen " +
                    $"watch {(frozenDone - scanDone) * f:F1} ms, ledger tick {(ledgerDone - frozenDone) * f:F1} ms, " +
                    $"refresh + save {(refreshDone - ledgerDone) * f:F1} ms (reading the trolls {_lastReadMs:F1} " +
                    $"ms, saving {_lastSaveMs:F1} ms) ({Known.Count} troll(s) known)");
            }
        }
    }

    /// Our id of a troll (made when missing, owner only). "" when it has none and this client cannot write it.
    internal static string IdOf(Character troll)
    {
        ZDO zdo = TrollTaming.Zdo(troll);
        if (zdo == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.IdOf:216", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollRegistry.IdOf:216", RuleLog.StatusSeconds,
                    $"TrollRegistry.IdOf: returns \"\" - inputs (troll={troll})");
            }

            return "";
        }

        string id = zdo.GetString(IdKey);
        ZNetView view = troll.GetComponent<ZNetView>();
        if (id.Length == 0 && view != null && view.IsOwner())
        {
            id = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture).Substring(0, IdLength);
            zdo.Set(IdKey, id);
            ModLog.Verbose("TrollRegistry: " + TrollTaming.Tag(troll) + " got id " + id);
        }

        string idOf = id;
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.IdOf:236", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.IdOf:236", RuleLog.StatusSeconds, $"TrollRegistry.IdOf: returns {idOf}");
        }

        return idOf;
    }

    /// Expected outcome: the troll's focus is stored (now, or pending until this client owns it); returns whether it
    /// was written now.
    internal static bool SetFocus(string id, string focus)
    {
        Load();
        TrollInfo t = Known.Find(k => k.Id == id);
        if (t != null)
        {
            t.Focus = focus;
        }

        Character live = FindLoaded(id);
        ZNetView view = live != null ? live.GetComponent<ZNetView>() : null;
        bool now = view != null && view.IsValid() && view.IsOwner();
        if (now)
        {
            view.GetZDO().Set(FocusKey, focus);
            PendingFocus.Remove(id);
        }
        else
        {
            PendingFocus[id] = focus;
        }

        Save();
        string pendingText = "pending: troll " + (live != null ? "owned by another client" : "not loaded");
        ModLog.Info("TrollRegistry: focus of " + (t != null ? t.Shown(null) : id) + " -> '" + focus + "' (" +
                    (now ? "written to the troll" : pendingText) + ")");
        bool setFocus = now;
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.SetFocus:276", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.SetFocus:276", RuleLog.StatusSeconds,
                $"TrollRegistry.SetFocus: returns {setFocus}");
        }

        return setFocus;
    }

    /// The loaded troll with our id (null when far). D-126: the game's biome name at a position ("" before the world
    /// generator exists).
    internal static string BiomeAt(Vector3 pos)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.BiomeAt", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.BiomeAt", RuleLog.StatusSeconds, $"TrollRegistry.BiomeAt(pos={pos})");
        }

        string biomeAt =
            WorldGenerator.instance != null ? WorldGenerator.instance.GetBiome(pos).ToString() : "";
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.BiomeAt:298", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.BiomeAt:298", RuleLog.StatusSeconds,
                $"TrollRegistry.BiomeAt: returns {biomeAt}");
        }

        return biomeAt;
    }

    /// D-081: a troll moved without being loaded (logout to the bed): its last known position becomes the new one (map
    /// pin, F6).
    internal static void MovedTo(string id, Vector3 pos)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.MovedTo", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.MovedTo", RuleLog.StatusSeconds, $"TrollRegistry.MovedTo(id={id}, pos={pos})");
        }

        if (string.IsNullOrEmpty(id))
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.MovedTo:320", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollRegistry.MovedTo:320", RuleLog.StatusSeconds,
                    $"TrollRegistry.MovedTo: returns - inputs (id={id}, pos={pos})");
            }

            return;
        }

        Load();
        TrollInfo t = Known.Find(k => k.Id == id);
        if (t == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.MovedTo:335", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollRegistry.MovedTo:335", RuleLog.StatusSeconds,
                    $"TrollRegistry.MovedTo: returns - inputs (id={id}, pos={pos})");
            }

            return;
        }

        t.X = pos.x;
        t.Y = pos.y;
        t.Z = pos.z;
        SetDestination(t, pos,
            HubRegistry.For(Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L, pos, 0));
        t.Biome = BiomeAt(pos);
        t.LastSeenTicks = KyClock.UtcNow.UtcTicks;
        Save();
    }

    internal static Character FindLoaded(string id)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.FindLoaded", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.FindLoaded", RuleLog.StatusSeconds, $"TrollRegistry.FindLoaded(id={id})");
        }

        foreach (Character c in Character.GetAllCharacters())
        {
            if (c != null && TrollTaming.IsTroll(c) && c.IsTamed() && TrollTaming.Zdo(c) != null &&
                TrollTaming.Zdo(c).GetString(IdKey) == id)
            {
                Character findLoaded = c;
                if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.FindLoaded:369", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("TrollRegistry.FindLoaded:369", RuleLog.StatusSeconds,
                        $"TrollRegistry.FindLoaded: returns {findLoaded}");
                }

                return findLoaded;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.FindLoaded:381", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.FindLoaded:381", RuleLog.StatusSeconds,
                $"TrollRegistry.FindLoaded: returns null - inputs (id={id})");
        }

        return null;
    }

    private static bool Refresh(bool force)
    {
        Player p = Player.m_localPlayer;
        bool ran = p != null;
        if (ran)
        {
            RefreshAll(p, force);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Refresh:400", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.Refresh:400", RuleLog.StatusSeconds,
                $"TrollRegistry.Refresh: returns {ran} - inputs (force={force})");
        }

        return ran;
    }

    // Reads every own tamed troll that is loaded, drops the dead ones, numbers the list and saves it.
    private static void RefreshAll(Player p, bool force)
    {
        RefreshClock.Restart();
        Load();
        _forceRead = force;
        long me = p.GetPlayerID();
        int live = 0;
        bool changed = false;
        foreach (TrollInfo t in Known)
        {
            t.Loaded = false; // Read sets it again for every troll seen now
        }

        foreach (Character c in Character.GetAllCharacters())
        {
            bool added;
            if (Visit(c, me, out added))
            {
                live++;
            }

            changed |= added;
        }

        changed |= RemoveDead() > 0;
        for (int i = 0; i < Known.Count; i++)
        {
            Known[i].Number = i + 1;
        }

        if (live != _lastLiveCount || force || changed)
        {
            _lastLiveCount = live;
            ModLog.Verbose("TrollRegistry: " + Known.Count + " troll(s), " + live + " loaded" +
                           (PendingFocus.Count > 0 ? ", " + PendingFocus.Count + " focus change(s) pending" : ""));
        }

        _lastReadMs = RefreshClock.Elapsed.TotalMilliseconds;
        Save();
        _lastSaveMs = RefreshClock.Elapsed.TotalMilliseconds - _lastReadMs;
        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.RefreshAll:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.RefreshAll:0", RuleLog.StatusSeconds,
                $"TrollRegistry.RefreshAll: done - live {live}, changed {changed} - inputs (p={p}, force={force})");
        }
    }

    // One character: when it is an own, tamed, loaded troll with an id, it is read into the list (a new one is added).
    // Expected outcome: true when it is a live own troll; `added` tells that it was new.
    private static bool Visit(Character c, long me, out bool added)
    {
        bool live = false;
        added = false;
        if (c != null && TrollTaming.IsTroll(c) && c.IsTamed() && TrollTaming.Owner(c) == me)
        {
            string id = IdOf(c);
            if (id.Length > 0)
            {
                TrollInfo t = Known.Find(k => k.Id == id);
                if (t == null)
                {
                    t = new TrollInfo { Id = id };
                    Known.Add(t);
                    added = true;
                    ModLog.Info("TrollRegistry: new troll " + id + " in the list (" + Known.Count + " now)");
                }

                NameIfUnnamed(c, t, id);
                Read(c, t);
                TrollFlight.Track(c, t.Shown(null) + " [" + id + "]");
                live = true;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollRegistry.Visit:484", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.Visit:484", RuleLog.StatusSeconds,
                $"TrollRegistry.Visit: returns {live} - added {added} - inputs (c={c}, me={me})");
        }

        return live;
    }
}
