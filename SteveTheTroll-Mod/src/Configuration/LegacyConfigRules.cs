// LegacyConfigRules.cs - Game-free reader of the player's .cfg text (the lines captured before the first Bind): ...


namespace SteveTheTroll.Configuration;

/// <summary>
///     Game-free reader of the player's .cfg text (the lines captured before the first Bind): finds the value an entry
///     had under an older section / key, so a moved or renamed switch keeps what the player chose.
/// </summary>
internal static class LegacyConfigRules
{
    private const int PairLength = 2;

    /// The bool the player had in the first of the given (section, key, section, key, ...) pairs that holds one;
    /// `fallback` when none does. Expected outcome: "[General]\nEnable mod = false" with ("General", "Enable mod")
    /// gives false; an unknown entry or a non-bool value gives the fallback.
    internal static bool OldBool(string[] lines, bool fallback, params string[] sectionAndKey)
    {
        if (RuleLog.Due("LegacyConfigRules.OldBool", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LegacyConfigRules.OldBool", RuleLog.StatusSeconds,
                $"LegacyConfigRules.OldBool(lines={lines?.Length}, fallback={fallback}, " +
                $"pairs={sectionAndKey?.Length})");
        }

        bool found = false;
        bool value = fallback;
        for (int i = 0;
             lines != null && sectionAndKey != null && !found && i
             + 1 < sectionAndKey.Length;
             i += PairLength)
        {
            found = TryValue(lines, sectionAndKey[i], sectionAndKey[i + 1], out value);
        }

        bool result = found ? value : fallback;
        if (RuleLog.Due("LegacyConfigRules.OldBool:36", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LegacyConfigRules.OldBool:36", RuleLog.StatusSeconds,
                $"LegacyConfigRules.OldBool: returns {result} - found {found}");
        }

        return result;
    }

    /// One "Key = value" line of the given [Section] that holds a bool. Expected outcome: false for a missing section,
    /// key or a value that is not true / false.
    internal static bool TryValue(string[] lines, string section, string key, out bool value)
    {
        string current = "";
        bool found = false;
        value = false;
        for (int i = 0; !found && i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length > 2 && line[0] == '[' && line[line.Length - 1] == ']')
            {
                current = line.Substring(1, line.Length - PairLength).Trim();
            }
            else if (current == section)
            {
                found = TryEntry(line, key, out value);
            }
            else
            {
                // nothing else to do for this case
            }
        }

        if (RuleLog.Due("LegacyConfigRules.TryValue:65", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LegacyConfigRules.TryValue:65", RuleLog.StatusSeconds,
                $"LegacyConfigRules.TryValue(section={section}, key={key}): returns {found} - value {value}");
        }

        return found;
    }

    private static bool TryEntry(string line, string key, out bool value)
    {
        value = false;
        int eq = line.IndexOf('=');
        bool isEntry = eq > 0 && line[0] != '#' && line.Substring(0, eq).Trim() == key;
        bool parsed = isEntry && bool.TryParse(line.Substring(eq + 1).Trim(), out value);
        if (RuleLog.Due("LegacyConfigRules.TryEntry:80", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LegacyConfigRules.TryEntry:80", RuleLog.StatusSeconds,
                $"LegacyConfigRules.TryEntry(key={key}): returns {parsed} - entry {isEntry}");
        }

        return parsed;
    }
}
