using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Hubs.Domain;

/// <summary>
///     D-135 (user 2026-10-30): the pure rules of the Troll Hubs, unit-tested (HubRulesTests). Distances are flat metres.
///     Max 10 hubs per player; hubs at least 2000 m apart; a hub serves a 2000 m circle; inside a served circle tamed
///     trolls are 50 % faster than vanilla
///     (instead of 25 %). D-159 (user 2026-10-31): a troll auto-assigns to and goes to any hub within AutoReach (2000 m);
///     with no hub within FarRadius (2250 m)
///     it works at half speed; it does not go further than FarmLeash (1950 m) from its hub to farm (only following the
///     player, or the F6 teleport, takes it further).
/// </summary>
internal static class HubRules
{
    /// The no-spawn area around a hub (the workbench's PlayerBase area, user 2026-11-06): the configured metres, 0 = none, never negative, never above MaxNoSpawn. Expected outcome: 0 .. MaxNoSpawn.
    internal const float MaxNoSpawn = 150f;

    internal static float NoSpawnRadius(float configured)
    {
        if (RuleLog.Due("HubRules.NoSpawnRadius", 2d)) RuleLog.Every("HubRules.NoSpawnRadius", 2d, $"HubRules.NoSpawnRadius(configured={configured})");
        { var returnedAt23 = configured <= 0f || float.IsNaN(configured) ? 0f : configured > MaxNoSpawn ? MaxNoSpawn : configured; if (RuleLog.Due("HubRules.NoSpawnRadius:23", 2d)) RuleLog.Every("HubRules.NoSpawnRadius:23", 2d, $"HubRules.NoSpawnRadius: returns {returnedAt23} (line 23)"); return returnedAt23; }
    }

    /// D-214 (user 2026-11-10): the no-spawn area is measured from the hub's OUTER edge, so the sphere around its middle is the configured metres + the building's outer radius (HubData.OuterRadius).
    /// Expected outcome: 0 when the setting is 0 (off), else NoSpawnRadius(configured) + OuterRadius.
    internal static float NoSpawnSphereRadius(float configured)
    {
        if (RuleLog.Due("HubRules.NoSpawnSphereRadius", 2d)) RuleLog.Every("HubRules.NoSpawnSphereRadius", 2d, $"HubRules.NoSpawnSphereRadius(configured={configured})");
        float r = NoSpawnRadius(configured);
        { var returnedAt32 = r <= 0f ? 0f : r + HubData.OuterRadius; if (RuleLog.Due("HubRules.NoSpawnSphereRadius:32", 2d)) RuleLog.Every("HubRules.NoSpawnSphereRadius:32", 2d, $"HubRules.NoSpawnSphereRadius: returns {returnedAt32} (line 32)"); return returnedAt32; }
    }

    internal const int MaxHubs = 10;

    internal const float MinSpacing = 2000f,
        ServeRadius = 2000f,
        FarRadius = 2250f,
        ManualReach = 2000f,
        AutoReach = 2000f,
        FarmLeash = 1950f;

    internal const float FarSpeedShare = 0.5f, HubSpeedFactor = 1.5f;

    /// D-217 (user 2026-11-10: "yes, everything should be from the outer limit"): EVERY hub distance the rules below are given - ServeRadius, FarRadius, ManualReach, AutoReach,
    /// FarmLeash - is the flat distance from the hub's OUTER edge (HubData.OuterRadius from its middle), not from its middle. Expected outcomes: -1 stays -1 (no hub);
    /// 0 anywhere inside the building; else the middle distance minus OuterRadius.
    internal static float EdgeDistance(float fromMiddle)
    {
        if (RuleLog.Due("HubRules.EdgeDistance", 2d)) RuleLog.Every("HubRules.EdgeDistance", 2d, $"HubRules.EdgeDistance(fromMiddle={fromMiddle})");
        if (fromMiddle < 0f)
        {
            { if (RuleLog.Due("HubRules.EdgeDistance:54", 2d)) RuleLog.Every("HubRules.EdgeDistance:54", 2d, $"HubRules.EdgeDistance: returns -1f (line 54) - inputs (fromMiddle={fromMiddle})"); return -1f; }
        }

        { var returnedAt57 = fromMiddle <= HubData.OuterRadius ? 0f : fromMiddle - HubData.OuterRadius; if (RuleLog.Due("HubRules.EdgeDistance:57", 2d)) RuleLog.Every("HubRules.EdgeDistance:57", 2d, $"HubRules.EdgeDistance: returns {returnedAt57} (line 57)"); return returnedAt57; }
    }

    /// D-217: the gap between two hubs' outer edges for MinSpacing (edge to edge, so the middles are at least MinSpacing + 2 x OuterRadius apart).
    /// Expected outcomes: -1 stays -1 (no other hub); 0 for overlapping hubs; else the middle distance minus 2 x OuterRadius.
    internal static float EdgeToEdge(float middleToMiddle)
    {
        if (RuleLog.Due("HubRules.EdgeToEdge", 2d)) RuleLog.Every("HubRules.EdgeToEdge", 2d, $"HubRules.EdgeToEdge(middleToMiddle={middleToMiddle})");
        if (middleToMiddle < 0f)
        {
            { if (RuleLog.Due("HubRules.EdgeToEdge:67", 2d)) RuleLog.Every("HubRules.EdgeToEdge:67", 2d, $"HubRules.EdgeToEdge: returns -1f (line 67) - inputs (middleToMiddle={middleToMiddle})"); return -1f; }
        }

        float both = 2f * HubData.OuterRadius;
        { var returnedAt71 = middleToMiddle <= both ? 0f : middleToMiddle - both; if (RuleLog.Due("HubRules.EdgeToEdge:71", 2d)) RuleLog.Every("HubRules.EdgeToEdge:71", 2d, $"HubRules.EdgeToEdge: returns {returnedAt71} (line 71)"); return returnedAt71; }
    }

    /// D-217: the radius around a hub's MIDDLE that equals `fromEdge` metres beyond its outer edge (for code that works with circles around the middle, e.g. the explore ring).
    internal static float RadiusFromMiddle(float fromEdge)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"HubRules.RadiusFromMiddle(fromEdge={fromEdge})");
        { var returnedAt78 = fromEdge + HubData.OuterRadius; if (RuleLog.IsOn()) RuleLog.Verbose($"HubRules.RadiusFromMiddle: returns {returnedAt78} (line 78)"); return returnedAt78; }
    }

    /// May the player build another hub? `own` = hubs the player has, `nearest` = flat distance between the new hub's outer edge and the outer edge of the nearest hub of ANY
    /// player (EdgeToEdge; -1 = none). Expected outcome: TooMany at 10, TooClose below 2000 m (exactly 2000 m is fine), else Ok.
    internal static Verdict Check(int own, float nearest)
    {
        if (RuleLog.Due("HubRules.Check", 2d)) RuleLog.Every("HubRules.Check", 2d, $"HubRules.Check(own={own}, nearest={nearest})");
        if (own >= MaxHubs)
        {
            { var returnedAt88 = Verdict.TooMany; if (RuleLog.Due("HubRules.Check:88", 2d)) RuleLog.Every("HubRules.Check:88", 2d, $"HubRules.Check: returns {returnedAt88} (line 88)"); return returnedAt88; }
        }

        if (nearest >= 0f && nearest < MinSpacing)
        {
            { var returnedAt93 = Verdict.TooClose; if (RuleLog.Due("HubRules.Check:93", 2d)) RuleLog.Every("HubRules.Check:93", 2d, $"HubRules.Check: returns {returnedAt93} (line 93)"); return returnedAt93; }
        }

        { var returnedAt96 = Verdict.Ok; if (RuleLog.Due("HubRules.Check:96", 2d)) RuleLog.Every("HubRules.Check:96", 2d, $"HubRules.Check: returns {returnedAt96} (line 96)"); return returnedAt96; }
    }

    /// The smallest number from 1 that is not used yet. Expected outcome: 1 for none, 3 for {1, 2}, 2 for {1, 3}.
    internal static int NextNumber(ICollection<int> used)
    {
        if (RuleLog.Due("HubRules.NextNumber", 2d)) RuleLog.Every("HubRules.NextNumber", 2d, $"HubRules.NextNumber(used={used})");
        int n = 1;
        while (used != null && used.Contains(n))
        {
            n++;
        }

        { var returnedAt109 = n; if (RuleLog.Due("HubRules.NextNumber:109", 2d)) RuleLog.Every("HubRules.NextNumber:109", 2d, $"HubRules.NextNumber: returns {returnedAt109} (line 109)"); return returnedAt109; }
    }

    internal static string DefaultName(int number)
    {
        if (RuleLog.Due("HubRules.DefaultName", 2d)) RuleLog.Every("HubRules.DefaultName", 2d, $"HubRules.DefaultName(number={number})");
        { var returnedAt115 = "HUB " + number; if (RuleLog.Due("HubRules.DefaultName:115", 2d)) RuleLog.Every("HubRules.DefaultName:115", 2d, $"HubRules.DefaultName: returns {returnedAt115} (line 115)"); return returnedAt115; }
    }


    /// Is a troll at `distance` inside the circle a hub serves? Expected outcome: true at exactly the radius.
    internal static bool Serves(float distance, float radius)
    {
        if (RuleLog.Due("HubRules.Serves", 2d)) RuleLog.Every("HubRules.Serves", 2d, $"HubRules.Serves(distance={distance}, radius={radius})");
        { var returnedAt123 = distance >= 0f && distance <= radius; if (RuleLog.Due("HubRules.Serves:123", 2d)) RuleLog.Every("HubRules.Serves:123", 2d, $"HubRules.Serves: returns {returnedAt123} (line 123)"); return returnedAt123; }
    }

    /// The movement factor of a tamed troll. `tamed` = the usual tamed factor (1.25). Hubs off or no set bonus -> `tamed`; inside a served circle ->
    /// HubSpeedFactor; no hub within FarRadius (nearest = -1: no hub at all) -> tamed x FarSpeedShare; in between -> `tamed`.
    internal static float SpeedFactor(float tamed, bool hubsOn, bool setActive, float nearest)
    {
        if (RuleLog.Due("HubRules.SpeedFactor", 2d)) RuleLog.Every("HubRules.SpeedFactor", 2d, $"HubRules.SpeedFactor(tamed={tamed}, hubsOn={hubsOn}, setActive={setActive}, nearest={nearest})");
        if (!hubsOn || !setActive)
        {
            { var returnedAt133 = tamed; if (RuleLog.Due("HubRules.SpeedFactor:133", 2d)) RuleLog.Every("HubRules.SpeedFactor:133", 2d, $"HubRules.SpeedFactor: returns {returnedAt133} (line 133)"); return returnedAt133; }
        }

        if (nearest >= 0f && Serves(nearest, ServeRadius))
        {
            { var returnedAt138 = HubSpeedFactor; if (RuleLog.Due("HubRules.SpeedFactor:138", 2d)) RuleLog.Every("HubRules.SpeedFactor:138", 2d, $"HubRules.SpeedFactor: returns {returnedAt138} (line 138)"); return returnedAt138; }
        }

        if (nearest >= 0f && nearest <= FarRadius)
        {
            { var returnedAt143 = tamed; if (RuleLog.Due("HubRules.SpeedFactor:143", 2d)) RuleLog.Every("HubRules.SpeedFactor:143", 2d, $"HubRules.SpeedFactor: returns {returnedAt143} (line 143)"); return returnedAt143; }
        }

        { var returnedAt146 = tamed * FarSpeedShare; if (RuleLog.Due("HubRules.SpeedFactor:146", 2d)) RuleLog.Every("HubRules.SpeedFactor:146", 2d, $"HubRules.SpeedFactor: returns {returnedAt146} (line 146)"); return returnedAt146; }
    }

    /// Which hub a troll uses. `manual` = the hub number it was sent to (0 = none), `manualDistance` = flat distance to that hub (-1 = hub gone),
    /// `nearestNumber` = the nearest hub (0 = none) at flat distance `nearestDistance` (-1 = none). Expected outcome: the manual hub while it is within ManualReach,
    /// else the nearest one when it is within AutoReach (and `auto` is on, or a hub was chosen by hand), else 0 (the bed is used).
    internal static int Pick(int manual, float manualDistance, int nearestNumber, float nearestDistance, bool auto)
    {
        if (RuleLog.Due("HubRules.Pick", 2d)) RuleLog.Every("HubRules.Pick", 2d, $"HubRules.Pick(manual={manual}, manualDistance={manualDistance}, nearestNumber={nearestNumber}, nearestDistance={nearestDistance}, auto={auto})");
        if (manual > 0 && manualDistance >= 0f && manualDistance <= ManualReach)
        {
            { var returnedAt157 = manual; if (RuleLog.Due("HubRules.Pick:157", 2d)) RuleLog.Every("HubRules.Pick:157", 2d, $"HubRules.Pick: returns {returnedAt157} (line 157)"); return returnedAt157; }
        }

        if (!(auto || manual > 0) || nearestNumber <= 0)
        {
            { if (RuleLog.Due("HubRules.Pick:162", 2d)) RuleLog.Every("HubRules.Pick:162", 2d, $"HubRules.Pick: returns 0 (line 162) - inputs (manual={manual}, manualDistance={manualDistance}, nearestNumber={nearestNumber}, nearestDistance={nearestDistance}, auto={auto})"); return 0; }
        }

        { var returnedAt165 = nearestDistance >= 0f && nearestDistance <= AutoReach ? nearestNumber : 0; if (RuleLog.Due("HubRules.Pick:165", 2d)) RuleLog.Every("HubRules.Pick:165", 2d, $"HubRules.Pick: returns {returnedAt165} (line 165)"); return returnedAt165; }
    }

    /// May a troll whose hub is `hubDistance` (flat metres from the hub, -1 = it has no hub) farm at a spot `spotToHub` metres from that hub? A troll without a hub is not
    /// limited; with one, never beyond FarmLeash (exactly 1950 m is fine). Expected outcome: true when allowed.
    /// D-160: the index of `owner`'s hub nearest to the troll (hubs of other owners and negative distances are ignored; ties: the first); -1 = none. `distance` = its distance (-1).
    internal static int NearestOwned(long owner, long[] owners, float[] distances, out float distance)
    {
        if (RuleLog.Due("HubRules.NearestOwned", 2d)) RuleLog.Every("HubRules.NearestOwned", 2d, $"HubRules.NearestOwned(owner={owner}, owners={owners}, distances={distances})");
        int best = -1;
        distance = -1f;
        for (int i = 0; i < owners.Length && i < distances.Length; i++)
        {
            if (owners[i] != owner || distances[i] < 0f)
            {
                continue;
            }

            if (best < 0 || distances[i] < distance)
            {
                best = i;
                distance = distances[i];
            }
        }

        { var returnedAt190 = best; if (RuleLog.Due("HubRules.NearestOwned:190", 2d)) RuleLog.Every("HubRules.NearestOwned:190", 2d, $"HubRules.NearestOwned: returns {returnedAt190} (line 190)"); return returnedAt190; }
    }

    /// D-162 (user 2026-10-31): should a troll without a follow order walk back to its hub? It starts when it is further than AutoReach (2000 m) from the hub and keeps going
    /// (`returning`) until it is inside FarmLeash (1950 m) - the gap stops it from turning round at the line. Expected outcome: false without a hub (`distance` -1).
    internal static bool ShouldReturn(bool hasHub, float distance, bool returning)
    {
        if (RuleLog.Due("HubRules.ShouldReturn", 2d)) RuleLog.Every("HubRules.ShouldReturn", 2d, $"HubRules.ShouldReturn(hasHub={hasHub}, distance={distance}, returning={returning})");
        if (!hasHub || distance < 0f)
        {
            { if (RuleLog.Due("HubRules.ShouldReturn:200", 2d)) RuleLog.Every("HubRules.ShouldReturn:200", 2d, $"HubRules.ShouldReturn: returns false (line 200) - inputs (hasHub={hasHub}, distance={distance}, returning={returning})"); return false; }
        }

        { var returnedAt203 = returning ? distance > FarmLeash : distance > AutoReach; if (RuleLog.Due("HubRules.ShouldReturn:203", 2d)) RuleLog.Every("HubRules.ShouldReturn:203", 2d, $"HubRules.ShouldReturn: returns {returnedAt203} (line 203)"); return returnedAt203; }
    }

    /// D-173 (P7): a troll STARTS walking back when ShouldReturn says so and nothing else has it: no follow order, not arriving at its tamer, the owner wears the slippers,
    /// not fighting / raging, not on its way to unload (the old checks of TrollReturn.Check, in their order). Expected outcome: true = start now.
    internal static bool ShouldStartReturn(bool hasHub, float distance, bool followOrder, bool arriving,
        bool ownerWears, bool fighting, bool unloading)
    {
        if (!ShouldReturn(hasHub, distance, false))
        {
            return false;
        }

        return !followOrder && !arriving && ownerWears && !fighting && !unloading;
    }

    /// D-162: what a walking-back troll does this step. A new follow order ends the job (Cancel); a fight - the troll or the player (in range) under attack - gives the
    /// control to the combat / rage code (Yield, the job stays); inside FarmLeash it is Done (it farms again); else Walk.
    internal static ReturnStep ReturnNext(bool followOrder, bool underAttack, float distance)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"HubRules.ReturnNext(followOrder={followOrder}, underAttack={underAttack}, distance={distance})");
        if (followOrder)
        {
            { var returnedAt226 = ReturnStep.Cancel; if (RuleLog.IsOn()) RuleLog.Verbose($"HubRules.ReturnNext: returns {returnedAt226} (line 226)"); return returnedAt226; }
        }

        if (underAttack)
        {
            { var returnedAt231 = ReturnStep.Yield; if (RuleLog.IsOn()) RuleLog.Verbose($"HubRules.ReturnNext: returns {returnedAt231} (line 231)"); return returnedAt231; }
        }

        if (distance >= 0f && distance <= FarmLeash)
        {
            { var returnedAt236 = ReturnStep.Done; if (RuleLog.IsOn()) RuleLog.Verbose($"HubRules.ReturnNext: returns {returnedAt236} (line 236)"); return returnedAt236; }
        }

        { var returnedAt239 = ReturnStep.Walk; if (RuleLog.IsOn()) RuleLog.Verbose($"HubRules.ReturnNext: returns {returnedAt239} (line 239)"); return returnedAt239; }
    }

    internal static bool FarmAllowed(bool hasHub, float spotToHub)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"HubRules.FarmAllowed(hasHub={hasHub}, spotToHub={spotToHub})");
        { var returnedAt245 = !hasHub || (spotToHub >= 0f && spotToHub <= FarmLeash); if (RuleLog.IsOn()) RuleLog.Verbose($"HubRules.FarmAllowed: returns {returnedAt245} (line 245)"); return returnedAt245; }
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
