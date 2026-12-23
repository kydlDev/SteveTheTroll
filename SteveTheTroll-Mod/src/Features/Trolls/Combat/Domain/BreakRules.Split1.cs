// BreakRules.Split1.cs - Size split of BreakRules (PROJECT_RULES 7): the members of BreakRules.cs that did not ...

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Combat.Domain;

// Size split of BreakRules (PROJECT_RULES 7): the members of BreakRules.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class BreakRules
{
    /// D-129: the movement factor on the vanilla speeds - `wadeFactor` while wading ("3x faster than normal walking
    /// speed"), else the tamed factor (D-111). Expected outcome: wadeFactor or tamedFactor.
    internal static float MoveFactor(bool wading, float tamedFactor, float wadeFactor)
    {
        if (RuleLog.Due("BreakRules.MoveFactor", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.MoveFactor", RuleLog.StatusSeconds,
                $"BreakRules.MoveFactor(wading={wading}, tamedFactor={tamedFactor}, wadeFactor={wadeFactor})");
        }

        float moveFactor = wading ? wadeFactor : tamedFactor;
        if (RuleLog.Due("BreakRules.MoveFactor:209", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.MoveFactor:209", RuleLog.StatusSeconds,
                $"BreakRules.MoveFactor: returns {moveFactor}");
        }

        return moveFactor;
    }


    /// D-122 (user: "up to 300% of base run speed while swimming; when following a slower player keep up with the
    /// player's speed") + D-130 (user 2026-10-29: "a minimum speed advantage" over the followed player): the swim speed
    /// of a tamed troll. Not following: baseRun x maxFactor. Following: the player's speed (at least the vanilla swim
    /// speed) + `advantage`, rising towards the full speed when the troll is 3 - 8 m behind (`distance`); never above
    /// baseRun x maxFactor. With distance 0 and advantage 0 this is the D-122 rule. Expected outcome: a speed in m/s.
    internal static float SwimSpeed(float baseSwim, float baseRun, float maxFactor, bool following, float playerSpeed,
                float distance, float advantage)
    {
        float max = baseRun * maxFactor;
        if (max < baseSwim)
        {
            max = baseSwim;
        }

        if (!following)
        {
            return max;
        }

        float pace = (playerSpeed > baseSwim ? playerSpeed : baseSwim) + (advantage > 0f ? advantage : 0f);
        float t = (distance - 3f) / 5f;
        t = Math.Max(0f, Math.Min(1f, t));
        float s = pace + (max - pace) * t;
        return s < max ? s : max;
    }

    /// The D-122 rule alone: right behind the player, without an advantage.
    internal static float SwimSpeed(float baseSwim, float baseRun, float maxFactor, bool following, float playerSpeed)
    {
                return RuleLog.Decision("BreakRules.SwimSpeed.Alone",
            SwimSpeed(baseSwim, baseRun, maxFactor, following, playerSpeed, 0f, 0f));
    }
}
