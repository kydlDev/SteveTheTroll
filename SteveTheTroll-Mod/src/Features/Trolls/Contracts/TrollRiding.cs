// TrollRiding.cs - T-213: the trolls feature does not know the riding feature; riding sets this hook so ...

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
        if (RuleLog.Due("TrollRiding.Is", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRiding.Is", RuleLog.StatusSeconds, $"TrollRiding.Is(c={c})");
        }

        bool result = c != null && Ridden != null && Ridden(c);
        if (RuleLog.Due("TrollRiding.Is:15", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRiding.Is:15", RuleLog.StatusSeconds, $"TrollRiding.Is: returns {result}");
        }

        return result;
    }
}
