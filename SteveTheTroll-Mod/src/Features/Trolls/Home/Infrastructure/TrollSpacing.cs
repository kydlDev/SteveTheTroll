using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Home.Domain;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>
///     D-237 (user 2026-12-11): a troll that follows the player keeps about 3 m from the player and from the other
///     following trolls (SpacingRules). Called from the MonsterAI.UpdateAI prefix (TrollFarming.Steer) after the hold
///     check: only a following troll with no creature to fight, only when someone is closer than the spacing; otherwise
///     the game's own follow runs. The list of followers is rebuilt twice a second (rule 38: no Character scan per
///     troll per frame).
/// </summary>
internal static class TrollSpacing
{
    private const float RefreshSeconds = 0.5f, StepMetres = 2f;
    private static readonly List<Character> Followers = new();
    private static readonly float[] OtherX = new float[24], OtherZ = new float[24];
    private static float _nextRefresh;

    /// <summary>
    ///     Expected outcome: true = the troll stepped away from someone too close this AI step (the game's follow is
    ///     skipped).
    /// </summary>
    internal static bool Step(MonsterAI ai, float dt)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollSpacing.Step(ai={ai}, dt={dt})");
        }

        GameObject target = ai.GetFollowTarget();
        if (target == null || ai.GetTargetCreature() != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"TrollSpacing.Step: returns false - follow target {target}, fight " +
                    $"target {ai.GetTargetCreature()}");
            }

            return false;
        }

        Character self = ai.GetComponent<Character>();
        if (self == null || !self.IsTamed() || !TrollTaming.IsTroll(self))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TrollSpacing.Step: returns false - not a tamed troll (self={self})");
            }

            return false;
        }

        Refresh();
        Vector3 pos = self.transform.position;
        int n = 0;
        OtherX[n] = target.transform.position.x;
        OtherZ[n++] = target.transform.position.z;
        foreach (Character other in Followers)
        {
            if (other == null || other == self || n >= OtherX.Length)
            {
                continue;
            }

            OtherX[n] = other.transform.position.x;
            OtherZ[n++] = other.transform.position.z;
        }

        if (!SpacingRules.Push(pos.x, pos.z, new SpacingNeighbours(OtherX, OtherZ, n), self.GetInstanceID(), out float dx, out float dz))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"TrollSpacing.Step: returns false - nobody too close to {TrollTaming.Tag(self)} ({n} checked)");
            }

            return false;
        }

        bool moved = ValheimTrollMovement.MoveToFn(ai, dt, pos + new Vector3(dx, 0f, dz) * StepMetres, 0.3f, false);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSpacing.Step", 5d))
        {
            ModLog.Every("TrollSpacing.Step", 5d,
                "TrollSpacing: " + TrollTaming.Tag(self) + " steps away from someone too close (" + n +
                " near-checks, moved " + moved + ")");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollSpacing.Step: returns true - {TrollTaming.Tag(self)} stepped away (dir {dx}, {dz})");
        }

        return true;
    }

    private static void Refresh()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollSpacing.Refresh: entered (time {Time.time}, next {_nextRefresh})");
        }

        if (Time.time < _nextRefresh)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"TrollSpacing.Refresh: returns - the list is {Followers.Count} follower(s) and still fresh");
            }

            return;
        }

        _nextRefresh = Time.time + RefreshSeconds;
        Followers.Clear();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c != null && c.IsTamed() && TrollTaming.IsTroll(c))
            {
                MonsterAI ai = c.GetComponent<MonsterAI>();
                if (ai != null && ai.GetFollowTarget() != null)
                {
                    Followers.Add(c);
                }
            }
        }
    }
}
