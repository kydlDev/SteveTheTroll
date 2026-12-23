// LedgerRules.Split1.cs - Size split of LedgerRules (PROJECT_RULES 7): the members of LedgerRules.cs that did ...

using System.Globalization;
using System.Text.RegularExpressions;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Registry.Domain;

// Size split of LedgerRules (PROJECT_RULES 7): the members of LedgerRules.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class LedgerRules
{
    private static string Num(float v, string format)
    {
        if (RuleLog.Due("LedgerRules.Num", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Num", RuleLog.StatusSeconds, $"LedgerRules.Num(v={v}, format={format})");
        }

        string toString = v.ToString(format, CultureInfo.InvariantCulture);
        if (RuleLog.Due("LedgerRules.Num:494", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Num:494", RuleLog.StatusSeconds, $"LedgerRules.Num: returns {toString}");
        }

        return toString;
    }


    private static string Bool(bool b)
    {
        if (RuleLog.Due("LedgerRules.Bool", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Bool", RuleLog.StatusSeconds, $"LedgerRules.Bool(b={b})");
        }

        string boolResult = b ? "true" : "false";
        if (RuleLog.Due("LedgerRules.Bool:512", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Bool:512", RuleLog.StatusSeconds, $"LedgerRules.Bool: returns {boolResult}");
        }

        return boolResult;
    }


    private static long Long(string s, string key)
    {
        if (RuleLog.Due("LedgerRules.Long", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Long", RuleLog.StatusSeconds, $"LedgerRules.Long(s={s}, key={key})");
        }

        Match m = Regex.Match(s, "\"" + key + "\":\\s*(-?\\d+)", RegexOptions.None, RegexTimeout);
        long v;
        long longResult =
            m.Success && long.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)
                ? v
                : 0L;
        if (RuleLog.Due("LedgerRules.Long:535", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Long:535", RuleLog.StatusSeconds, $"LedgerRules.Long: returns {longResult}");
        }

        return longResult;
    }


    private static float Flt(string s, string key)
    {
        if (RuleLog.Due("LedgerRules.Flt", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Flt", RuleLog.StatusSeconds, $"LedgerRules.Flt(s={s}, key={key})");
        }

        Match m = Regex.Match(s, "\"" + key + "\":\\s*(-?[0-9.]+)", RegexOptions.None, RegexTimeout);
        float v;
        float flt =
            m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)
                ? v
                : 0f;
        if (RuleLog.Due("LedgerRules.Flt:558", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Flt:558", RuleLog.StatusSeconds, $"LedgerRules.Flt: returns {flt}");
        }

        return flt;
    }


    private static bool Flag(string s, string key)
    {
        if (RuleLog.Due("LedgerRules.Flag", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Flag", RuleLog.StatusSeconds, $"LedgerRules.Flag(s={s}, key={key})");
        }

        bool isMatch = Regex.IsMatch(s, "\"" + key + "\":\\s*true", RegexOptions.None, RegexTimeout);
        if (RuleLog.Due("LedgerRules.Flag:576", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Flag:576", RuleLog.StatusSeconds, $"LedgerRules.Flag: returns {isMatch}");
        }

        return isMatch;
    }


    private static string Str(string s, string key)
    {
        if (RuleLog.Due("LedgerRules.Str", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Str", RuleLog.StatusSeconds, $"LedgerRules.Str(s={s}, key={key})");
        }

        Match m = Regex.Match(s, "\"" + key + "\":\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.None, RegexTimeout);
        string str = m.Success ? m.Groups[1].Value : "";
        if (RuleLog.Due("LedgerRules.Str:595", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Str:595", RuleLog.StatusSeconds, $"LedgerRules.Str: returns {str}");
        }

        return str;
    }


    private static string Esc(string s)
    {
        if (RuleLog.Due("LedgerRules.Esc", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Esc", RuleLog.StatusSeconds, $"LedgerRules.Esc(s={s})");
        }

        string esc = (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ")
            .Replace("\r", " ");
        if (RuleLog.Due("LedgerRules.Esc:614", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Esc:614", RuleLog.StatusSeconds, $"LedgerRules.Esc: returns {esc}");
        }

        return esc;
    }


    private static string Unesc(string s)
    {
        if (RuleLog.Due("LedgerRules.Unesc", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Unesc", RuleLog.StatusSeconds, $"LedgerRules.Unesc(s={s})");
        }

        string unesc = (s ?? "").Replace("\\\"", "\"").Replace("\\\\", "\\");
        if (RuleLog.Due("LedgerRules.Unesc:632", RuleLog.StatusSeconds))
        {
            RuleLog.Every("LedgerRules.Unesc:632", RuleLog.StatusSeconds, $"LedgerRules.Unesc: returns {unesc}");
        }

        return unesc;
    }
}
