using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using BepInEx;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Registry.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

/// <summary>
///     NEXT_STEPS item 4, step 4: the troll ledger, BepInEx/config/SteveTheTroll/trolls-history/&lt;world name&gt;_&lt;
///     world uid&gt;/trolls.json - every own troll with its last known place, health and whether it is frozen, written
///     by the client that plays the troll's owner (every WriteSeconds, only when the content changed, never throws).
///     The file survives a crash and a relog. READ-BACK (2026-11-06): ReconcileDelay seconds after joining, the SERVER
///     compares the file with the trolls that exist in the world (a client does not know every ZDO and does nothing):
///     an entry without a troll is reported once (log + a message, at the first read-back that misses it:
///     LedgerRules.NewlyMissing) and kept in the file as "missing" (with the time it was first noticed) so the evidence
///     survives. A file of another world (name or uid differs) is never used. The rules are LedgerRules; this part
///     reads and writes the file and the world.
/// </summary>
internal static class TrollLedger
{
    private const float WriteSeconds = 30f, ReconcileDelay = 20f;

    // Performance (user 2026-11-17): the troll ZDOs of the world are gathered by a background scan, at most
    // ScanBudgetMs per frame (ScanStep, called every frame by TrollRegistry.Tick), a new pass every WriteSeconds.
    // Before, the whole world was scanned in ONE frame at the read-back and at every 30 s write: 12 - 78 ms hitches.
    private const double ScanBudgetMs = 0.5;
    private static readonly Stopwatch ScanClock = new();
    private static List<ZDO> _scan;
    private static int _scanIndex;
    private static HashSet<string> _scanIds;
    private static float _scanDoneAt = -1f;
    private static float _next, _joinedAt = -1f;
    private static string _last = "", _worldKey = "";
    private static bool _reconciled, _read;
    private static List<LedgerEntry> _previous = new();

    /// The entries the last read-back found missing from the world (the tests read it).
    internal static List<LedgerEntry> LastMissing { get; set; } = new();

    private static bool _lastWritten;

    private static string _movedFor = "";

    /// TrollRegistry.Tick. Expected outcome: true when the file was written this call.
    internal static bool Tick()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Tick", 2d))
        {
            ModLog.Every("TrollLedger.Tick", 2d, $"TrollLedger.Tick: entered (tick {Environment.TickCount})");
        }

        bool wrote = false;
        if (Player.m_localPlayer == null || ZNet.instance == null || !ModSettings.On)
        {
            _joinedAt = -1f;
        }
        else
        {
            wrote = Cycle();
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Tick:77", 2d))
        {
            ModLog.Every("TrollLedger.Tick:77", 2d, $"TrollLedger.Tick: returns {wrote} (line 77) (tick {Environment.TickCount})");
        }

        return wrote;
    }

    // One pass in a world: a new world resets the state, the read-back runs once, then the ledger is written every
    // WriteSeconds. Expected outcome: whether the ledger was written.
    private static bool Cycle()
    {
        string key = WorldFolder();
        if (key != _worldKey)
        {
            _worldKey = key; // a new world (or the first one): nothing of the old one is kept
            _joinedAt = Time.time;
            _reconciled = false;
            _read = false;
            _previous = new List<LedgerEntry>();
            _last = "";
            _scan = null;
            _scanIds = null;
            _scanDoneAt = -1f;
        }

        // the read-back waits for the first finished background scan on the server (a client never has one and skips
        // the comparison as before)
        if (!_reconciled && Time.time - _joinedAt >= ReconcileDelay && (_scanIds != null || !IsServer()))
        {
            Reconcile(false);
        }

        bool wrote = false;
        if (Time.time >= _next)
        {
            _next = Time.time + WriteSeconds;
            wrote = WriteNow() >= 0 && _last.Length > 0 && _lastWritten;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Cycle:117", 2d))
        {
            ModLog.Every("TrollLedger.Cycle:117", 2d, $"TrollLedger.Cycle: returns {wrote} (line 117)");
        }

        return wrote;
    }

    /// Builds and writes the file now when the content changed. Expected outcome: the file size in bytes when written,
    /// 0 when unchanged, -1 when it failed.
    internal static int WriteNow()
    {
        _lastWritten = false;
        try
        {
            string json = Build(TrollRegistry.Peek());
            if (json == _last)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.WriteNow:137", 2d))
                    {
                        ModLog.Every("TrollLedger.WriteNow:94", 2d,
                            $"TrollLedger.WriteNow: returns 0 (line 137) (tick {Environment.TickCount})");
                    }

                    return 0;
                }
            }

            string path = FilePath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, json, new UTF8Encoding(false));
            _last = json;
            _lastWritten = true;
            ModLog.Every("TrollLedger.written", 120d,
                "troll ledger written to " + Path.GetDirectoryName(path) + " (" + json.Length + " bytes)");
            return json.Length;
        }
        catch (Exception e)
        {
            ModLog.Every("TrollLedger.failed", 60d, "troll ledger not written: " + e.GetType().Name + ": " + e.Message);
            return -1;
        }
    }

    /// The folder name of this world: its name AND the game's unique world id (ZNet.GetWorldUID), so two worlds that
    /// share a name never read each other's trolls (user 2026-11-06). Expected outcome: "Name_UID", e.g.
    /// "Valheim_8372649182736".
    internal static string WorldFolder()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.WorldFolder", 2d))
        {
            ModLog.Every("TrollLedger.WorldFolder", 2d,
                $"TrollLedger.WorldFolder: entered (tick {Environment.TickCount})");
        }

        {
            string safe = Safe(ZNet.instance.GetWorldName()) + "_" + ZNet.instance.GetWorldUID();
            if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.WorldFolder:176", 2d))
            {
                ModLog.Every("TrollLedger.WorldFolder:117", 2d,
                    $"TrollLedger.WorldFolder: returns {safe} (line 176)");
            }

            return safe;
        }
    }

    /// The full path of this world's ledger file. Expected outcome:
    /// .../config/SteveTheTroll/trolls-history/Name_UID/trolls.json (an older file in .../SteveTheTroll/Name_UID/ is
    /// moved there once).
    internal static string FilePath()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.FilePath", 2d))
        {
            ModLog.Every("TrollLedger.FilePath", 2d, $"TrollLedger.FilePath: entered (tick {Environment.TickCount})");
        }

        {
            string moveOld = MoveOld(Paths.ConfigPath, WorldFolder());
            if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.FilePath:198", 2d))
            {
                ModLog.Every("TrollLedger.FilePath:124", 2d,
                    $"TrollLedger.FilePath: returns {moveOld} (line 198)");
            }

            return moveOld;
        }
    }

    /// The ledger path of a world in the trolls-history folder; a file the older version wrote to config/SteveTheTroll/
    /// <world>
    ///     /trolls.json is moved there once (the folder it leaves is removed when empty). Expected outcome: the new
    ///     path; the move is logged, a failed move leaves the old file where it is (never throws).
    internal static string MoveOld(string config, string world)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.MoveOld", 2d))
        {
            ModLog.Every("TrollLedger.MoveOld", 2d, $"TrollLedger.MoveOld(config={config}, world={world})");
        }

        string root = Path.Combine(config, "SteveTheTroll");
        string path = Path.Combine(Path.Combine(Path.Combine(root, "trolls-history"), world), "trolls.json");
        string old = Path.Combine(Path.Combine(root, world), "trolls.json");
        bool move = _movedFor != path && File.Exists(old) && !File.Exists(path);
        _movedFor = path;
        if (move)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.Move(old, path);
                string oldDir = Path.GetDirectoryName(old);
                if (Directory.GetFileSystemEntries(oldDir).Length == 0)
                {
                    Directory.Delete(oldDir);
                }

                ModLog.Info("TrollLedger: moved " + old + " to " + path + " (trolls-history folder)");
            }
            catch (Exception e)
            {
                ModLog.Warn("TrollLedger: could not move " + old + " to " + path + ": " + e.GetType().Name + ": " +
                            e.Message);
            }
        }

        {
            string moveOld = path;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.MoveOld:ret", 2d))
            {
                ModLog.Every("TrollLedger.MoveOld:ret", 2d,
                    $"TrollLedger.MoveOld: returns {moveOld} (moved {move}, old {old})");
            }

            return moveOld;
        }
    }

    /// Reads the file of this world. Expected outcome: its entries; empty (with the reason in `why`) when there is no
    /// file, it is unreadable or it belongs to another world.
    internal static List<LedgerEntry> ReadFile(out string why)
    {
        why = "";
        string path = FilePath();
        if (!File.Exists(path))
        {
            why = "no ledger file yet";
            {
                var readFile = new List<LedgerEntry>();
                if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.ReadFile:268", 2d))
                {
                    ModLog.Every("TrollLedger.ReadFile:135", 2d,
                        $"TrollLedger.ReadFile: returns {readFile} (line 268)");
                }

                return readFile;
            }
        }

        try
        {
            string world;
            long uid, player;
            List<LedgerEntry> list =
                LedgerRules.Parse(File.ReadAllText(path, Encoding.UTF8), out world, out uid, out player);
            if (!LedgerRules.Matches(world, uid, ZNet.instance.GetWorldName(), ZNet.instance.GetWorldUID()))
            {
                why = "the file belongs to another world (file: '" + world + "' uid " + uid + ", this world: '" +
                      ZNet.instance.GetWorldName() + "' uid " + ZNet.instance.GetWorldUID() + ") - ignored";
                {
                    var readFileResult = new List<LedgerEntry>();
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.ReadFile:290", 2d))
                    {
                        ModLog.Every("TrollLedger.ReadFile:146", 2d,
                            $"TrollLedger.ReadFile: returns {readFileResult} (line 290)");
                    }

                    return readFileResult;
                }
            }

            {
                List<LedgerEntry> listResult = list;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.ReadFile:302", 2d))
                {
                    ModLog.Every("TrollLedger.ReadFile:149", 2d,
                        $"TrollLedger.ReadFile: returns {listResult} (line 302)");
                }

                return listResult;
            }
        }
        catch (Exception e)
        {
            why = $"unreadable: {e.GetType().FullName}: {e.Message}";
            ModLog.Warn($"TrollLedger: reading {path} threw {e.GetType().FullName}: {e.Message} - the file is ignored");
            return new List<LedgerEntry>();
        }
    }

    private static bool IsServer()
    {
        {
            bool isServer = ZNet.instance != null && ZNet.instance.IsServer();
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollLedger.IsServer:322", 2d, $"TrollLedger.IsServer: returns {isServer} (line 322)");
            }

            return isServer;
        }
    }

    /// Every frame (TrollRegistry.Tick): one slice of the background world scan, at most ScanBudgetMs; a new pass
    /// starts when LedgerRules.ScanDue says so. Expected outcome: true in the frame a pass finished (its ids are then
    /// the ones the read-back and the writer use).
    internal static bool ScanStep()
    {
        bool server = IsServer();
        if (_scan == null && LedgerRules.ScanDue(server, false, Time.time, _scanDoneAt, WriteSeconds))
        {
            _scan = new List<ZDO>();
            _scanIndex = 0;
        }

        bool finished = false;
        if (_scan != null)
        {
            if (!server || ZDOMan.instance == null)
            {
                _scan = null; // the world was left (or this machine stopped being the server) during the pass
            }
            else
            {
                finished = Slice();
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.ScanStep:357", 2d))
        {
            ModLog.Every("TrollLedger.ScanStep:0", 2d,
                $"TrollLedger.ScanStep: returns {finished} (line 357) (tick {Environment.TickCount})");
        }

        return finished;
    }

    // Scans as many ZDO slices as the frame budget allows. Expected outcome: true when the whole pass is done (the
    // ids are remembered and the pass is closed).
    private static bool Slice()
    {
        ScanClock.Restart();
        bool done = false;
        int slices = 0;
        while (!done && !ScanBudget.OutOfTime(ScanClock.Elapsed.TotalMilliseconds, ScanBudgetMs))
        {
            done = ZDOMan.instance.GetAllZDOsWithPrefabIterative(TrollTaming.TrollPrefab, _scan, ref _scanIndex);
            slices++;
        }

        if (done)
        {
            HashSet<string> ids = RememberScan(IdsOf(_scan));
            ModLog.Every("TrollLedger.scan", 300d,
                "TrollLedger: background world scan finished - " + ids.Count + " troll ZDO(s) (last frame " + slices +
                " slice(s), " + ScanClock.Elapsed.TotalMilliseconds.ToString("0.00") + " ms)");
            _scan = null;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Slice:387", 2d))
        {
            ModLog.Every("TrollLedger.Slice:387", 2d, $"TrollLedger.Slice: returns {done} (line 387) - slices {slices}");
        }

        return done;
    }

    private static HashSet<string> RememberScan(HashSet<string> ids)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.RememberScan", 2d))
        {
            ModLog.Every("TrollLedger.RememberScan", 2d, $"TrollLedger.RememberScan(ids={ids})");
        }

        if (ids != null)
        {
            _scanIds = ids;
            _scanDoneAt = Time.time;
        }

        {
            HashSet<string> rememberScan = ids;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.RememberScan:411", 2d))
            {
                ModLog.Every("TrollLedger.RememberScan:212", 2d,
                    $"TrollLedger.RememberScan: returns {rememberScan} (line 411)");
            }

            return rememberScan;
        }
    }

    private static HashSet<string> IdsOf(List<ZDO> zdos)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.IdsOf", 2d))
        {
            ModLog.Every("TrollLedger.IdsOf", 2d, $"TrollLedger.IdsOf(zdos={zdos})");
        }

        var ids = new HashSet<string>();
        foreach (ZDO z in zdos)
        {
            string id = z.GetString(TrollRegistry.IdKey);
            if (id.Length > 0)
            {
                ids.Add(id);
            }
        }

        {
            HashSet<string> idsOf = ids;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.IdsOf:439", 2d))
            {
                ModLog.Every("TrollLedger.IdsOf:439", 2d, $"TrollLedger.IdsOf: returns {idsOf} (line 439)");
            }

            return idsOf;
        }
    }

    /// The ids of every troll ZDO of this world, scanned NOW in one go (the forced read-back of the tests; the game
    /// uses the background scan). Expected outcome: the set on the server / in single player; null on a client (it does
    /// not know every ZDO).
    internal static bool TryExistingIds(out HashSet<string> existing)
    {
        existing = null;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.ExistingIds", 2d))
        {
            ModLog.Every("TrollLedger.ExistingIds", 2d,
                $"TrollLedger.ExistingIds: entered (tick {Environment.TickCount})");
        }

        if (!IsServer() || ZDOMan.instance == null)
        {
            bool hasExisting = existing != null;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.ExistingIds:client", 2d))
            {
                ModLog.Every("TrollLedger.ExistingIds:client", 2d,
                    $"TrollLedger.ExistingIds: returns {hasExisting} (line 464) - not the server or no ZDOMan");
            }

            return hasExisting;
        }

        var all = new List<ZDO>();
        int index = 0;
        bool scanDone;
        do
        {
            scanDone = ZDOMan.instance.GetAllZDOsWithPrefabIterative(TrollTaming.TrollPrefab, all, ref index);
        }
        while (!scanDone);

        existing = IdsOf(all);
        bool scanned = existing != null;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.ExistingIds:server", 2d))
        {
            ModLog.Every("TrollLedger.ExistingIds:server", 2d,
                $"TrollLedger.ExistingIds: returns {scanned} (line 484) - ids {existing.Count} from {all.Count} ZDOs");
        }

        return scanned;
    }

    /// The read-back: the file against the world. `force` skips the join delay and the once-per-world rule (tests).
    /// Expected outcome: how many troll(s) of the file are missing; -1 = not due.
    private static HashSet<string> KnownOrNull(List<string> loaded)
    {
        HashSet<string> known;
        bool ok = LedgerRules.TryKnownIds(_scanIds, loaded, out known);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.KnownOrNull", 2d))
        {
            ModLog.Every("TrollLedger.KnownOrNull", 2d, $"TrollLedger.KnownOrNull: scan known {ok}, set {known}");
        }

        return known;
    }

    internal static int Reconcile(bool force)
    {
        int count = -1;
        if (force || !_reconciled)
        {
            count = ReconcileNow(force);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Reconcile:514", 2d))
        {
            ModLog.Every("TrollLedger.Reconcile:514", 2d, $"TrollLedger.Reconcile: returns {count} (line 514) - inputs (force={force})");
        }

        return count;
    }

    // Reads the file and compares it with the trolls of the world. Returns how many are missing (0 when this client
    // does not know every troll ZDO).
    private static int ReconcileNow(bool force)
    {
        _reconciled = true;
        LastMissing = new List<LedgerEntry>();
        string why;
        List<LedgerEntry> file = ReadFile(out why);
        _read = true;
        // forced (tests): scanned now and remembered; otherwise the last finished background scan
        HashSet<string> found = null;
        if (force)
        {
            TryExistingIds(out found);
        }

        HashSet<string> ids = force ? RememberScan(found) : _scanIds;
        int count = 0;
        if (ids == null)
        {
            ModLog.Info(
                "TrollLedger: read-back skipped - this client does not know every troll ZDO (the server is the " +
                "truth); " +
                file.Count + " entr(ies) in the file" + (why.Length > 0 ? " (" + why + ")" : ""));
        }
        else
        {
            count = Compare(file, ids, why);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.ReconcileNow:552", 2d))
        {
            ModLog.Every("TrollLedger.ReconcileNow:552", 2d, $"TrollLedger.ReconcileNow: returns {count} (line 552) - inputs (force={force})");
        }

        return count;
    }

    private static int Compare(List<LedgerEntry> file, HashSet<string> ids, string why)
    {
        _previous = file;
        List<LedgerEntry> missing = LedgerRules.MissingEntries(file, ids);
        LastMissing = missing;
        // T-217 O2: "reported once" - only entries the file has not flagged yet get their line and the message; the
        // ones flagged at an earlier visit are counted, not repeated
        List<LedgerEntry> fresh = LedgerRules.NewlyMissing(missing);
        ModLog.Info("TrollLedger: read-back - " + file.Count + " troll(s) in the file, " + ids.Count +
                    " troll ZDO(s) in the world, " + missing.Count + " missing: " + fresh.Count + " new, " +
                    (missing.Count - fresh.Count) + " already reported at an earlier visit" +
                    (why.Length > 0 ? " (" + why + ")" : ""));
        Announce(fresh, missing);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Compare:573", 2d))
        {
            ModLog.Every("TrollLedger.Compare:573", 2d, $"TrollLedger.Compare: returns {missing.Count} (line 573) - {fresh.Count} new - inputs (ids={ids.Count})");
        }

        return missing.Count;
    }

    // Performance 2026-11-17 (run 20261117-140105: 40 missing trolls = 40 log lines = 27 ms in ONE frame, ~0.65 ms per
    // line): ONE line for the newly missing trolls and ONE debug line for the ones reported before, each listing them
    // all (the file keeps every entry as evidence); the message names the first new one.
    private static void Announce(List<LedgerEntry> fresh, List<LedgerEntry> missing)
    {
        if (fresh.Count > 0)
        {
            var text = new StringBuilder("TrollLedger: " + fresh.Count +
                                         " troll(s) of the file - each is not in this world now (first time " +
                                         "noticed): ");
            for (int i = 0; i < fresh.Count; i++)
            {
                LedgerEntry e = fresh[i];
                text.Append(i == 0 ? "" : "; ").Append(e.Name).Append(" [").Append(e.Id).Append("] last seen at ")
                    .Append(e.X.ToString("0")).Append(" / ").Append(e.Z.ToString("0"));
            }

            ModLog.Info(text.ToString());
            LedgerEntry first = fresh[0];
            Notify.Show(
                Loc.T("stevethetroll_ledger_missing", fresh.Count.ToString(), first.Name, first.X.ToString("0"),
                    first.Z.ToString("0")), Notify.Kind.Farm);
        }

        if (ModLog.DebugOn)
        {
            LogStillMissing(missing);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Announce:0", 2d))
        {
            ModLog.Every("TrollLedger.Announce:0", 2d, $"TrollLedger.Announce: done - {fresh.Count} new, {missing.Count} missing");
        }
    }

    // The entries that were reported before and are still missing (kept as evidence), in one debug line.
    private static void LogStillMissing(List<LedgerEntry> missing)
    {
        var still = new StringBuilder();
        foreach (LedgerEntry e in missing)
        {
            if (e.Missing)
            {
                still.Append(still.Length == 0 ? "" : "; ").Append(e.Name).Append(" [").Append(e.Id)
                    .Append("] since ").Append(e.MissingSince);
            }
        }

        if (still.Length > 0)
        {
            ModLog.Verbose("TrollLedger: still missing (reported before, kept as evidence): " + still);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.LogStillMissing:0", 2d))
        {
            ModLog.Every("TrollLedger.LogStillMissing:0", 2d, $"TrollLedger.LogStillMissing: done - {missing.Count} missing");
        }
    }

    /// The ledger text for the list. Expected outcome: a JSON object with one entry per troll (id, name, place, health,
    /// loaded, frozen, dead, missing); trolls of the last session that are gone stay in it.
    internal static string Build(IList<TrollInfo> trolls)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Build", 2d))
        {
            ModLog.Every("TrollLedger.Build", 2d, $"TrollLedger.Build(trolls={trolls})");
        }

        if (!_read)
        {
            string why;
            _previous = ReadFile(
                out why); // the file of this world from before (kept evidence); another world's file is ignored
            _read = true;
        }

        var live = new List<LedgerEntry>();
        for (int i = 0; i < trolls.Count; i++)
        {
            TrollInfo t = trolls[i];
            live.Add(new LedgerEntry
            {
                Id = t.Id,
                Name = t.Name,
                X = t.X,
                Y = t.Y,
                Z = t.Z,
                Health = t.Health,
                Loaded = t.Loaded,
                Frozen = TrollFrozenWatch.IsFrozen(t.Id),
                Dead = t.DiedTicks > 0
            });
        }

        var loaded = new List<string>();
        foreach (LedgerEntry e in live)
        {
            if (e.Loaded)
            {
                loaded.Add(e.Id);
            }
        }

        List<LedgerEntry> all =
            LedgerRules.Merge(_previous, live, KnownOrNull(loaded), DateTime.UtcNow);
        _previous = all;
        return LedgerRules.Format(ZNet.instance != null ? ZNet.instance.GetWorldName() : "",
            ZNet.instance != null ? ZNet.instance.GetWorldUID() : 0L,
            Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L, all);
    }

    private static string Safe(string world)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Safe", 2d))
        {
            ModLog.Every("TrollLedger.Safe", 2d, $"TrollLedger.Safe(world={world})");
        }

        foreach (char c in Path.GetInvalidFileNameChars())
        {
            world = (world ?? "world").Replace(c, '_');
        }

        {
            string safe = string.IsNullOrEmpty(world) ? "world" : world;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Safe:706", 2d))
            {
                ModLog.Every("TrollLedger.Safe:706", 2d, $"TrollLedger.Safe: returns {safe} (line 706)");
            }

            return safe;
        }
    }
}
