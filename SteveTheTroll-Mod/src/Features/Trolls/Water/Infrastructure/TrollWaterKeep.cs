using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Water.Infrastructure;

/// <summary>
///     D-131 (user 2026-10-29: "when they enter water, they are to keep 15m away from the player at all times so that
///     the player can have space to steer the boat, and they don't break the boat"):
///     - a tamed troll that follows a player and is in water (BreakRules.InWater: swimming or deeper than knee deep)
///     keeps WaterKeepDistance (15 m) from that player: BaseAI.Follow prefix - on the ring (+-1.5 m) it stands still,
///     closer it backs off to the ring, farther it goes to the ring point on its own side of the player (the D-130 swim
///     catch-up counts the distance behind the ring). On land the
///     game's follow (stops at 3 m) runs unchanged;
///     - tamed trolls never damage a ship (WearNTear.Damage prefix: attacker a tamed troll, piece part of a Ship -> the
///     hit is dropped).
/// </summary>
internal static class TrollWaterKeep
{
    private static readonly Func<BaseAI, float, Vector3, float, bool, bool>
        MoveTo = ValheimTrollMovement.MoveToFn; // D-171 (P9): one definition

    private static float _nextLog, _nextShipLog;
    private static string _lastState = "";

    /// In-game test Startup_TamingReflection: BaseAI.MoveTo was found. Expected outcome: true.
    internal static bool SelfCheck()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollWaterKeep.SelfCheck: entered (tick {Environment.TickCount})");
        }

        {
            bool selfCheck = MoveTo != null;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep.SelfCheck:47", 2d))
            {
                ModLog.Every("TrollWaterKeep.SelfCheck:38", 2d,
                    $"TrollWaterKeep.SelfCheck: returns {selfCheck} (line 47)");
            }

            return selfCheck;
        }
    }

    /// The troll keeps its distance now: tamed troll, the rule on (distance &gt; 0), in water. Expected outcome: true
    /// while in water.
    internal static bool Keeps(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep.Keeps", 2d))
        {
            ModLog.Every("TrollWaterKeep.Keeps", 2d, $"TrollWaterKeep.Keeps(c={c})");
        }

        if (c == null || !ModSettings.On || ModSettings.WaterKeepDistance.Value <= 0f ||
            !TamedTrollStats.IsTamedTroll(c))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep.Keeps:70", 2d))
                {
                    ModLog.Every("TrollWaterKeep.Keeps:48", 2d,
                        $"TrollWaterKeep.Keeps: returns false (line 70) - inputs (c={c})");
                }

                return false;
            }
        }

        {
            bool inWater = BreakRules.InWater(c.GetLiquidLevel() - c.transform.position.y, c.IsSwimming());
            if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep.Keeps:81", 2d))
            {
                ModLog.Every("TrollWaterKeep.Keeps:81", 2d, $"TrollWaterKeep.Keeps: returns {inWater} (line 81)");
            }

            return inWater;
        }
    }

    /// The ring point: `keep` metres from the player towards the troll (flat), at the troll's height. Expected outcome:
    /// a world point.
    internal static Vector3 RingPoint(Vector3 troll, Vector3 player, float keep)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep.RingPoint", 2d))
        {
            ModLog.Every("TrollWaterKeep.RingPoint", 2d,
                $"TrollWaterKeep.RingPoint(troll={troll}, player={player}, keep={keep})");
        }

        Vector3 dir = troll - player;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f)
        {
            dir = Vector3.forward;
        }

        Vector3 p = player + dir.normalized * keep;
        p.y = troll.y;
        {
            Vector3 ringPoint = p;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep.RingPoint:112", 2d))
            {
                ModLog.Every("TrollWaterKeep.RingPoint:67", 2d,
                    $"TrollWaterKeep.RingPoint: returns {ringPoint} (line 112)");
            }

            return ringPoint;
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsWaterPatches.cs, TrollWaterKeep_KeepAway (MIGRATION_DECISIONS A5)
    internal static class KeepAway
    {
        internal static bool Prefix(BaseAI __instance, GameObject go, float dt)
        {
            bool applies = go != null && MoveTo != null && go.GetComponent<Player>() != null;
            Character c = applies ? __instance.GetComponent<Character>() : null;
            applies = applies && Keeps(c);
            if (applies)
            {
                Keep(__instance, c, go, dt);
            }

            if (RuleLog.IsOn() && ModLog.IsDue("KeepAway.Prefix:135", 2d))
            {
                ModLog.Every("KeepAway.Prefix:0", 2d,
                    $"KeepAway.Prefix: returns {!applies} (line 135) - inputs (__instance={__instance}, go={go}, " +
                    $"dt={dt})");
            }

            return !applies;
        }

        // The troll in water holds / backs off to / follows to the ring around the player instead of the game's own
        // move.
        private static void Keep(BaseAI ai, Character c, GameObject go, float dt)
        {
            float keep = ModSettings.WaterKeepDistance.Value;
            Vector3 flat = c.transform.position - go.transform.position;
            flat.y = 0f;
            float d = flat.magnitude;
            string state;
            if (BreakRules.HoldsRing(d, keep))
            {
                ai.StopMoving();
                state = "holds";
            }
            else
            {
                MoveTo(ai, dt, RingPoint(c.transform.position, go.transform.position, keep), 0.5f, true);
                state = d < keep ? "backs off" : "follows to";
            }

            if (state != _lastState || Time.time >= _nextLog)
            {
                _lastState = state;
                _nextLog = Time.time + 5f;
                ModLog.Verbose("TrollWaterKeep: " + TrollTaming.Tag(c) + " in water (swimming " + c.IsSwimming() +
                               ") " + state + " the " + keep.ToString("0") + " m ring around "
                               + go.GetComponent<Player>().GetPlayerName() + " (now " + d.ToString("F1") + " m)");
            }

            if (RuleLog.IsOn() && ModLog.IsDue("KeepAway.Keep:0", 2d))
            {
                ModLog.Every("KeepAway.Keep:0", 2d, $"KeepAway.Keep: {state} - distance {d:F1} m");
            }
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsWaterPatches.cs, TrollWaterKeep_NoShipDamage (MIGRATION_DECISIONS
    // A5)
    internal static class NoShipDamage
    {
        internal static bool Prefix(WearNTear __instance, HitData hit)
        {
            if (hit == null || __instance == null || !ModSettings.On)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("NoShipDamage.Prefix:189", 2d))
                    {
                        ModLog.Every("NoShipDamage.Prefix:122", 2d,
                            $"NoShipDamage.Prefix: returns true (line 189) - inputs (__instance={__instance}, " +
                            $"hit={hit})");
                    }

                    return true;
                }
            }

            Character a = hit.GetAttacker();
            if (a == null || !TamedTrollStats.IsTamedTroll(a) || __instance.GetComponentInParent<Ship>() == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("NoShipDamage.Prefix:204", 2d))
                    {
                        ModLog.Every("NoShipDamage.Prefix:128", 2d,
                            $"NoShipDamage.Prefix: returns true (line 204) - inputs (__instance={__instance}, " +
                            $"hit={hit})");
                    }

                    return true;
                }
            }

            if (Time.time >= _nextShipLog)
            {
                _nextShipLog = Time.time + 3f;
                ModLog.Info("TrollWaterKeep: " + a.name + " hit the ship " +
                            __instance.GetComponentInParent<Ship>().name + " (" + __instance.name +
                            ") - no damage (D-131)");
            }

            {
                if (RuleLog.IsOn() && ModLog.IsDue("NoShipDamage.Prefix:223", 2d))
                {
                    ModLog.Every("NoShipDamage.Prefix:139", 2d,
                        $"NoShipDamage.Prefix: returns false (line 223) - inputs (__instance={__instance}, hit={hit})");
                }

                return false;
            }
        }
    }
}
