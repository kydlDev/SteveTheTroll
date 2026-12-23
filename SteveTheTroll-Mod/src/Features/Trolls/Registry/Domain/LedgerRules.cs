// LedgerRules.cs - One troll of the ledger file (trolls.json). Plain data, no game types

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Registry.Domain;

/// <summary>One troll of the ledger file (trolls.json). Plain data, no game types.</summary>
internal sealed class LedgerEntry
{
    internal string Id = "";
    internal string Name = "";
    internal string MissingSince = "";
    internal bool Loaded;
    internal bool Frozen;
    internal bool Dead;
    internal bool Missing;
    internal float X;
    internal float Y;
    internal float Z;
    internal float Health;
}

/// <summary>
///     NEXT_STEPS item 4, step 4, read-back (2026-11-06): the game-free rules of the troll ledger. The file belongs to
///     ONE world (name AND world uid, user 2026-11-06): a file whose world does not match is never used. On join the
///     server compares the file with the trolls that exist in the world now: an entry without a troll is MISSING
///     (reported once, kept in the file as missing with the time it was first noticed, dropped after KeepDays or when
///     the troll is dead). A client does not know every ZDO, so it never flags anything missing.
/// </summary>
internal static partial class LedgerRules
{
    internal const int KeepDays = 7;
    private const string StampFormat = "yyyy-MM-ddTHH:mm:ssZ";

    /// The file text for a world and its entries (one entry per line - Parse reads it back). Expected outcome: a JSON
    /// object with world, worldUid, player and trolls.
    /// <summary>
    ///     Upper bound for every ledger regex (Sonar S6444): the ledger is a few KB of our own text, so one second
    ///     means pathological input.
    /// </summary>
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// Performance (user 2026-11-17: the host stuttered 12 - 78 ms in one frame ~20 s after joining and at the 30 s
    /// writes, because the whole world was scanned in one frame): the troll ZDOs are now gathered by a background scan
    /// spread over frames. A new pass is due on the server only, when none is running and the last one is at least
    /// `interval` seconds old (or there was none yet: `lastDoneAt` below 0). Expected outcome: true when a pass should
    /// start now.
    internal static bool ScanDue(bool isServer, bool scanning, float now, float lastDoneAt, float interval)
    {
        if (RuleLog.Due("LedgerRules.ScanDue", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.ScanDue", RuleLog.StatusSeconds,
                $"LedgerRules.ScanDue(isServer={isServer}, scanning={scanning}, now={now}, lastDoneAt={lastDoneAt}, " +
                $"interval={interval})");
        }

        bool scanDue = isServer && !scanning && (lastDoneAt < 0f || now - lastDoneAt >= interval);
        if (RuleLog.Due("LedgerRules.ScanDue:59", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.ScanDue:59", RuleLog.StatusSeconds, $"LedgerRules.ScanDue: returns {scanDue}");
        }

        return scanDue;
    }

    /// The ids that count as existing when the file is written: the last finished world scan plus the trolls loaded
    /// right now (they exist, even when the scan is older than their spawn). False (known = null) when no scan has
    /// finished yet (a client, or the first pass is still running): nothing is flagged missing then. Expected outcome:
    /// true with a new set, or false with null.
    internal static bool TryKnownIds(ISet<string> scanned, IEnumerable<string> loaded, out HashSet<string> known)
    {
        known = null;
        if (RuleLog.Due("LedgerRules.KnownIds", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.KnownIds", RuleLog.StatusSeconds,
                $"LedgerRules.KnownIds(scanned={scanned}, loaded={loaded})");
        }

        if (scanned == null)
        {
            bool hasKnownIds = known != null;
            if (RuleLog.Due("LedgerRules.KnownIds:noScan", RuleLog.StatusSeconds))
            {
                RuleLog.Every("LedgerRules.KnownIds:noScan", RuleLog.StatusSeconds,
                    $"LedgerRules.KnownIds: returns {hasKnownIds} - no finished scan, loaded={loaded}");
            }

            return hasKnownIds;
        }

        var ids = new HashSet<string>(scanned);
        if (loaded != null)
        {
            foreach (string id in loaded)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    ids.Add(id);
                }
            }
        }

        known = ids;
        bool hasIds = known != null;
        if (RuleLog.Due("LedgerRules.KnownIds:known", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.KnownIds:known", RuleLog.StatusSeconds,
                $"LedgerRules.KnownIds: returns {hasIds} - known ids {ids.Count}");
        }

        return hasIds;
    }

    /// Does the file belong to this world? Expected outcome: true only when the world uid is known (not 0) and equal
    /// AND the names are equal (ignoring case).
    internal static bool Matches(string fileWorld, long fileUid, string world, long uid)
    {
        if (RuleLog.Due("LedgerRules.Matches", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Matches", RuleLog.StatusSeconds,
                $"LedgerRules.Matches(fileWorld={fileWorld}, fileUid={fileUid}, world={world}, uid={uid})");
        }

        bool matches = uid != 0L && fileUid == uid &&
                       string.Equals(fileWorld ?? "", world ?? "", StringComparison.OrdinalIgnoreCase);
        if (RuleLog.Due("LedgerRules.Matches:128", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Matches:128", RuleLog.StatusSeconds, $"LedgerRules.Matches: returns {matches}");
        }

        return matches;
    }

    /// The UTC time as the file writes it. Expected outcome: "yyyy-MM-ddTHH:mm:ssZ".
    internal static string Stamp(DateTime utc)
    {
        if (RuleLog.Due("LedgerRules.Stamp", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Stamp", RuleLog.StatusSeconds, $"LedgerRules.Stamp(utc={utc})");
        }

        string toUniversalTime = utc.ToUniversalTime().ToString(StampFormat, CultureInfo.InvariantCulture);
        if (RuleLog.Due("LedgerRules.Stamp:147", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Stamp:147", RuleLog.StatusSeconds,
                $"LedgerRules.Stamp: returns {toUniversalTime}");
        }

        return toUniversalTime;
    }

    internal static string Format(string world, long worldUid, long player, IList<LedgerEntry> entries)
    {
        if (RuleLog.Due("LedgerRules.Format", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Format", RuleLog.StatusSeconds,
                $"LedgerRules.Format(world={world}, worldUid={worldUid}, player={player}, entries={entries})");
        }

        StringBuilder sb = new StringBuilder("{\n  \"world\": \"").Append(Esc(world)).Append("\",\n  \"worldUid\": ")
            .Append(worldUid.ToString(CultureInfo.InvariantCulture)).Append(",\n  \"player\": ")
            .Append(player.ToString(CultureInfo.InvariantCulture)).Append(",\n  \"trolls\": [");
        for (int i = 0; i < entries.Count; i++)
        {
            LedgerEntry t = entries[i];
            sb.Append(i == 0 ? "\n" : ",\n").Append("    { \"id\": \"").Append(Esc(t.Id)).Append("\", \"name\": \"")
                .Append(Esc(t.Name)).Append("\", \"x\": ").Append(Num(t.X, "0.#")).Append(", \"y\": ")
                .Append(Num(t.Y, "0.#")).Append(", \"z\": ").Append(Num(t.Z, "0.#")).Append(", \"health\": ")
                .Append(Num(t.Health, "0")).Append(", \"loaded\": ").Append(Bool(t.Loaded))
                .Append(", \"frozen\": ").Append(Bool(t.Frozen)).Append(", \"dead\": ").Append(Bool(t.Dead));
            if (t.Missing)
            {
                sb.Append(", \"missing\": true, \"missingSince\": \"").Append(Esc(t.MissingSince)).Append("\"");
            }

            sb.Append(" }");
        }

        string append = sb.Append("\n  ]\n}\n").ToString();
        if (RuleLog.Due("LedgerRules.Format:185", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Format:185", RuleLog.StatusSeconds, $"LedgerRules.Format: returns {append}");
        }

        return append;
    }

    /// Reads a ledger text. Expected outcome: the entries (empty for anything that is not a ledger; throws only
    /// RegexMatchTimeoutException on pathological input - the caller logs it); world / uid / player are what the header
    /// says (null / 0 when missing).
    internal static List<LedgerEntry> Parse(string json, out string world, out long worldUid, out long player)
    {
        if (RuleLog.Due("LedgerRules.Parse", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Parse", RuleLog.StatusSeconds, $"LedgerRules.Parse(json={json})");
        }

        world = null;
        worldUid = 0L;
        player = 0L;
        var list = new List<LedgerEntry>();
        if (string.IsNullOrEmpty(json))
        {
            List<LedgerEntry> parse = list;
            if (RuleLog.Due("LedgerRules.Parse:213", RuleLog.StatusSeconds))
            {
                RuleLog.Every("LedgerRules.Parse:213", RuleLog.StatusSeconds,
                    $"LedgerRules.Parse: returns {parse}");
            }

            return parse;
        }

        Match m = Regex.Match(json, "\"world\":\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.None, RegexTimeout);
        world = m.Success ? Unesc(m.Groups[1].Value) : null;
        worldUid = Long(json, "worldUid");
        player = Long(json, "player");
        foreach (string line in json.Split('\n'))
        {
            Match id = Regex.Match(line, "\"id\":\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.None, RegexTimeout);
            if (!id.Success)
            {
                continue;
            }

            list.Add(new LedgerEntry
            {
                Id = Unesc(id.Groups[1].Value),
                Name = Unesc(Str(line, "name")),
                X = Flt(line, "x"),
                Y = Flt(line, "y"),
                Z = Flt(line, "z"),
                Health = Flt(line, "health"),
                Loaded = Flag(line, "loaded"),
                Frozen = Flag(line, "frozen"),
                Dead = Flag(line, "dead"),
                Missing = Flag(line, "missing"),
                MissingSince = Unesc(Str(line, "missingSince"))
            });
        }

        List<LedgerEntry> parseResult = list;
        if (RuleLog.Due("LedgerRules.Parse:252", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Parse:252", RuleLog.StatusSeconds, $"LedgerRules.Parse: returns {parseResult}");
        }

        return parseResult;
    }

    /// The new file content: every live troll (flagged missing when `existing` is known and has no such troll), plus
    /// the previous entries that are not live (kept; flagged missing when their troll is gone; dropped when dead or
    /// missing for KeepDays). `existing` = the ids of the troll ZDOs of the world, null = not known (a client) -
    /// nothing is flagged then. Expected outcome: live entries first (in order), then the kept previous ones.
    internal static List<LedgerEntry> Merge(IList<LedgerEntry> previous, IList<LedgerEntry> live, ISet<string> existing,
        DateTime utcNow)
    {
        if (RuleLog.Due("LedgerRules.Merge", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Merge", RuleLog.StatusSeconds,
                $"LedgerRules.Merge(previous={previous}, live={live}, existing={existing}, utcNow={utcNow})");
        }

        var result = new List<LedgerEntry>();
        var seen = new HashSet<string>();
        string now = Stamp(utcNow);
        foreach (LedgerEntry e in live)
        {
            result.Add(MarkLive(e, Find(previous, e.Id), existing, now));
            seen.Add(e.Id);
        }

        foreach (LedgerEntry p in previous)
        {
            if (!seen.Contains(p.Id) && !p.Dead && Carry(p, existing, now, utcNow))
            {
                result.Add(p);
            }
        }

        if (RuleLog.Due("LedgerRules.Merge:291", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Merge:291", RuleLog.StatusSeconds, $"LedgerRules.Merge: returns {result}");
        }

        return result;
    }

    // A live entry: missing when its troll no longer exists, with the time it went missing (kept from the last pass).
    private static LedgerEntry MarkLive(LedgerEntry e, LedgerEntry prev, ISet<string> existing, string now)
    {
        e.Missing = !e.Dead && existing != null && !existing.Contains(e.Id);
        bool keepSince = prev != null && prev.Missing && prev.MissingSince.Length > 0;
        string since = keepSince ? prev.MissingSince : now;
        e.MissingSince = e.Missing ? since : "";
        if (RuleLog.Due("LedgerRules.MarkLive:306", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.MarkLive:306", RuleLog.StatusSeconds,
                $"LedgerRules.MarkLive: returns {e} - inputs (now={now})");
        }

        return e;
    }

    // An entry of the last pass that is not live now: marked missing when its troll is gone, dropped when it has been
    // missing longer than KeepDays. Expected outcome: false when the entry is dropped.
    private static bool Carry(LedgerEntry p, ISet<string> existing, string now, DateTime utcNow)
    {
        bool keep = true;
        if (existing != null && !existing.Contains(p.Id))
        {
            p.Missing = true;
            if (p.MissingSince.Length == 0)
            {
                p.MissingSince = now;
            }

            keep = !LongGone(p.MissingSince, utcNow);
        }
        else
        {
            p.Missing = false;
            p.MissingSince = "";
        }

        if (RuleLog.Due("LedgerRules.Carry:335", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Carry:335", RuleLog.StatusSeconds,
                $"LedgerRules.Carry: returns {keep} - inputs (p={p}, now={now})");
        }

        return keep;
    }

    // The stamp is older than KeepDays.
    private static bool LongGone(string stamp, DateTime utcNow)
    {
        DateTime since;
        bool gone = DateTime.TryParseExact(stamp, StampFormat, CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out since) &&
                    utcNow.ToUniversalTime() - since > TimeSpan.FromDays(KeepDays);
        if (RuleLog.Due("LedgerRules.LongGone:350", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.LongGone:350", RuleLog.StatusSeconds,
                $"LedgerRules.LongGone: returns {gone} - inputs (stamp={stamp})");
        }

        return gone;
    }

    /// The entries of the file whose troll does not exist in the world now. Expected outcome: living entries only;
    /// empty when `existing` is null (not known).
    internal static List<LedgerEntry> MissingEntries(IList<LedgerEntry> file, ISet<string> existing)
    {
        if (RuleLog.Due("LedgerRules.MissingEntries", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.MissingEntries", RuleLog.StatusSeconds,
                $"LedgerRules.MissingEntries(file={file}, existing={existing})");
        }

        var list = new List<LedgerEntry>();
        if (existing == null)
        {
            List<LedgerEntry> missingEntries = list;
            if (RuleLog.Due("LedgerRules.MissingEntries:374", RuleLog.StatusSeconds))
            {
                RuleLog.Every("LedgerRules.MissingEntries:374", RuleLog.StatusSeconds,
                    $"LedgerRules.MissingEntries: returns {missingEntries}");
            }

            return missingEntries;
        }

        foreach (LedgerEntry e in file)
        {
            if (!e.Dead && !existing.Contains(e.Id))
            {
                list.Add(e);
            }
        }

        List<LedgerEntry> missingEntriesResult = list;
        if (RuleLog.Due("LedgerRules.MissingEntries:394", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.MissingEntries:394", RuleLog.StatusSeconds,
                $"LedgerRules.MissingEntries: returns {missingEntriesResult}");
        }

        return missingEntriesResult;
    }

    /// T-217 O2 (manual test 20261110: the same 28, then 36 ids were logged and the "N trolls are missing" message
    /// shown again at every join): of the missing entries, the ones the file has NOT flagged as missing yet - those are
    /// reported (log line + message); the flagged ones were reported at an earlier visit and stay in the file as
    /// evidence. Expected outcome: only entries with Missing == false, in the order given; empty for null or an empty
    /// list.
    internal static List<LedgerEntry> NewlyMissing(IList<LedgerEntry> missing)
    {
        if (RuleLog.Due("LedgerRules.NewlyMissing", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.NewlyMissing", RuleLog.StatusSeconds,
                $"LedgerRules.NewlyMissing(missing={missing})");
        }

        var list = new List<LedgerEntry>();
        if (missing == null)
        {
            List<LedgerEntry> newlyMissing = list;
            if (RuleLog.Due("LedgerRules.NewlyMissing:421", RuleLog.StatusSeconds))
            {
                RuleLog.Every("LedgerRules.NewlyMissing:421", RuleLog.StatusSeconds,
                    $"LedgerRules.NewlyMissing: returns {newlyMissing}");
            }

            return newlyMissing;
        }

        foreach (LedgerEntry e in missing)
        {
            if (!e.Missing)
            {
                list.Add(e);
            }
        }

        List<LedgerEntry> newlyMissingResult = list;
        if (RuleLog.Due("LedgerRules.NewlyMissing:441", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.NewlyMissing:441", RuleLog.StatusSeconds,
                $"LedgerRules.NewlyMissing: returns {newlyMissingResult}");
        }

        return newlyMissingResult;
    }

    private static LedgerEntry Find(IList<LedgerEntry> list, string id)
    {
        if (RuleLog.Due("LedgerRules.Find", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Find", RuleLog.StatusSeconds, $"LedgerRules.Find(list={list}, id={id})");
        }

        foreach (LedgerEntry e in list)
        {
            if (e.Id == id)
            {
                LedgerEntry find = e;
                if (RuleLog.Due("LedgerRules.Find:464", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("LedgerRules.Find:464", RuleLog.StatusSeconds,
                        $"LedgerRules.Find: returns {find}");
                }

                return find;
            }
        }

        if (RuleLog.Due("LedgerRules.Find:476", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Find:476", RuleLog.StatusSeconds,
                $"LedgerRules.Find: returns null - inputs (list={list}, id={id})");
        }

        return null;
    }
}
