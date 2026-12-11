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
        if (RuleLog.Due("ReadableName.FromPrefab", 2d))
        {
            RuleLog.Every("ReadableName.FromPrefab", 2d, $"ReadableName.FromPrefab(prefab={prefab})");
        }

        if (string.IsNullOrEmpty(prefab))
        {
            {
                if (RuleLog.Due("ReadableName.FromPrefab:23", 2d))
                {
                    RuleLog.Every("ReadableName.FromPrefab:23", 2d,
                        $"ReadableName.FromPrefab: returns \"\" (line 38) - inputs (prefab={prefab})");
                }

                return "";
            }
        }

        string p = prefab.Replace("(Clone)", "").Trim();
        string lower = p.ToLowerInvariant();
        if (lower.StartsWith("stubbe") || lower.Contains("stump"))
        {
            {
                if (RuleLog.Due("ReadableName.FromPrefab:30", 2d))
                {
                    RuleLog.Every("ReadableName.FromPrefab:30", 2d,
                        $"ReadableName.FromPrefab: returns \"Stump\" (line 53) - inputs (prefab={prefab})");
                }

                return "Stump";
            }
        }

        if (lower.Contains("rock") || lower.Contains("boulder"))
        {
            foreach (string ore in Ores)
            {
                if (lower.Contains(ore))
                {
                    {
                        string fromPrefab = Upper(ore) + " rock";
                        if (RuleLog.Due("ReadableName.FromPrefab:39", 2d))
                        {
                            RuleLog.Every("ReadableName.FromPrefab:39", 2d,
                                $"ReadableName.FromPrefab: returns {fromPrefab} (line 71)");
                        }

                        return fromPrefab;
                    }
                }
            }

            {
                if (RuleLog.Due("ReadableName.FromPrefab:43", 2d))
                {
                    RuleLog.Every("ReadableName.FromPrefab:43", 2d,
                        $"ReadableName.FromPrefab: returns \"Rock\" (line 83) - inputs (prefab={prefab})");
                }

                return "Rock";
            }
        }

        List<string> words = Split(p);
        if (words.Count == 0)
        {
            {
                string fromPrefabResult = p;
                if (RuleLog.Due("ReadableName.FromPrefab:49", 2d))
                {
                    RuleLog.Every("ReadableName.FromPrefab:49", 2d,
                        $"ReadableName.FromPrefab: returns {fromPrefabResult} (line 98)");
                }

                return fromPrefabResult;
            }
        }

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

        bool named = rest.Contains("tree") || rest.Contains("log") || rest.Contains("bush") || rest.Contains("shrub");
        if (!named && rest.Count > 0 && Array.IndexOf(Species, rest[0]) >= 0 && rest[0] != "bush" && rest[0] != "shrub")
        {
            rest.Add("tree");
        }

        lead.AddRange(rest);
        {
            string upper = Upper(string.Join(" ", lead.ToArray()));
            if (RuleLog.Due("ReadableName.FromPrefab:72", 2d))
            {
                RuleLog.Every("ReadableName.FromPrefab:72", 2d,
                    $"ReadableName.FromPrefab: returns {upper} (line 130)");
            }

            return upper;
        }
    }

    private static List<string> Split(string p)
    {
        if (RuleLog.Due("ReadableName.Split", 2d))
        {
            RuleLog.Every("ReadableName.Split", 2d, $"ReadableName.Split(p={p})");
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

        {
            List<string> splitResult = words;
            if (RuleLog.Due("ReadableName.Split:107", 2d))
            {
                RuleLog.Every("ReadableName.Split:177", 2d, $"ReadableName.Split: returns {splitResult} (line 177)");
            }

            return splitResult;
        }
    }

    private static string Upper(string s)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ReadableName.Upper", 2d, $"ReadableName.Upper(s={s})");
        }

        {
            string upperResult = s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ReadableName.Upper:187", 2d, $"ReadableName.Upper: returns {upperResult} (line 187)");
            }

            return upperResult;
        }
    }
}
