// TrollLedger.cs - NEXT_STEPS item 4, step 4: the troll ledger, ...

using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System;
using BepInEx;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Registry.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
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
internal static partial class TrollLedger
{
    private const double ScanLogSeconds = 300d;
    private const double FailedLogSeconds = 60d;
    private const double WrittenLogSeconds = 120d;

    private const float WriteSeconds = 30f;
    private const float ReconcileDelay = 20f;

    // Performance (user 2026-11-17): the troll ZDOs of the world are gathered by a background scan, at most
    // ScanBudgetMs per frame (ScanStep, called every frame by TrollRegistry.Tick), a new pass every WriteSeconds.
    // Before, the whole world was scanned in ONE frame at the read-back and at every 30 s write: 12 - 78 ms hitches.
    private const double ScanBudgetMs = 0.5;
    private static readonly Stopwatch ScanClock = new();
    private static List<ZDO> _scan;
    private static int _scanIndex;
    private static HashSet<string> _scanIds;
    private static float _scanDoneAt = -1f;
    private static float _next;
    private static float _joinedAt = -1f;
    private static string _last = "";
    private static string _worldKey = "";
    private static bool _reconciled;
    private static bool _read;
    private static List<LedgerEntry> _previous = new();

    private static bool _lastWritten;

    private static string _movedFor = "";

    /// The entries the last read-back found missing from the world (the tests read it).
    internal static List<LedgerEntry> LastMissing { get; set; } = new();

    /// TrollRegistry.Tick. Expected outcome: true when the file was written this call.
    internal static bool Tick()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.Tick", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.Tick", RuleLog.StatusSeconds, $"TrollLedger.Tick: entered (tick {Environment.TickCount})");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.Tick:77", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.Tick:77", RuleLog.StatusSeconds,
                $"TrollLedger.Tick: returns {wrote} (tick {Environment.TickCount})");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.Cycle:117", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.Cycle:117", RuleLog.StatusSeconds, $"TrollLedger.Cycle: returns {wrote}");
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
                if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.WriteNow:137", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("TrollLedger.WriteNow:137", RuleLog.StatusSeconds,
                        $"TrollLedger.WriteNow: returns 0 (tick {Environment.TickCount})");
                }

                return 0;
            }

            string path = FilePath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, json, new UTF8Encoding(false));
            _last = json;
            _lastWritten = true;

            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollLedger.written", WrittenLogSeconds,
                    "troll ledger written to " + Path.GetDirectoryName(path) + " (" + json.Length + " bytes)");
            }

            return json.Length;
        }
        catch (Exception e)
        {
            ModLog.Every("TrollLedger.failed", FailedLogSeconds, "troll ledger not written: " + e.GetType().Name + ": " + e.Message);
            return -1;
        }
    }

    /// The folder name of this world: its name AND the game's unique world id (ZNet.GetWorldUID), so two worlds that
    /// share a name never read each other's trolls (user 2026-11-06). Expected outcome: "Name_UID", e.g.
    /// "Valheim_8372649182736".
    internal static string WorldFolder()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.WorldFolder", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.WorldFolder", RuleLog.StatusSeconds,
                $"TrollLedger.WorldFolder: entered (tick {Environment.TickCount})");
        }

        string safe = Safe(ZNet.instance.GetWorldName()) + "_" + ZNet.instance.GetWorldUID();
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.WorldFolder:176", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.WorldFolder:176", RuleLog.StatusSeconds,
                $"TrollLedger.WorldFolder: returns {safe}");
        }

        return safe;
    }

    /// The full path of this world's ledger file. Expected outcome:
    /// .../config/SteveTheTroll/trolls-history/Name_UID/trolls.json (an older file in .../SteveTheTroll/Name_UID/ is
    /// moved there once).
    internal static string FilePath()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.FilePath", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.FilePath", RuleLog.StatusSeconds, $"TrollLedger.FilePath: entered (tick {Environment.TickCount})");
        }

        string moveOld = MoveOld(Paths.ConfigPath, WorldFolder());
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.FilePath:198", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.FilePath:198", RuleLog.StatusSeconds,
                $"TrollLedger.FilePath: returns {moveOld}");
        }

        return moveOld;
    }

    /// The ledger path of a world in the trolls-history folder; a file the older version wrote to config/SteveTheTroll/
    /// <world>
    ///     /trolls.json is moved there once (the folder it leaves is removed when empty). Expected outcome: the new
    ///     path; the move is logged, a failed move leaves the old file where it is (never throws).
    internal static string MoveOld(string config, string world)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.MoveOld", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.MoveOld", RuleLog.StatusSeconds, $"TrollLedger.MoveOld(config={config}, world={world})");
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

        string moveOld = path;
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.MoveOld:ret", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.MoveOld:ret", RuleLog.StatusSeconds,
                $"TrollLedger.MoveOld: returns {moveOld} (moved {move}, old {old})");
        }

        return moveOld;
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
            var readFile = new List<LedgerEntry>();
            if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.ReadFile:268", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollLedger.ReadFile:268", RuleLog.StatusSeconds,
                    $"TrollLedger.ReadFile: returns {readFile}");
            }

            return readFile;
        }

        try
        {
            string world;
            long uid;
            long player;
            List<LedgerEntry> list =
                LedgerRules.Parse(File.ReadAllText(path, Encoding.UTF8), out world, out uid, out player);
            if (!LedgerRules.Matches(world, uid, ZNet.instance.GetWorldName(), ZNet.instance.GetWorldUID()))
            {
                why = "the file belongs to another world (file: '" + world + "' uid " + uid + ", this world: '" +
                      ZNet.instance.GetWorldName() + "' uid " + ZNet.instance.GetWorldUID() + ") - ignored";
                var readFileResult = new List<LedgerEntry>();
                if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.ReadFile:290", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("TrollLedger.ReadFile:290", RuleLog.StatusSeconds,
                        $"TrollLedger.ReadFile: returns {readFileResult}");
                }

                return readFileResult;
            }

            List<LedgerEntry> listResult = list;
            if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.ReadFile:302", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollLedger.ReadFile:302", RuleLog.StatusSeconds,
                    $"TrollLedger.ReadFile: returns {listResult}");
            }

            return listResult;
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
        bool isServer = ZNet.instance != null && ZNet.instance.IsServer();
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollLedger.IsServer:322", RuleLog.StatusSeconds, $"TrollLedger.IsServer: returns {isServer}");
        }

        return isServer;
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.ScanStep:357", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.ScanStep:357", RuleLog.StatusSeconds,
                $"TrollLedger.ScanStep: returns {finished} (tick {Environment.TickCount})");
        }

        return finished;
    }

    // Scans as many ZDO slices as the frame budget allows. Expected outcome: true when the whole pass is done (the ids
    // are remembered and the pass is closed).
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

            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollLedger.scan", ScanLogSeconds,
                    "TrollLedger: background world scan finished - " + ids.Count + " troll ZDO(s) (last frame " + slices +
                    " slice(s), " + ScanClock.Elapsed.TotalMilliseconds.ToString("0.00", CultureInfo.InvariantCulture) + " ms)");
            }

            _scan = null;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.Slice:387", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.Slice:387", RuleLog.StatusSeconds,
                $"TrollLedger.Slice: returns {done} - slices {slices}");
        }

        return done;
    }

    private static HashSet<string> RememberScan(HashSet<string> ids)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.RememberScan", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.RememberScan", RuleLog.StatusSeconds, $"TrollLedger.RememberScan(ids={ids})");
        }

        if (ids != null)
        {
            _scanIds = ids;
            _scanDoneAt = Time.time;
        }

        HashSet<string> rememberScan = ids;
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.RememberScan:411", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.RememberScan:411", RuleLog.StatusSeconds,
                $"TrollLedger.RememberScan: returns {rememberScan}");
        }

        return rememberScan;
    }

    private static HashSet<string> IdsOf(List<ZDO> zdos)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.IdsOf", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.IdsOf", RuleLog.StatusSeconds, $"TrollLedger.IdsOf(zdos={zdos})");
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

        HashSet<string> idsOf = ids;
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.IdsOf:439", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.IdsOf:439", RuleLog.StatusSeconds, $"TrollLedger.IdsOf: returns {idsOf}");
        }

        return idsOf;
    }

    /// The ids of every troll ZDO of this world, scanned NOW in one go (the forced read-back of the tests; the game
    /// uses the background scan). Expected outcome: the set on the server / in single player; null on a client (it does
    /// not know every ZDO).
    internal static bool TryExistingIds(out HashSet<string> existing)
    {
        existing = null;
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.ExistingIds", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.ExistingIds", RuleLog.StatusSeconds,
                $"TrollLedger.ExistingIds: entered (tick {Environment.TickCount})");
        }

        if (!IsServer() || ZDOMan.instance == null)
        {
            bool hasExisting = existing != null;
            if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.ExistingIds:client", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollLedger.ExistingIds:client", RuleLog.StatusSeconds,
                    $"TrollLedger.ExistingIds: returns {hasExisting} - not the server or no ZDOMan");
            }

            return hasExisting;
        }

        var all = new List<ZDO>();
        int index = 0;
        bool scanDone;
        do
        {
            scanDone = ZDOMan.instance.GetAllZDOsWithPrefabIterative(TrollTaming.TrollPrefab, all, ref index);
        } while (!scanDone);

        existing = IdsOf(all);
        bool scanned = existing != null;
        if (RuleLog.IsOn() && RuleLog.Due("TrollLedger.ExistingIds:server", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollLedger.ExistingIds:server", RuleLog.StatusSeconds,
                $"TrollLedger.ExistingIds: returns {scanned} - ids {existing.Count} from {all.Count} ZDOs");
        }

        return scanned;
    }
}
