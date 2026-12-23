// FrozenRules.cs - How far the frozen-troll ladder has gone (NEXT_STEPS item 4): mildest first

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Registry.Domain;

/// <summary>How far the frozen-troll ladder has gone (NEXT_STEPS item 4): mildest first.</summary>
internal enum FrozenStage
{
    None,

    /// 10 s without moving: the evidence is dumped, the player is told, the troll's zone is kept and its ZDO
    /// re-claimed.
    Reclaim,

    /// 30 s: its game object is rebuilt from the ZDO.
    Rebuild,

    /// 60 s: it is moved along its route (repeated every CatchUpEvery seconds while it stays frozen).
    CatchUp
}

/// <summary>
///     Game-free rules of the frozen-troll protection (NEXT_STEPS item 4): when a troll that should be travelling
///     counts as frozen and which rung of the self-heal ladder it is on. Runs outside the AI step (a frozen troll's AI
///     step does not run).
/// </summary>
internal static class FrozenRules
{
    /// Flat metres a troll must have moved between two checks to count as moving.
    internal const float MoveEpsilon = 0.5f;

    internal const float ReclaimSeconds = 10f,
        RebuildSeconds = 30f,
        CatchUpSeconds = 60f,
        CatchUpEvery = 10f,
        CatchUpMetres = 25f;

    /// Did the troll move? Expected outcome: true when `flatMetres` reaches MoveEpsilon.
    internal static bool Moved(float flatMetres)
    {
        if (RuleLog.Due("FrozenRules.Moved", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FrozenRules.Moved", RuleLog.StatusSeconds, $"FrozenRules.Moved(flatMetres={flatMetres})");
        }

        bool movedResult = flatMetres >= MoveEpsilon;
        if (RuleLog.Due("FrozenRules.Moved:36", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FrozenRules.Moved:36", RuleLog.StatusSeconds, $"FrozenRules.Moved: returns {movedResult}");
        }

        return movedResult;
    }

    /// 2026-11-06 (T-214 B1, cliff-walk-high-down): a troll that is HELD (TrollHold: the player looks at it), in an
    /// attack or staggering stands still on purpose - it is not frozen, whatever it is travelling to. Expected outcome:
    /// true only for a travelling troll that is none of those.
    internal static bool ExpectsMovement(bool travelling, bool held, bool inAttack, bool staggering)
    {
        if (RuleLog.Due("FrozenRules.ExpectsMovement", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FrozenRules.ExpectsMovement", RuleLog.StatusSeconds,
                $"FrozenRules.ExpectsMovement(travelling={travelling}, held={held}, inAttack={inAttack}, " +
                $"staggering={staggering})");
        }

        bool expectsMovement = travelling && !held && !inAttack && !staggering;
        if (RuleLog.Due("FrozenRules.ExpectsMovement:44", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FrozenRules.ExpectsMovement:44", RuleLog.StatusSeconds,
                $"FrozenRules.ExpectsMovement: returns {expectsMovement}");
        }

        return expectsMovement;
    }

    /// The rung for a troll that has not moved for `stillSeconds`. A troll that is not meant to travel is never frozen.
    /// Expected outcome: None below 10 s.
    internal static FrozenStage StageFor(bool travelling, float stillSeconds)
    {
        if (RuleLog.Due("FrozenRules.StageFor", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FrozenRules.StageFor", RuleLog.StatusSeconds,
                $"FrozenRules.StageFor(travelling={travelling}, stillSeconds={stillSeconds})");
        }

        if (!travelling || stillSeconds < ReclaimSeconds)
        {
            const FrozenStage stageFor = FrozenStage.None;
            if (RuleLog.Due("FrozenRules.StageFor:53", RuleLog.StatusSeconds))
            {
                RuleLog.Every("FrozenRules.StageFor:53", RuleLog.StatusSeconds,
                    $"FrozenRules.StageFor: returns {stageFor}");
            }

            return stageFor;
        }

        FrozenStage lateStage = stillSeconds >= RebuildSeconds ? FrozenStage.Rebuild : FrozenStage.Reclaim;
        if (stillSeconds >= CatchUpSeconds)
        {
            lateStage = FrozenStage.CatchUp;
        }

        if (RuleLog.Due("FrozenRules.StageFor:117", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FrozenRules.StageFor:117", RuleLog.StatusSeconds,
                $"FrozenRules.StageFor: returns {lateStage} - still {stillSeconds} s");
        }

        return lateStage;
    }

    /// How far the catch-up moves the troll along its route: CatchUpMetres, never past the destination. Expected
    /// outcome: 0 .. CatchUpMetres.
    internal static float CatchUpStep(float distanceToDestination)
    {
        if (RuleLog.Due("FrozenRules.CatchUpStep", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FrozenRules.CatchUpStep", RuleLog.StatusSeconds,
                $"FrozenRules.CatchUpStep(distanceToDestination={distanceToDestination})");
        }

        float max = Math.Max(0f, Math.Min(CatchUpMetres, distanceToDestination));
        if (RuleLog.Due("FrozenRules.CatchUpStep:64", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FrozenRules.CatchUpStep:64", RuleLog.StatusSeconds,
                $"FrozenRules.CatchUpStep: returns {max}");
        }

        return max;
    }

    /// 2026-11-06 (farm-friend-detour): a loaded own troll that NOBODY owns (owner id 0) is claimed by this client -
    /// the farming step, the walk home and the guard all need the owner, so nothing drives it otherwise. Expected
    /// outcome: true only for owner id 0 (another peer's troll is left alone).
    internal static bool ShouldClaim(long ownerId)
    {
        if (RuleLog.Due("FrozenRules.ShouldClaim", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FrozenRules.ShouldClaim", RuleLog.StatusSeconds,
                $"FrozenRules.ShouldClaim(ownerId={ownerId})");
        }

        bool shouldClaim = ownerId == 0L;
        if (RuleLog.Due("FrozenRules.ShouldClaim:72", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FrozenRules.ShouldClaim:72", RuleLog.StatusSeconds,
                $"FrozenRules.ShouldClaim: returns {shouldClaim}");
        }

        return shouldClaim;
    }
}
