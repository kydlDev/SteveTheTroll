using System;
using System.Collections.Generic;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Domain;

namespace SteveTheTroll.Features.Trolls.Recovery.Domain;

// Size split of StuckRules (PROJECT_RULES 7): the members of StuckRules.cs that did not fit the 500-line limit, unchanged.
internal static partial class StuckRules
{

    /// The side a leg goes: the preferred one when it has at least GoodLegMetres (or at least MinLegMetres and no less
    /// than the other side), else the other side when it has MinLegMetres, else the preferred side with 0 m (nothing to
    /// walk).
    internal static Side ChooseSide(Side preferred, float preferredMetres, float otherMetres, out float metres)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"StuckRules.ChooseSide(preferred={preferred}, preferredMetres={preferredMetres}, " +
                $"otherMetres={otherMetres})");
        }

        if (preferredMetres >= GoodLegMetres || (preferredMetres >= MinLegMetres && preferredMetres >= otherMetres))
        {
            metres = preferredMetres;
            {
                Side chooseSide = preferred;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"StuckRules.ChooseSide: returns {chooseSide} (line 467)");
                }

                return chooseSide;
            }
        }

        if (otherMetres >= MinLegMetres)
        {
            metres = otherMetres;
            {
                Side opposite = Opposite(preferred);
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"StuckRules.ChooseSide: returns {opposite} (line 481)");
                }

                return opposite;
            }
        }

        metres = 0f;
        {
            Side chooseSideResult = preferred;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"StuckRules.ChooseSide: returns {chooseSideResult} (line 493)");
            }

            return chooseSideResult;
        }
    }


    /// A detour leg is over: nothing to walk, walked far enough, took too long, or stalled (moved less than
    /// LegStallMetres for LegStallSeconds).
    internal static bool LegDone(float walked, float planned, float legSeconds, float stalledSeconds)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"StuckRules.LegDone(walked={walked}, planned={planned}, legSeconds={legSeconds}, " +
                $"stalledSeconds={stalledSeconds})");
        }

        return planned < MinLegMetres || walked >= planned - 0.5f || legSeconds >= LegSeconds(planned) ||
               stalledSeconds >= LegStallSeconds;
    }


    /// Spec 4: two trolls blocked head on. `other` stands in front of me, close, and its facing (odx, odz) points
    /// against mine (mdx, mdz; unit vectors).
    internal static bool HeadOn(GroundPoint me, GroundPoint myFacing, GroundPoint other, GroundPoint otherFacing)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"StuckRules.HeadOn(me={me}, myFacing={myFacing}, other={other}, otherFacing={otherFacing})");
        }

        var goal = new GroundPoint(me.X + myFacing.X * 10f, me.Z + myFacing.Z * 10f);
        bool inFront = TargetRules.Blocked(me, goal, other, HeadOnAhead, HeadOnHalfWidth);
        {
            bool headOn = inFront && myFacing.X * otherFacing.X + myFacing.Z * otherFacing.Z <= HeadOnOpposed;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"StuckRules.HeadOn: returns {headOn} (line 531)");
            }

            return headOn;
        }
    }


    /// Spec 4: the head-on turn is over once the two are this far apart.
    internal static bool HeadOnClear(float separation)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"StuckRules.HeadOnClear(separation={separation})");
        }

        {
            bool headOnClear = separation >= HeadOnClearMetres;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"StuckRules.HeadOnClear: returns {headOnClear} (line 550)");
            }

            return headOnClear;
        }
    }
}
