using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Registry.Domain;

// Size split of LedgerRules (PROJECT_RULES 7): the members of LedgerRules.cs that did not fit the 500-line limit, unchanged.
internal static partial class LedgerRules
{

    private static string Num(float v, string format)
    {
        if (RuleLog.Due("LedgerRules.Num", 2d))
        {
            RuleLog.Every("LedgerRules.Num", 2d, $"LedgerRules.Num(v={v}, format={format})");
        }

        {
            string toString = v.ToString(format, CultureInfo.InvariantCulture);
            if (RuleLog.Due("LedgerRules.Num:494", 2d))
            {
                RuleLog.Every("LedgerRules.Num:494", 2d, $"LedgerRules.Num: returns {toString} (line 494)");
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
            if (RuleLog.Due("LedgerRules.Bool:512", 2d))
            {
                RuleLog.Every("LedgerRules.Bool:512", 2d, $"LedgerRules.Bool: returns {boolResult} (line 512)");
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
            if (RuleLog.Due("LedgerRules.Long:535", 2d))
            {
                RuleLog.Every("LedgerRules.Long:535", 2d, $"LedgerRules.Long: returns {longResult} (line 535)");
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
            if (RuleLog.Due("LedgerRules.Flt:558", 2d))
            {
                RuleLog.Every("LedgerRules.Flt:558", 2d, $"LedgerRules.Flt: returns {flt} (line 558)");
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
            if (RuleLog.Due("LedgerRules.Flag:576", 2d))
            {
                RuleLog.Every("LedgerRules.Flag:576", 2d, $"LedgerRules.Flag: returns {isMatch} (line 576)");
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
            if (RuleLog.Due("LedgerRules.Str:595", 2d))
            {
                RuleLog.Every("LedgerRules.Str:595", 2d, $"LedgerRules.Str: returns {str} (line 595)");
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
            if (RuleLog.Due("LedgerRules.Esc:614", 2d))
            {
                RuleLog.Every("LedgerRules.Esc:614", 2d, $"LedgerRules.Esc: returns {esc} (line 614)");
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
            if (RuleLog.Due("LedgerRules.Unesc:632", 2d))
            {
                RuleLog.Every("LedgerRules.Unesc:632", 2d, $"LedgerRules.Unesc: returns {unesc} (line 632)");
            }

            return unesc;
        }
    }
}
