// TrollMoveDiag.cs - D-176 diagnostics (fix8: guard-mob-kills, a troll whose real speed was 0.0 m/s for 15 ...

using System.Globalization;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Movement.Infrastructure;

/// <summary>
///     D-176 diagnostics (fix8: guard-mob-kills, a troll whose real speed was 0.0 m/s for 15 s with MoveTo called every
///     step, "nothing in the straight line"). Says WHY the game may not be moving a troll that is told to walk: who
///     owns it, whether the game's navmesh has a path from here to the goal (BaseAI.MoveTo uses it), how steep the
///     ground under it is, whether it stands on the ground and which way the game has it moving. Only reads; never
///     changes behaviour.
/// </summary>
internal static class TrollMoveDiag
{
    private const float RayMetres = 5f;

    private const float RayStartMetres = 2f;

    private static readonly string[] GroundLayers = { "terrain", "Default", "static_solid", "Default_small" };

    private static readonly FieldInfo FindResult = AccessTools.Field(typeof(BaseAI), "m_lastFindPathResult");
    private static readonly FieldInfo FindTime = AccessTools.Field(typeof(BaseAI), "m_lastFindPathTime");
    private static readonly FieldInfo FindTarget = AccessTools.Field(typeof(BaseAI), "m_lastFindPathTarget");

    /// One line of facts about the troll's movement towards `goal`. Expected outcome: the text (never throws).
    internal static string Describe(Character body, Vector3 goal)
    {
        string text = body == null ? "movement unknown (no character)" : Facts(body, goal);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollMoveDiag.Describe:33", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMoveDiag.Describe:33", RuleLog.StatusSeconds,
                $"TrollMoveDiag.Describe: returns '{text}' - inputs (body={body}, goal={goal})");
        }

        return text;
    }

    // Who owns the troll, the navmesh path, the ground, the physics and the AI state, in one line.
    private static string Facts(Character body, Vector3 goal)
    {
        BaseAI ai = body.GetComponent<BaseAI>();
        string path = PathText(body, ai, goal) + ", " + LastFind(ai, goal);
        string text = OwnerText(body) + ", " + path + ", " + GroundText(body) + ", on ground " + body.IsOnGround() +
                      ", move dir " + body.GetMoveDir().ToString("F1", CultureInfo.InvariantCulture) + ", running " + body.IsRunning() +
                      ", " + PhysicsText(body) + ", " + (ai == null
                          ? "no AI"
                          : "AI sleeping " + ai.IsSleeping() + ", alerted " + ai.IsAlerted()) +
                      ", dead " + body.IsDead() + ", encumbered " + body.IsEncumbered() +
                      ", time scale " + Time.timeScale.ToString("F2", CultureInfo.InvariantCulture);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollMoveDiag.Facts:51", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMoveDiag.Facts:51", RuleLog.StatusSeconds,
                $"TrollMoveDiag.Facts: returns '{text}' - inputs (body={body}, goal={goal})");
        }

        return text;
    }

    private static string OwnerText(Character body)
    {
        string owner = "no network view";
        ZNetView view = body.GetComponent<ZNetView>();
        if (view != null && view.IsValid())
        {
            owner = view.IsOwner() ? "owner here" : "OWNED BY ANOTHER PEER";
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollMoveDiag.OwnerText:68", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMoveDiag.OwnerText:68", RuleLog.StatusSeconds,
                $"TrollMoveDiag.OwnerText: returns '{owner}' - inputs (body={body})");
        }

        return owner;
    }

    // Is there a navmesh path to the goal (and to the ground under it)?
    private static string PathText(Character body, BaseAI ai, Vector3 goal)
    {
        string path = "navmesh path unknown";
        if (ai != null && Pathfinding.instance != null)
        {
            bool have = Pathfinding.instance.HavePath(body.transform.position, goal, ai.m_pathAgentType);
            path = "navmesh path to the goal " + (have ? "exists" : "NONE") + " (agent " + ai.m_pathAgentType + ")";
            // 2026-11-07: the goal as given may be above or below the ground (the hub piece, a waypoint at the troll's
            // own height) - is there a path to the ground under it?
            ZoneSystem zs = ZoneSystem.instance;
            if (zs != null && zs.IsZoneLoaded(ZoneSystem.GetZone(goal)))
            {
                var onGround = new Vector3(goal.x, zs.GetGroundHeight(goal), goal.z);
                path += ", goal " + (goal.y - onGround.y).ToString("F1", CultureInfo.InvariantCulture) +
                        " m above the ground, path to the ground under it " +
                        (Pathfinding.instance.HavePath(body.transform.position, onGround, ai.m_pathAgentType)
                            ? "exists"
                            : "NONE");
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollMoveDiag.PathText:98", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMoveDiag.PathText:98", RuleLog.StatusSeconds,
                $"TrollMoveDiag.PathText: returns '{path}' - inputs (body={body}, goal={goal})");
        }

        return path;
    }

    private static string GroundText(Character body)
    {
        string ground = "ground not found";
        RaycastHit hit;
        if (Physics.Raycast(body.transform.position + Vector3.up * RayStartMetres, Vector3.down, out hit, RayMetres,
                LayerMask.GetMask(GroundLayers)))
        {
            ground = "ground slope " + Vector3.Angle(hit.normal, Vector3.up).ToString("F0", CultureInfo.InvariantCulture) + " deg (" +
                     hit.collider.name + ")";
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollMoveDiag.GroundText:117", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMoveDiag.GroundText:117", RuleLog.StatusSeconds,
                $"TrollMoveDiag.GroundText: returns '{ground}' - inputs (body={body})");
        }

        return ground;
    }

    // 2026-11-07: the game's own path-search memory (BaseAI.FindPath keeps the last answer and does not ask again for
    // ~5 s when the same target failed) - read-only, by name.
    private static string LastFind(BaseAI ai, Vector3 goal)
    {
        string lastFind = "path search memory unknown";
        if (ai != null && FindResult != null && FindTime != null && FindTarget != null)
        {
            lastFind = "game path search: last answer " + (bool)FindResult.GetValue(ai) + " " +
                       (Time.time - (float)FindTime.GetValue(ai)).ToString("F1", CultureInfo.InvariantCulture) + " s ago, for a target " +
                       Vector3.Distance((Vector3)FindTarget.GetValue(ai), goal).ToString("F1", CultureInfo.InvariantCulture) + " m from this goal";
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollMoveDiag.LastFind:137", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMoveDiag.LastFind:137", RuleLog.StatusSeconds,
                $"TrollMoveDiag.LastFind: returns '{lastFind}' - inputs (goal={goal})");
        }

        return lastFind;
    }

    private static string PhysicsText(Character body)
    {
        string physics = "no rigidbody";
        Rigidbody rb = body.GetComponent<Rigidbody>();
        if (rb != null)
        {
            physics = "rigidbody velocity " + rb.linearVelocity.ToString("F1", CultureInfo.InvariantCulture) + (rb.isKinematic ? ", KINEMATIC" : "") +
                      (rb.IsSleeping() ? ", asleep" : "");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollMoveDiag.PhysicsText:155", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMoveDiag.PhysicsText:155", RuleLog.StatusSeconds,
                $"TrollMoveDiag.PhysicsText: returns '{physics}' - inputs (body={body})");
        }

        return physics;
    }
}
