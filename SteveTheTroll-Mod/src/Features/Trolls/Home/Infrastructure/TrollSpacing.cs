// TrollSpacing.cs - D-237 (user 2026-12-11): a troll that follows the player keeps about 3 m from the ...

using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Home.Domain;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>
///     D-237 (user 2026-12-11): a troll that follows the player keeps about 3 m from the other following trolls
///     (SpacingRules; the player's own 5 m circle is TrollKeepOut). Called from the MonsterAI.UpdateAI prefix
///     (TrollFarming.Steer) after the hold check: only a following troll with no creature to fight, only when someone
///     is closer than the spacing; otherwise the game's own follow runs. The list of followers is rebuilt twice a
///     second (rule 38: no Character scan per troll per frame).
/// </summary>
internal static class TrollSpacing
{
    private const double StepLogSeconds = 5d;

    private const float RefreshSeconds = 0.5f;
    private const float StepMetres = 2f;
    private static readonly List<Character> Followers = new();
    private static readonly float[] OtherX = new float[24];
    private static readonly float[] OtherZ = new float[24];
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
        Character self = target != null && ai.GetTargetCreature() == null ? ai.GetComponent<Character>() : null;
        bool stepped = self != null && self.IsTamed() && TrollTaming.IsTroll(self) && Nudge(ai, dt, self);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollSpacing.Step: returns {stepped} - follow target {target}, self {self}");
        }

        return stepped;
    }

    // Steps away from the nearest followers when one is too close. Expected outcome: true when it moved.
    private static bool Nudge(MonsterAI ai, float dt, Character self)
    {
        Refresh();
        Vector3 pos = self.transform.position;
        int n = 0; // 2026-12-12: the player is not in the list - his circle is TrollKeepOut's (5 m, one-way)
        foreach (Character other in Followers)
        {
            if (other != null && other != self && n < OtherX.Length)
            {
                OtherX[n] = other.transform.position.x;
                OtherZ[n++] = other.transform.position.z;
            }
        }

        float dx;
        float dz;
        bool pushed = SpacingRules.Push(pos.x, pos.z, new SpacingNeighbours(OtherX, OtherZ, n), self.GetInstanceID(),
            out dx, out dz);
        if (pushed)
        {
            pushed = KeepOutward(pos, ref dx, ref dz);
        }

        if (pushed)
        {
            bool moved = ValheimTrollMovement.MoveToFn(ai, dt, pos + new Vector3(dx, 0f, dz) * StepMetres, 0.3f, false);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollSpacing.Step", StepLogSeconds))
            {
                ModLog.Every("TrollSpacing.Step", StepLogSeconds,
                    "TrollSpacing: " + TrollTaming.Tag(self) + " steps away from someone too close (" + n +
                    " near-checks, moved " + moved + ")");
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"TrollSpacing.Nudge: returns {pushed} - {TrollTaming.Tag(self)} ({n} checked, dir {dx}, {dz})");
        }

        return pushed;
    }

    // 2026-12-12 (follow-spacing: a follower pushed away from another one slid into the player's circle): the step
    // never has a part towards the player while the troll is near his circle. Expected outcome: false when nothing is
    // left of the step.
    private static bool KeepOutward(Vector3 pos, ref float dx, ref float dz)
    {
        Player player = Player.m_localPlayer;
        if (player != null)
        {
            float radius = ModSettings.PlayerKeepOutRange.Value;
            Vector3 toPlayer = player.transform.position - pos;
            toPlayer.y = 0f;
            float inward = toPlayer.magnitude > 0.01f && toPlayer.magnitude < radius + 3f
                ? dx * toPlayer.normalized.x + dz * toPlayer.normalized.z
                : 0f;
            if (inward > 0f)
            {
                dx -= toPlayer.normalized.x * inward;
                dz -= toPlayer.normalized.z * inward;
            }
        }

        bool left = dx * dx + dz * dz > 0.01f;
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollSpacing.KeepOutward", RuleLog.StatusSeconds, $"TrollSpacing.KeepOutward: returns {left} - step {dx}, {dz}");
        }

        return left;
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
