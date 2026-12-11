using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Combat.Domain;

/// <summary>
///     D-171 (P5): the game-free decisions of TrollGuard (D-065 / D-078 / D-081): which creature that goes for the
///     owner a troll takes on, and which one of those it fights. Squared flat distances in m^2 (the caller has them
///     already, no square roots per creature).
/// </summary>
internal static class GuardRules
{
    /// D-237 (user: "trolls do not attack creatures that are right in front of them"): a hostile creature this close to
    /// a troll is taken on although it goes for nobody yet (it has not noticed the player, or it aims at another
    /// troll). Metres.
    internal const float CloseRange = 6f;

    /// A creature after the owner counts for this troll: the troll defends at all (slippers on or a raid), the troll is
    /// near its owner (D-078), the creature is within the guard range and the keep range of the troll (D-081), and
    /// within the defend range of the troll or of the owner.
    internal static bool Eligible(bool defends, bool ownerNear, float toTroll2, float toOwner2, float guard2,
        float keep2, float range2)
    {
        if (!defends || !ownerNear)
        {
            return defends && ownerNear;
        }

        if (toTroll2 > guard2 || toTroll2 > keep2)
        {
            return false;
        }

        return toTroll2 <= range2 || toOwner2 <= range2;
    }

    /// Does the troll take on a hostile creature that stands right in front of it? Only while the troll defends at all
    /// (slippers on or a raid) and is near its owner. Squared flat distance in m^2. Expected outcome: true when it
    /// defends, is near its owner and the creature is within CloseRange.
    internal static bool CloseEligible(bool defends, bool ownerNear, float toTroll2)
    {
        if (RuleLog.Due("GuardRules.CloseEligible", 2d))
        {
            RuleLog.Every("GuardRules.CloseEligible", 2d,
                $"GuardRules.CloseEligible(defends={defends}, ownerNear={ownerNear}, toTroll2={toTroll2})");
        }

        {
            bool returnedAtClose = defends && ownerNear && toTroll2 <= CloseRange * CloseRange;
            if (RuleLog.Due("GuardRules.CloseEligible:r", 2d))
            {
                RuleLog.Every("GuardRules.CloseEligible:r", 2d, $"GuardRules.CloseEligible: returns {returnedAtClose}");
            }

            return returnedAtClose;
        }
    }

    /// A forced target the troll cannot chase (it or the creature stands in the bed no-hit zone) is given up once that
    /// has lasted `limit` seconds, so the troll goes back to its farmer instead of being pinned to a creature it cannot
    /// hit. Expected outcome: true = release the target.
    internal static bool ReleaseStuckTarget(bool cannotChase, float stuckSeconds, float limitSeconds)
    {
        if (RuleLog.Due("GuardRules.ReleaseStuckTarget", 2d))
        {
            RuleLog.Every("GuardRules.ReleaseStuckTarget", 2d,
                $"GuardRules.ReleaseStuckTarget(cannotChase={cannotChase}, stuckSeconds={stuckSeconds}, " +
                $"limitSeconds={limitSeconds})");
        }

        {
            bool releaseStuckTarget = cannotChase && stuckSeconds >= limitSeconds;
            if (RuleLog.Due("GuardRules.ReleaseStuckTarget:36", 2d))
            {
                RuleLog.Every("GuardRules.ReleaseStuckTarget:36", 2d,
                    $"GuardRules.ReleaseStuckTarget: returns {releaseStuckTarget} (line 36)");
            }

            return releaseStuckTarget;
        }
    }

    /// The index of the nearest distance (-1 for none). Expected outcome: the smallest value's index, the first one on
    /// a tie.
    internal static int Nearest(IList<float> distances)
    {
        if (RuleLog.Due("GuardRules.Nearest", 2d))
        {
            RuleLog.Every("GuardRules.Nearest", 2d, $"GuardRules.Nearest(distances={distances})");
        }

        int best = -1;
        for (int i = 0; i < (distances != null ? distances.Count : 0); i++)
        {
            if (best < 0 || distances[i] < distances[best])
            {
                best = i;
            }
        }

        {
            int nearestResult = best;
            if (RuleLog.Due("GuardRules.Nearest:52", 2d))
            {
                RuleLog.Every("GuardRules.Nearest:52", 2d, $"GuardRules.Nearest: returns {nearestResult} (line 52)");
            }

            return nearestResult;
        }
    }
}
