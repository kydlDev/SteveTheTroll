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
    internal string Id = "", Name = "", MissingSince = "";
    internal bool Loaded, Frozen, Dead, Missing;
    internal float X, Y, Z, Health;
}

/// <summary>
///     NEXT_STEPS item 4, step 4, read-back (2026-11-06): the game-free rules of the troll ledger. The file belongs to
///     ONE world (name AND world uid, user 2026-11-06): a file whose world does not match is never used. On join the
///     server compares the file with the trolls that exist in the world now: an entry without a troll is MISSING
///     (reported once, kept in the file as missing with the time it was first noticed, dropped after KeepDays or when
///     the troll is dead). A client does not know every ZDO, so it never flags anything missing.
/// </summary>
internal static class LedgerRules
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
        if (RuleLog.Due("LedgerRules.ScanDue", 2d))
        {
            RuleLog.Every("LedgerRules.ScanDue", 2d,
                $"LedgerRules.ScanDue(isServer={isServer}, scanning={scanning}, now={now}, lastDoneAt={lastDoneAt}, " +
                $"interval={interval})");
        }

        {
            bool scanDue = isServer && !scanning && (lastDoneAt < 0f || now - lastDoneAt >= interval);
            if (RuleLog.Due("LedgerRules.ScanDue:34", 2d))
            {
                RuleLog.Every("LedgerRules.ScanDue:34", 2d, $"LedgerRules.ScanDue: returns {scanDue} (line 34)");
            }

            return scanDue;
        }
    }

    /// The ids that count as existing when the file is written: the last finished world scan plus the trolls loaded
    /// right now (they exist, even when the scan is older than their spawn). False (known = null) when no scan has finished yet (a
    /// client, or the first pass is still running): nothing is flagged missing then. Expected outcome: true with a new
    /// set, or false with null.
    internal static bool TryKnownIds(ISet<string> scanned, IEnumerable<string> loaded, out HashSet<string> known)
    {
        known = null;
        if (RuleLog.Due("LedgerRules.KnownIds", 2d))
        {
            RuleLog.Every("LedgerRules.KnownIds", 2d, $"LedgerRules.KnownIds(scanned={scanned}, loaded={loaded})");
        }

        if (scanned == null)
        {
            bool hasKnownIds = known != null;
            if (RuleLog.Due("LedgerRules.KnownIds:noScan", 2d))
            {
                RuleLog.Every("LedgerRules.KnownIds:noScan", 2d,
                    $"LedgerRules.KnownIds: returns {hasKnownIds} (line 84) - no finished scan, loaded={loaded}");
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
        if (RuleLog.Due("LedgerRules.KnownIds:known", 2d))
        {
            RuleLog.Every("LedgerRules.KnownIds:known", 2d,
                $"LedgerRules.KnownIds: returns {hasIds} (line 107) - known ids {ids.Count}");
        }

        return hasIds;
    }

    /// Does the file belong to this world? Expected outcome: true only when the world uid is known (not 0) and equal
    /// AND the names are equal (ignoring case).
    internal static bool Matches(string fileWorld, long fileUid, string world, long uid)
    {
        if (RuleLog.Due("LedgerRules.Matches", 2d))
        {
            RuleLog.Every("LedgerRules.Matches", 2d,
                $"LedgerRules.Matches(fileWorld={fileWorld}, fileUid={fileUid}, world={world}, uid={uid})");
        }

        {
            bool matches = uid != 0L && fileUid == uid &&
                           string.Equals(fileWorld ?? "", world ?? "", StringComparison.OrdinalIgnoreCase);
            if (RuleLog.Due("LedgerRules.Matches:66", 2d))
            {
                RuleLog.Every("LedgerRules.Matches:66", 2d, $"LedgerRules.Matches: returns {matches} (line 66)");
            }

            return matches;
        }
    }

    /// The UTC time as the file writes it. Expected outcome: "yyyy-MM-ddTHH:mm:ssZ".
    internal static string Stamp(DateTime utc)
    {
        if (RuleLog.Due("LedgerRules.Stamp", 2d))
        {
            RuleLog.Every("LedgerRules.Stamp", 2d, $"LedgerRules.Stamp(utc={utc})");
        }

        {
            string toUniversalTime = utc.ToUniversalTime().ToString(StampFormat, CultureInfo.InvariantCulture);
            if (RuleLog.Due("LedgerRules.Stamp:73", 2d))
            {
                RuleLog.Every("LedgerRules.Stamp:73", 2d, $"LedgerRules.Stamp: returns {toUniversalTime} (line 73)");
            }

            return toUniversalTime;
        }
    }

    internal static string Format(string world, long worldUid, long player, IList<LedgerEntry> entries)
    {
        if (RuleLog.Due("LedgerRules.Format", 2d))
        {
            RuleLog.Every("LedgerRules.Format", 2d,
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

        {
            string append = sb.Append("\n  ]\n}\n").ToString();
            if (RuleLog.Due("LedgerRules.Format:99", 2d))
            {
                RuleLog.Every("LedgerRules.Format:99", 2d, $"LedgerRules.Format: returns {append} (line 99)");
            }

            return append;
        }
    }

    /// Reads a ledger text. Expected outcome: the entries (empty for anything that is not a ledger; throws only
    /// RegexMatchTimeoutException on pathological input - the caller logs it); world / uid / player are what the header
    /// says (null / 0 when missing).
    internal static List<LedgerEntry> Parse(string json, out string world, out long worldUid, out long player)
    {
        if (RuleLog.Due("LedgerRules.Parse", 2d))
        {
            RuleLog.Every("LedgerRules.Parse", 2d, $"LedgerRules.Parse(json={json})");
        }

        world = null;
        worldUid = 0L;
        player = 0L;
        var list = new List<LedgerEntry>();
        if (string.IsNullOrEmpty(json))
        {
            {
                List<LedgerEntry> parse = list;
                if (RuleLog.Due("LedgerRules.Parse:112", 2d))
                {
                    RuleLog.Every("LedgerRules.Parse:112", 2d,
                        $"LedgerRules.Parse: returns {parse} (line 112)");
                }

                return parse;
            }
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

        {
            List<LedgerEntry> parseResult = list;
            if (RuleLog.Due("LedgerRules.Parse:143", 2d))
            {
                RuleLog.Every("LedgerRules.Parse:143", 2d, $"LedgerRules.Parse: returns {parseResult} (line 143)");
            }

            return parseResult;
        }
    }

    /// The new file content: every live troll (flagged missing when `existing` is known and has no such troll), plus
    /// the previous entries that are not live (kept; flagged missing when their troll is gone; dropped when dead or
    /// missing for KeepDays). `existing` = the ids of the troll ZDOs of the world, null = not known (a client) -
    /// nothing is flagged then. Expected outcome: live entries first (in order), then the kept previous ones.
    internal static List<LedgerEntry> Merge(IList<LedgerEntry> previous, IList<LedgerEntry> live, ISet<string> existing,
        DateTime utcNow)
    {
        if (RuleLog.Due("LedgerRules.Merge", 2d))
        {
            RuleLog.Every("LedgerRules.Merge", 2d,
                $"LedgerRules.Merge(previous={previous}, live={live}, existing={existing}, utcNow={utcNow})");
        }

        var result = new List<LedgerEntry>();
        var seen = new HashSet<string>();
        string now = Stamp(utcNow);
        foreach (LedgerEntry e in live)
        {
            seen.Add(e.Id);
            LedgerEntry prev = Find(previous, e.Id);
            e.Missing = !e.Dead && existing != null && !existing.Contains(e.Id);
            bool keepSince = prev != null && prev.Missing && prev.MissingSince.Length > 0;
            string since = "";
            if (e.Missing)
            {
                since = keepSince ? prev.MissingSince : now;
            }

            e.MissingSince = since;
            result.Add(e);
        }

        foreach (LedgerEntry p in previous)
        {
            if (seen.Contains(p.Id) || p.Dead)
            {
                continue;
            }

            bool gone = existing != null && !existing.Contains(p.Id);
            if (gone)
            {
                p.Missing = true;
                if (p.MissingSince.Length == 0)
                {
                    p.MissingSince = now;
                }

                DateTime since;
                if (DateTime.TryParseExact(p.MissingSince, StampFormat, CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out since) &&
                    utcNow.ToUniversalTime() - since > TimeSpan.FromDays(KeepDays))
                {
                    continue;
                }
            }
            else
            {
                p.Missing = false;
                p.MissingSince = "";
            }

            result.Add(p);
        }

        {
            List<LedgerEntry> resultResult = result;
            if (RuleLog.Due("LedgerRules.Merge:196", 2d))
            {
                RuleLog.Every("LedgerRules.Merge:196", 2d, $"LedgerRules.Merge: returns {resultResult} (line 196)");
            }

            return resultResult;
        }
    }

    /// The entries of the file whose troll does not exist in the world now. Expected outcome: living entries only;
    /// empty when `existing` is null (not known).
    internal static List<LedgerEntry> MissingEntries(IList<LedgerEntry> file, ISet<string> existing)
    {
        if (RuleLog.Due("LedgerRules.MissingEntries", 2d))
        {
            RuleLog.Every("LedgerRules.MissingEntries", 2d,
                $"LedgerRules.MissingEntries(file={file}, existing={existing})");
        }

        var list = new List<LedgerEntry>();
        if (existing == null)
        {
            {
                List<LedgerEntry> missingEntries = list;
                if (RuleLog.Due("LedgerRules.MissingEntries:206", 2d))
                {
                    RuleLog.Every("LedgerRules.MissingEntries:206", 2d,
                        $"LedgerRules.MissingEntries: returns {missingEntries} (line 206)");
                }

                return missingEntries;
            }
        }

        foreach (LedgerEntry e in file)
        {
            if (!e.Dead && !existing.Contains(e.Id))
            {
                list.Add(e);
            }
        }

        {
            List<LedgerEntry> missingEntriesResult = list;
            if (RuleLog.Due("LedgerRules.MissingEntries:217", 2d))
            {
                RuleLog.Every("LedgerRules.MissingEntries:217", 2d,
                    $"LedgerRules.MissingEntries: returns {missingEntriesResult} (line 217)");
            }

            return missingEntriesResult;
        }
    }

    /// T-217 O2 (manual test 20261110: the same 28, then 36 ids were logged and the "N trolls are missing" message
    /// shown again at every join): of the missing entries, the ones the file has NOT flagged as missing yet - those are
    /// reported (log line + message); the flagged ones were reported at an earlier visit and stay in the file as
    /// evidence. Expected outcome: only entries with Missing == false, in the order given; empty for null or an empty
    /// list.
    internal static List<LedgerEntry> NewlyMissing(IList<LedgerEntry> missing)
    {
        if (RuleLog.Due("LedgerRules.NewlyMissing", 2d))
        {
            RuleLog.Every("LedgerRules.NewlyMissing", 2d, $"LedgerRules.NewlyMissing(missing={missing})");
        }

        var list = new List<LedgerEntry>();
        if (missing == null)
        {
            {
                List<LedgerEntry> newlyMissing = list;
                if (RuleLog.Due("LedgerRules.NewlyMissing:229", 2d))
                {
                    RuleLog.Every("LedgerRules.NewlyMissing:229", 2d,
                        $"LedgerRules.NewlyMissing: returns {newlyMissing} (line 229)");
                }

                return newlyMissing;
            }
        }

        foreach (LedgerEntry e in missing)
        {
            if (!e.Missing)
            {
                list.Add(e);
            }
        }

        {
            List<LedgerEntry> newlyMissingResult = list;
            if (RuleLog.Due("LedgerRules.NewlyMissing:240", 2d))
            {
                RuleLog.Every("LedgerRules.NewlyMissing:240", 2d,
                    $"LedgerRules.NewlyMissing: returns {newlyMissingResult} (line 240)");
            }

            return newlyMissingResult;
        }
    }

    private static LedgerEntry Find(IList<LedgerEntry> list, string id)
    {
        if (RuleLog.Due("LedgerRules.Find", 2d))
        {
            RuleLog.Every("LedgerRules.Find", 2d, $"LedgerRules.Find(list={list}, id={id})");
        }

        foreach (LedgerEntry e in list)
        {
            if (e.Id == id)
            {
                {
                    LedgerEntry find = e;
                    if (RuleLog.Due("LedgerRules.Find:250", 2d))
                    {
                        RuleLog.Every("LedgerRules.Find:250", 2d,
                            $"LedgerRules.Find: returns {find} (line 250)");
                    }

                    return find;
                }
            }
        }

        {
            if (RuleLog.Due("LedgerRules.Find:254", 2d))
            {
                RuleLog.Every("LedgerRules.Find:254", 2d,
                    $"LedgerRules.Find: returns null (line 254) - inputs (list={list}, id={id})");
            }

            return null;
        }
    }

    private static string Num(float v, string format)
    {
        if (RuleLog.Due("LedgerRules.Num", 2d))
        {
            RuleLog.Every("LedgerRules.Num", 2d, $"LedgerRules.Num(v={v}, format={format})");
        }

        {
            string toString = v.ToString(format, CultureInfo.InvariantCulture);
            if (RuleLog.Due("LedgerRules.Num:260", 2d))
            {
                RuleLog.Every("LedgerRules.Num:260", 2d, $"LedgerRules.Num: returns {toString} (line 260)");
            }

            return toString;
        }
    }

    private static string Bool(bool b)
    {
        if (RuleLog.Due("LedgerRules.Bool", 2d))
        {
            RuleLog.Every("LedgerRules.Bool", 2d, $"LedgerRules.Bool(b={b})");
        }

        {
            string boolResult = b ? "true" : "false";
            if (RuleLog.Due("LedgerRules.Bool:266", 2d))
            {
                RuleLog.Every("LedgerRules.Bool:266", 2d, $"LedgerRules.Bool: returns {boolResult} (line 266)");
            }

            return boolResult;
        }
    }

    private static long Long(string s, string key)
    {
        if (RuleLog.Due("LedgerRules.Long", 2d))
        {
            RuleLog.Every("LedgerRules.Long", 2d, $"LedgerRules.Long(s={s}, key={key})");
        }

        Match m = Regex.Match(s, "\"" + key + "\":\\s*(-?\\d+)", RegexOptions.None, RegexTimeout);
        long v;
        {
            long longResult =
                m.Success && long.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)
                    ? v
                    : 0L;
            if (RuleLog.Due("LedgerRules.Long:274", 2d))
            {
                RuleLog.Every("LedgerRules.Long:274", 2d, $"LedgerRules.Long: returns {longResult} (line 274)");
            }

            return longResult;
        }
    }

    private static float Flt(string s, string key)
    {
        if (RuleLog.Due("LedgerRules.Flt", 2d))
        {
            RuleLog.Every("LedgerRules.Flt", 2d, $"LedgerRules.Flt(s={s}, key={key})");
        }

        Match m = Regex.Match(s, "\"" + key + "\":\\s*(-?[0-9.]+)", RegexOptions.None, RegexTimeout);
        float v;
        {
            float flt =
                m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)
                    ? v
                    : 0f;
            if (RuleLog.Due("LedgerRules.Flt:282", 2d))
            {
                RuleLog.Every("LedgerRules.Flt:282", 2d, $"LedgerRules.Flt: returns {flt} (line 282)");
            }

            return flt;
        }
    }

    private static bool Flag(string s, string key)
    {
        if (RuleLog.Due("LedgerRules.Flag", 2d))
        {
            RuleLog.Every("LedgerRules.Flag", 2d, $"LedgerRules.Flag(s={s}, key={key})");
        }

        {
            bool isMatch = Regex.IsMatch(s, "\"" + key + "\":\\s*true", RegexOptions.None, RegexTimeout);
            if (RuleLog.Due("LedgerRules.Flag:288", 2d))
            {
                RuleLog.Every("LedgerRules.Flag:288", 2d, $"LedgerRules.Flag: returns {isMatch} (line 288)");
            }

            return isMatch;
        }
    }

    private static string Str(string s, string key)
    {
        if (RuleLog.Due("LedgerRules.Str", 2d))
        {
            RuleLog.Every("LedgerRules.Str", 2d, $"LedgerRules.Str(s={s}, key={key})");
        }

        Match m = Regex.Match(s, "\"" + key + "\":\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.None, RegexTimeout);
        {
            string str = m.Success ? m.Groups[1].Value : "";
            if (RuleLog.Due("LedgerRules.Str:295", 2d))
            {
                RuleLog.Every("LedgerRules.Str:295", 2d, $"LedgerRules.Str: returns {str} (line 295)");
            }

            return str;
        }
    }

    private static string Esc(string s)
    {
        if (RuleLog.Due("LedgerRules.Esc", 2d))
        {
            RuleLog.Every("LedgerRules.Esc", 2d, $"LedgerRules.Esc(s={s})");
        }

        {
            string esc = (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ")
                .Replace("\r", " ");
            if (RuleLog.Due("LedgerRules.Esc:301", 2d))
            {
                RuleLog.Every("LedgerRules.Esc:301", 2d, $"LedgerRules.Esc: returns {esc} (line 301)");
            }

            return esc;
        }
    }

    private static string Unesc(string s)
    {
        if (RuleLog.Due("LedgerRules.Unesc", 2d))
        {
            RuleLog.Every("LedgerRules.Unesc", 2d, $"LedgerRules.Unesc(s={s})");
        }

        {
            string unesc = (s ?? "").Replace("\\\"", "\"").Replace("\\\\", "\\");
            if (RuleLog.Due("LedgerRules.Unesc:307", 2d))
            {
                RuleLog.Every("LedgerRules.Unesc:307", 2d, $"LedgerRules.Unesc: returns {unesc} (line 307)");
            }

            return unesc;
        }
    }
}
