// TrollLedger.Split1.cs - Troll Ledger

using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Registry.Domain;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

// Size split of TrollLedger (PROJECT_RULES 7): the members of TrollLedger.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class TrollLedger
{
    /// The read-back: the file against the world. `force` skips the join delay and the once-per-world rule (tests).
    /// Expected outcome: how many troll(s) of the file are missing; -1 = not due.
    private static HashSet<string> KnownOrNull(List<string> loaded)
    {
        HashSet<string> known;
        bool ok = LedgerRules.TryKnownIds(_scanIds, loaded, out known);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.KnownOrNull", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollLedger.KnownOrNull", RuleLog.StatusSeconds, $"TrollLedger.KnownOrNull: scan known {ok}, set {known}");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Reconcile:514", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollLedger.Reconcile:514", RuleLog.StatusSeconds,
                $"TrollLedger.Reconcile: returns {count} - inputs (force={force})");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.ReconcileNow:552", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollLedger.ReconcileNow:552", RuleLog.StatusSeconds,
                $"TrollLedger.ReconcileNow: returns {count} - inputs (force={force})");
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Compare:573", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollLedger.Compare:573", RuleLog.StatusSeconds,
                $"TrollLedger.Compare: returns {missing.Count} - {fresh.Count} new - inputs " +
                $"(ids={ids.Count})");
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
                    .Append(e.X.ToString("0", CultureInfo.InvariantCulture)).Append(" / ").Append(e.Z.ToString("0", CultureInfo.InvariantCulture));
            }

            ModLog.Info(text.ToString());
            LedgerEntry first = fresh[0];
            Notify.Show(
                Loc.T("stevethetroll_ledger_missing", fresh.Count.ToString(), first.Name, first.X.ToString("0", CultureInfo.InvariantCulture),
                    first.Z.ToString("0", CultureInfo.InvariantCulture)), Notify.Kind.Farm);
        }

        if (ModLog.DebugOn)
        {
            LogStillMissing(missing);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Announce:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollLedger.Announce:0", RuleLog.StatusSeconds,
                $"TrollLedger.Announce: done - {fresh.Count} new, {missing.Count} missing");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.LogStillMissing:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollLedger.LogStillMissing:0", RuleLog.StatusSeconds,
                $"TrollLedger.LogStillMissing: done - {missing.Count} missing");
        }
    }


    /// The ledger text for the list. Expected outcome: a JSON object with one entry per troll (id, name, place, health,
    /// loaded, frozen, dead, missing); trolls of the last session that are gone stay in it.
    internal static string Build(IList<TrollInfo> trolls)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Build", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollLedger.Build", RuleLog.StatusSeconds, $"TrollLedger.Build(trolls={trolls})");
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
            LedgerRules.Merge(_previous, live, KnownOrNull(loaded), KyClock.UtcNow.UtcDateTime);
        _previous = all;
        return LedgerRules.Format(ZNet.instance != null ? ZNet.instance.GetWorldName() : "",
            ZNet.instance != null ? ZNet.instance.GetWorldUID() : 0L,
            Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L, all);
    }


    private static string Safe(string world)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Safe", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollLedger.Safe", RuleLog.StatusSeconds, $"TrollLedger.Safe(world={world})");
        }

        foreach (char c in Path.GetInvalidFileNameChars())
        {
            world = (world ?? "world").Replace(c, '_');
        }

        string safe = string.IsNullOrEmpty(world) ? "world" : world;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollLedger.Safe:706", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollLedger.Safe:706", RuleLog.StatusSeconds, $"TrollLedger.Safe: returns {safe}");
        }

        return safe;
    }
}
