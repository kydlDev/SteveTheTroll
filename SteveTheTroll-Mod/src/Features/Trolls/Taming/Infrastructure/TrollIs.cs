// TrollIs.cs - The questions asked about a creature all over the mod: a living tamed troll, mine, is its object ours

using KydlCore.Common;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Taming.Infrastructure;

/// <summary>The questions asked about a creature all over the mod.</summary>
internal static class TrollIs
{
    /// Alive, tamed and a troll.
    internal static bool Tamed(Character c)
    {
        bool tamed = c != null && !c.IsDead() && c.IsTamed() && TrollTaming.IsTroll(c);
        if (RuleLog.Due("TrollIs.Tamed", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollIs.Tamed", RuleLog.StatusSeconds, $"TrollIs.Tamed: returns {tamed} for {c}");
        }

        return tamed;
    }

    /// Alive, tamed, a troll, and tamed by that player.
    internal static bool TamedBy(Character c, long player)
    {
        bool own = Tamed(c) && TrollTaming.Owner(c) == player;
        if (RuleLog.Due("TrollIs.TamedBy", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollIs.TamedBy", RuleLog.StatusSeconds, $"TrollIs.TamedBy: returns {own} for {c}");
        }

        return own;
    }

    /// This game decides about the object (its network data is valid and owned here).
    internal static bool Ours(ZNetView view)
    {
        bool ours = view != null && view.IsValid() && view.IsOwner();
        if (RuleLog.Due("TrollIs.Ours", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollIs.Ours", RuleLog.StatusSeconds, $"TrollIs.Ours: returns {ours} for {view}");
        }

        return ours;
    }
}
