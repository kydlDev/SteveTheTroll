// SkyRules.cs - 2026-12-12 (user): trolls hit flying enemies. Game-free decisions of TrollSkyAttack: ...

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Combat.Domain;

/// <summary>
///     2026-12-12 (user): trolls hit flying enemies. Game-free decisions of TrollSkyAttack: what counts as flying,
///     which attack the troll uses and whether a club swing reaches.
/// </summary>
internal static class SkyRules
{
    /// <summary>
    ///     A creature is airborne when it flies or hovers at least `minHeight` metres above the ground. Expected
    ///     outcome: false for a creature on the ground.
    /// </summary>
    internal static bool IsAirborne(bool flies, float heightAboveGround, float minHeight)
    {
        bool airborne = flies ? heightAboveGround >= 1f : heightAboveGround >= minHeight;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SkyRules.IsAirborne", RuleLog.StatusSeconds,
                $"SkyRules.IsAirborne: returns {airborne} - flies {flies}, height {heightAboveGround}, " +
                $"min {minHeight}");
        }

        return airborne;
    }

    /// <summary>
    ///     What the troll does: a troll without a club (`club` false) throws from `throwRange` metres (flat) away; one
    ///     with a club walks until it is within `clubReach` metres (flat) and swings. Expected outcome: Attack when the
    ///     troll is where it needs to be, otherwise Approach.
    /// </summary>
    internal static Plan Decide(bool club, float flat, float throwRange, float clubReach)
    {
        bool inPlace = club ? flat <= clubReach : flat <= throwRange;
        Plan plan = inPlace ? Plan.Attack : Plan.Approach;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SkyRules.Decide", RuleLog.StatusSeconds,
                $"SkyRules.Decide: returns {plan} - club {club}, flat {flat}, throw {throwRange}, club " +
                $"reach {clubReach}");
        }

        return plan;
    }

    /// <summary>
    ///     Does the club reach? The target is within `reach` metres flat and its centre at most `maxHeight` metres
    ///     above the troll's feet. Expected outcome: false when the target is too high or too far.
    /// </summary>
    internal static bool ClubReaches(float flat, float heightAboveFeet, float reach, float maxHeight)
    {
        bool reaches = flat <= reach + 1.5f && heightAboveFeet <= maxHeight;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SkyRules.ClubReaches", RuleLog.StatusSeconds,
                $"SkyRules.ClubReaches: returns {reaches} - flat {flat}, height {heightAboveFeet}, reach {reach}, " +
                $"max {maxHeight}");
        }

        return reaches;
    }

    /// <summary>
    ///     Flight time of the thrown stone: distance / 20 m per second, between half a second and two seconds. Expected
    ///     outcome: 0.5 for a distance of 0.
    /// </summary>
    internal static float FlightSeconds(float distance)
    {
        float seconds = Math.Max(0.5f, Math.Min(2f, distance / 20f));
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SkyRules.FlightSeconds", RuleLog.StatusSeconds,
                $"SkyRules.FlightSeconds: returns {seconds} - distance {distance}");
        }

        return seconds;
    }

    /// <summary>The attack of a troll against an airborne target.</summary>
    internal enum Plan
    {
        /// <summary>Not airborne: the normal fight.</summary>
        None,

        /// <summary>Too far: walk closer.</summary>
        Approach,

        /// <summary>In range: throw the stone / swing the club.</summary>
        Attack
    }
}
