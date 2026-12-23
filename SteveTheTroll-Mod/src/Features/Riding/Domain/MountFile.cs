// MountFile.cs - T-213 (user 2026-11-06, multiplayer): each client keeps track of which troll its ...

using System.Globalization;
using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Riding.Domain;

/// <summary>
///     T-213 (user 2026-11-06, multiplayer): each client keeps track of which troll its player rides, in a small file
///     in the config folder. Format, one line: `player=&lt;id&gt;;troll=&lt;id&gt;` (ids in the mod's own troll id
///     form, e.g. a hex string). An empty or missing file = not mounted. Game-free so the lab and unit tests read it.
/// </summary>
internal static class MountFile
{
    private const string TrollPart = "troll=";

    internal const string FileName = "SteveTheTroll.mount.txt";

    /// Expected outcome: the line the file holds for this player riding this troll; an empty string when nobody rides
    /// (the file is then emptied).
    internal static string Write(long playerId, string trollId)
    {
        if (RuleLog.Due("MountFile.Write", RuleLog.StatusSeconds))
        {
            RuleLog.Every("MountFile.Write", RuleLog.StatusSeconds,
                $"MountFile.Write(playerId={playerId}, trollId={trollId})");
        }

        return string.IsNullOrEmpty(trollId)
            ? ""
            : $"player={playerId.ToString(CultureInfo.InvariantCulture)};troll={trollId}";
    }

    /// Reads a file's text. Expected outcome: true with the ids for a valid line of THIS player; false (and empty
    /// outputs) for anything else - another player's line, damage, empty.
    internal static bool TryRead(string text, long playerId, out string trollId)
    {
        if (RuleLog.Due("MountFile.TryRead", RuleLog.StatusSeconds))
        {
            RuleLog.Every("MountFile.TryRead", RuleLog.StatusSeconds,
                $"MountFile.TryRead(text={text}, playerId={playerId})");
        }

        bool ok = TryParseLine(text, playerId, out string troll);
        trollId = troll;
        if (RuleLog.Due("MountFile.TryRead:47", RuleLog.StatusSeconds))
        {
            RuleLog.Every("MountFile.TryRead:47", RuleLog.StatusSeconds,
                $"MountFile.TryRead: returns {ok} - inputs (text={text}, playerId={playerId})");
        }

        return ok;
    }

    /// "player=&lt;id&gt;;troll=&lt;id&gt;" (first line only) of THIS player. Expected outcome: true with the troll id;
    /// false with "" for empty text, a wrong shape, another player or an empty troll id.
    private static bool TryParseLine(string text, long playerId, out string troll)
    {
        if (RuleLog.Due("MountFile.TryParseLine", RuleLog.StatusSeconds))
        {
            RuleLog.Every("MountFile.TryParseLine", RuleLog.StatusSeconds,
                $"MountFile.TryParseLine(text={text}, playerId={playerId})");
        }

        troll = "";
        bool ok = false;
        if (!string.IsNullOrWhiteSpace(text))
        {
            string line = text.Trim();
            int cut = line.IndexOfAny(new[] { '\r', '\n' });
            string[] parts = (cut >= 0 ? line.Substring(0, cut) : line).Split(';');
            // "player=<id>;troll=<id>", written by this mod: only the line of this very player counts
            string begin = "player=" + playerId.ToString(CultureInfo.InvariantCulture);
            bool mine = parts.Length == 2 && parts[0].Trim() == begin &&
                        parts[1].StartsWith(TrollPart, StringComparison.Ordinal);
            string id = mine ? parts[1].Substring(TrollPart.Length).Trim() : "";
            ok = id.Length > 0;
            troll = id;
        }

        if (RuleLog.Due("MountFile.TryParseLine:80", RuleLog.StatusSeconds))
        {
            RuleLog.Every("MountFile.TryParseLine:80", RuleLog.StatusSeconds,
                $"MountFile.TryParseLine: returns {ok} - troll {troll}");
        }

        return ok;
    }
}
