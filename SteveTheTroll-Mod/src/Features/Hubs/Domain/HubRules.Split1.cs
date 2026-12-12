using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Hubs.Domain;

// Size split of HubRules (PROJECT_RULES 7): the members of HubRules.cs that did not fit the 500-line limit, unchanged.
internal static partial class HubRules
{

    /// D-173 (P7): a troll STARTS walking back when ShouldReturn says so and nothing else has it: no follow order, not
    /// arriving at its tamer, the owner wears the slippers, not fighting / raging, not on its way to unload (the old
    /// checks of TrollReturn.Check, in their order). Expected outcome: true = start now.
    internal static bool ShouldStartReturn(bool hasHub, float distance, bool followOrder, bool arriving,
        bool ownerWears, bool fighting, bool unloading)
    {
        if (!ShouldReturn(hasHub, distance, false))
        {
            return false;
        }

        return !followOrder && !arriving && ownerWears && !fighting && !unloading;
    }


    /// D-162: what a walking-back troll does this step. A new follow order ends the job (Cancel); a fight - the troll
    /// or the player (in range) under attack - gives the control to the combat / rage code (Yield, the job stays);
    /// inside FarmLeash it is Done (it farms again); else Walk.
    internal static ReturnStep ReturnNext(bool followOrder, bool underAttack, float distance)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"HubRules.ReturnNext(followOrder={followOrder}, underAttack={underAttack}, distance={distance})");
        }

        if (followOrder)
        {
            {
                ReturnStep cancel = ReturnStep.Cancel;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"HubRules.ReturnNext: returns {cancel} (line 226)");
                }

                return cancel;
            }
        }

        if (underAttack)
        {
            {
                ReturnStep yield = ReturnStep.Yield;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"HubRules.ReturnNext: returns {yield} (line 231)");
                }

                return yield;
            }
        }

        if (distance >= 0f && distance <= FarmLeash)
        {
            {
                ReturnStep done = ReturnStep.Done;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"HubRules.ReturnNext: returns {done} (line 236)");
                }

                return done;
            }
        }

        {
            ReturnStep returnNext = ReturnStep.Walk;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"HubRules.ReturnNext: returns {returnNext} (line 239)");
            }

            return returnNext;
        }
    }


    internal static bool FarmAllowed(bool hasHub, float spotToHub)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"HubRules.FarmAllowed(hasHub={hasHub}, spotToHub={spotToHub})");
        }

        {
            bool farmAllowed = !hasHub || (spotToHub >= 0f && spotToHub <= FarmLeash);
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"HubRules.FarmAllowed: returns {farmAllowed} (line 245)");
            }

            return farmAllowed;
        }
    }


    internal enum Verdict
    {
        Ok,
        TooMany,
        TooClose
    }


    internal enum ReturnStep
    {
        Walk,
        Yield,
        Done,
        Cancel
    }
}
