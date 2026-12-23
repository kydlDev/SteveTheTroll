// FrozenTravel.cs - Whether a troll should be on its way now

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using KydlCore.Features.Diagnostics.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

/// <summary>Whether a troll should be on its way now.</summary>
internal static class FrozenTravel
{
    /// The troll should be on its way somewhere: walking back to a hub, going home with a full backpack or travelling
    /// to its spot. Expected outcome: true while it is.
    internal static bool IsTravelling(Character c)
    {
        TrollFarmer f = c.GetComponent<TrollFarmer>();
        bool farmWalk = f != null && (f.Travelling || f.GoingHome);
        bool travelling = TrollFrozenWatch.TestForceTravelling || farmWalk || c.GetComponent<TrollReturn>() != null;
        TrollRecovery rec = c.GetComponent<TrollRecovery>();
        if (travelling && !TrollFrozenWatch.TestForceTravelling && rec != null && rec.Recovering)
        {
            // 2026-11-09 (agent24-y5): blocked by a wall and climbing the recovery ladder (detours, ledge walk) is not
            // a freeze; rebuilding the troll threw the ladder away every 30 s
            if (RuleLog.IsOn())
            {
                ModLog.Every("FrozenTravel.recovering." + c.GetInstanceID(), TrollFrozenWatch.StatusPause,
                    "FrozenTravel: " + TrollTaming.Tag(c) +
                    " is working through a recovery cycle - not counted as frozen");
            }

            travelling = false;
        }

        // T-214 B1: standing still because the player looks at it (TrollHold), fighting or staggering is not a freeze
        bool expectsMovement =
            FrozenRules.ExpectsMovement(travelling, TrollHold.IsHolding(c), c.InAttack(), c.IsStaggering());
        return RuleLog.Decision("Watch.IsTravelling:405", expectsMovement);
    }
}
