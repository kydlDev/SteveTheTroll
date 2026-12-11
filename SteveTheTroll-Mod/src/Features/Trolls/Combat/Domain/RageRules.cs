using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Combat.Domain;

/// <summary>D-171 (P5): the game-free decisions of TrollRage (D-082 / D-084).</summary>
internal static class RageRules
{
    /// The weapon part of the rage reach (m), on top of both body radii.
    internal const float WeaponReach = 2.5f;

    /// A troll goes into rage when its owner is hit and it stands within `rageRange` (0 = rage off). Expected outcome:
    /// false for rage off.
    internal static bool Enrages(float distance, float rageRange)
    {
        if (RuleLog.Due("RageRules.Enrages", 2d))
        {
            RuleLog.Every("RageRules.Enrages", 2d, $"RageRules.Enrages(distance={distance}, rageRange={rageRange})");
        }

        {
            bool enrages = rageRange > 0f && distance <= rageRange;
            if (RuleLog.Due("RageRules.Enrages:14", 2d))
            {
                RuleLog.Every("RageRules.Enrages:14", 2d, $"RageRules.Enrages: returns {enrages} (line 14)");
            }

            return enrages;
        }
    }

    /// The rage is over: the troll is gone / dead, the owner was never hit, or the last hit is older than the calm
    /// time.
    internal static bool CalmsDown(bool alive, bool ownerWasHit, float sinceHit, float calmSeconds)
    {
        if (RuleLog.Due("RageRules.CalmsDown", 2d))
        {
            RuleLog.Every("RageRules.CalmsDown", 2d,
                $"RageRules.CalmsDown(alive={alive}, ownerWasHit={ownerWasHit}, sinceHit={sinceHit}, " +
                $"calmSeconds={calmSeconds})");
        }

        {
            bool calmsDown = !alive || !ownerWasHit || sinceHit > calmSeconds;
            if (RuleLog.Due("RageRules.CalmsDown:21", 2d))
            {
                RuleLog.Every("RageRules.CalmsDown:21", 2d, $"RageRules.CalmsDown: returns {calmsDown} (line 21)");
            }

            return calmsDown;
        }
    }

    /// D-084 (TEST-036: a wild troll's centre stays 5-9 m away): reach = both body radii + the weapon.
    internal static float Reach(float myRadius, float otherRadius)
    {
        if (RuleLog.Due("RageRules.Reach", 2d))
        {
            RuleLog.Every("RageRules.Reach", 2d, $"RageRules.Reach(myRadius={myRadius}, otherRadius={otherRadius})");
        }

        {
            float reachResult = myRadius + otherRadius + WeaponReach;
            if (RuleLog.Due("RageRules.Reach:28", 2d))
            {
                RuleLog.Every("RageRules.Reach:28", 2d, $"RageRules.Reach: returns {reachResult} (line 28)");
            }

            return reachResult;
        }
    }
}
