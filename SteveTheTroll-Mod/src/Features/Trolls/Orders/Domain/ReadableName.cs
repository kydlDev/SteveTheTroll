// ReadableName.cs - D-214 (user 2026-11-10: "when manual attacks are given, display the English name of ...

using System;
using System.Collections.Generic;
using System.Text;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Orders.Domain;

/// <summary>
///     D-214 (user 2026-11-10: "when manual attacks are given, display the English name of the target, not the
///     prefab"): turns a prefab name of a thing a troll can be sent to (a tree, log, stump, rock, bush ...) into the
///     English words a player knows, when the game has no name for it (no hover text). Pure, no game types.
/// </summary>
internal static class ReadableName
{
    private static readonly string[] Ores = { "copper", "tin", "silver", "iron", "obsidian", "scrap", "coal" };
    private static readonly string[] Leads = { "small", "old", "big", "large", "tiny", "young" };

    private static readonly string[] Species =
        { "beech", "birch", "oak", "pine", "fir", "yggdrasil", "swamp", "ancient", "bush", "shrub" };

    /// Expected outcome: "Beech_small1" -> "Small beech tree", "FirTree_oldLog" -> "Old fir log", "stubbe" -> "Stump",
    /// "Rock_3" -> "Rock", "MineRock_Copper" -> "Copper rock", "SwampTree1_log" -> "Swamp log", an unknown name -> its
    /// words split at "_" and capitals, lower case with a capital first letter ("SomeThing_x2" -> "Some thing x"); ""
    /// -> "".
    internal static string FromPrefab(string prefab)
    {
        string result = "";
        if (!string.IsNullOrEmpty(prefab))
        {
            string p = prefab.Replace("(Clone)", "").Trim();
            string lower = p.ToLowerInvariant();
            if (lower.StartsWith("stubbe", StringComparison.Ordinal) || lower.Contains("stump"))
            {
                result = "Stump";
            }
            else if (lower.Contains("rock") || lower.Contains("boulder"))
            {
                result = RockName(lower);
            }
            else
            {
                result = FromWords(p);
            }
        }

        if (RuleLog.Due("ReadableName.FromPrefab:51", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ReadableName.FromPrefab:51", RuleLog.StatusSeconds,
                $"ReadableName.FromPrefab: returns \"{result}\" - inputs (prefab={prefab})");
        }

        return result;
    }

    // "Iron rock" for a rock that names an ore, else "Rock".
    private static string RockName(string lower)
    {
        string name = "Rock";
        foreach (string ore in Ores)
        {
            if (name == "Rock" && lower.Contains(ore))
            {
                name = Upper(ore) + " rock";
            }
        }

        if (RuleLog.Due("ReadableName.RockName:71", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ReadableName.RockName:71", RuleLog.StatusSeconds,
                $"ReadableName.RockName: returns \"{name}\" - inputs (lower={lower})");
        }

        return name;
    }

    // The words of the prefab name: the leading ones ("old") first, then the rest; a log is not a tree, a species
    // without a tree / log / bush word gets "tree".
    private static string FromWords(string p)
    {
        List<string> words = Split(p);
        string result = p;
        if (words.Count > 0)
        {
            var lead = new List<string>();
            var rest = new List<string>();
            foreach (string w in words)
            {
                (Array.IndexOf(Leads, w) >= 0 ? lead : rest).Add(w);
            }

            // "FirTree_oldLog": "old" in front, then "fir tree log" -> "fir log" (a log is not a tree)
            if (rest.Contains("log") && rest.Contains("tree") && rest.Count > 2)
            {
                rest.Remove("tree");
            }

            bool named = rest.Contains("tree") || rest.Contains("log") || rest.Contains("bush") ||
                         rest.Contains("shrub");
            string first = rest.Count > 0 ? rest[0] : "";
            bool plant = first == "bush" || first == "shrub";
            if (!named && !plant && Array.IndexOf(Species, first) >= 0)
            {
                rest.Add("tree");
            }

            lead.AddRange(rest);
            result = Upper(string.Join(" ", lead.ToArray()));
        }

        if (RuleLog.Due("ReadableName.FromWords:110", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ReadableName.FromWords:110", RuleLog.StatusSeconds,
                $"ReadableName.FromWords: returns \"{result}\" - inputs (p={p})");
        }

        return result;
    }

    private static List<string> Split(string p)
    {
        if (RuleLog.Due("ReadableName.Split", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ReadableName.Split", RuleLog.StatusSeconds, $"ReadableName.Split(p={p})");
        }

        var words = new List<string>();
        var cur = new StringBuilder();
        for (int i = 0; i < p.Length; i++)
        {
            char ch = p[i];
            bool sep = ch == '_' || ch == ' ' || ch == '-' || char.IsDigit(ch);
            bool capital = char.IsUpper(ch) && cur.Length > 0 && !char.IsUpper(cur[cur.Length - 1]);
            if (sep || capital)
            {
                if (cur.Length > 0)
                {
                    words.Add(cur.ToString().ToLowerInvariant());
                    cur.Length = 0;
                }

                if (sep)
                {
                    continue;
                }
            }

            cur.Append(ch);
        }

        if (cur.Length > 0)
        {
            words.Add(cur.ToString().ToLowerInvariant());
        }

        List<string> splitResult = words;
        if (RuleLog.Due("ReadableName.Split:156", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ReadableName.Split:156", RuleLog.StatusSeconds, $"ReadableName.Split: returns {splitResult}");
        }

        return splitResult;
    }

    private static string Upper(string s)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ReadableName.Upper", RuleLog.StatusSeconds, $"ReadableName.Upper(s={s})");
        }

        string upperResult = s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ReadableName.Upper:174", RuleLog.StatusSeconds, $"ReadableName.Upper: returns {upperResult}");
        }

        return upperResult;
    }
}
