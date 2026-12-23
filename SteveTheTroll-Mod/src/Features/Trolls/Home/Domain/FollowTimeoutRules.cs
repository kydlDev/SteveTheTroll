// FollowTimeoutRules.cs - D-239 (user 2026-12-11): a follow order lasts FollowSeconds unless the player gives ...

using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Home.Domain;

/// <summary>
///     D-239 (user 2026-12-11): a follow order lasts FollowSeconds unless the player gives the troll another command -
///     players teleport trolls to themselves and forget the follow. Game-free rule.
/// </summary>
internal static class FollowTimeoutRules
{
    /// <summary>
    ///     True when the follow order is older than the timeout. `timeout` 0 or less = the timeout is off. Expected
    ///     outcome: false for a fresh order, true once age reaches the timeout.
    /// </summary>
    internal static bool Expired(float ageSeconds, float timeout)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"FollowTimeoutRules.Expired(ageSeconds={ageSeconds}, timeout={timeout})");
        }

        bool expired = timeout > 0f && ageSeconds >= timeout;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"FollowTimeoutRules.Expired: returns {expired}");
        }

        return expired;
    }
}
