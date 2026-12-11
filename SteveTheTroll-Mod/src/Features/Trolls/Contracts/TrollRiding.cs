using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Contracts;

/// <summary>
///     T-213: the trolls feature does not know the riding feature; riding sets this hook so orders and guard duty leave
///     a ridden troll alone (the rider steers it).
/// </summary>
internal static class TrollRiding
{
    internal static Func<Character, bool> Ridden { get; set; }

    /// Expected outcome: true while a player rides this troll.
    internal static bool Is(Character c)
    {
        if (RuleLog.Due("TrollRiding.Is", 2d))
        {
            RuleLog.Every("TrollRiding.Is", 2d, $"TrollRiding.Is(c={c})");
        }

        {
            bool result = c != null && Ridden != null && Ridden(c);
            if (RuleLog.Due("TrollRiding.Is:15", 2d))
            {
                RuleLog.Every("TrollRiding.Is:15", 2d, $"TrollRiding.Is: returns {result} (line 15)");
            }

            return result;
        }
    }
}
