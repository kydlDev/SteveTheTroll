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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep.SelfCheck:38", 2d))
            {
                ModLog.Every("TrollWaterKeep.SelfCheck:38", 2d,
                    $"TrollWaterKeep.SelfCheck: returns {selfCheck} (line 38)");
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
                if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep.Keeps:48", 2d))
                {
                    ModLog.Every("TrollWaterKeep.Keeps:48", 2d,
                        $"TrollWaterKeep.Keeps: returns false (line 48) - inputs (c={c})");
                }

                return false;
            }
        }

        {
            bool inWater = BreakRules.InWater(c.GetLiquidLevel() - c.transform.position.y, c.IsSwimming());
            if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep.Keeps:51", 2d))
            {
                ModLog.Every("TrollWaterKeep.Keeps:51", 2d, $"TrollWaterKeep.Keeps: returns {inWater} (line 51)");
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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollWaterKeep.RingPoint:67", 2d))
            {
                ModLog.Every("TrollWaterKeep.RingPoint:67", 2d,
                    $"TrollWaterKeep.RingPoint: returns {ringPoint} (line 67)");
            }

            return ringPoint;
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsWaterPatches.cs, TrollWaterKeep_KeepAway (MIGRATION_DECISIONS A5)
    internal static class KeepAway
    {
        internal static bool Prefix(BaseAI __instance, GameObject go, float dt)
        {
            if (go == null || MoveTo == null || go.GetComponent<Player>() == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("KeepAway.Prefix:77", 2d))
                    {
                        ModLog.Every("KeepAway.Prefix:77", 2d,
                            $"KeepAway.Prefix: returns true (line 77) - inputs (__instance={__instance}, go={go}, " +
                            $"dt={dt})");
                    }

                    return true;
                }
            }

            Character c = __instance.GetComponent<Character>();
            if (!Keeps(c))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("KeepAway.Prefix:83", 2d))
                    {
                        ModLog.Every("KeepAway.Prefix:83", 2d,
                            $"KeepAway.Prefix: returns true (line 83) - inputs (__instance={__instance}, go={go}, " +
                            $"dt={dt})");
                    }

                    return true;
                }
            }

            float keep = ModSettings.WaterKeepDistance.Value;
            Vector3 flat = c.transform.position - go.transform.position;
            flat.y = 0f;
            float d = flat.magnitude;
            string state;
            if (BreakRules.HoldsRing(d, keep))
            {
                __instance.StopMoving();
                state = "holds";
            }
            else
            {
                MoveTo(__instance, dt, RingPoint(c.transform.position, go.transform.position, keep), 0.5f, true);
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

            {
                if (RuleLog.IsOn() && ModLog.IsDue("KeepAway.Prefix:111", 2d))
                {
                    ModLog.Every("KeepAway.Prefix:111", 2d,
                        $"KeepAway.Prefix: returns false (line 111) - inputs (__instance={__instance}, go={go}, " +
                        $"dt={dt})");
                }

                return false;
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
                    if (RuleLog.IsOn() && ModLog.IsDue("NoShipDamage.Prefix:122", 2d))
                    {
                        ModLog.Every("NoShipDamage.Prefix:122", 2d,
                            $"NoShipDamage.Prefix: returns true (line 122) - inputs (__instance={__instance}, " +
                            $"hit={hit})");
                    }

                    return true;
                }
            }

            Character a = hit.GetAttacker();
            if (a == null || !TamedTrollStats.IsTamedTroll(a) || __instance.GetComponentInParent<Ship>() == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("NoShipDamage.Prefix:128", 2d))
                    {
                        ModLog.Every("NoShipDamage.Prefix:128", 2d,
                            $"NoShipDamage.Prefix: returns true (line 128) - inputs (__instance={__instance}, " +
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
                if (RuleLog.IsOn() && ModLog.IsDue("NoShipDamage.Prefix:139", 2d))
                {
                    ModLog.Every("NoShipDamage.Prefix:139", 2d,
                        $"NoShipDamage.Prefix: returns false (line 139) - inputs (__instance={__instance}, hit={hit})");
                }

                return false;
            }
        }
    }
}
