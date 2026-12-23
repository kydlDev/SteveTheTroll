// TrollWaterKeep.cs - D-131 (user 2026-10-29: "when they enter water, they are to keep 15m away from the ...

using System.Globalization;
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
    private const float TinySquare = 0.01f;

    private static readonly Func<BaseAI, float, Vector3, float, bool, bool>
        MoveTo = ValheimTrollMovement.MoveToFn; // D-171 (P9): one definition

    private static float _nextLog;
    private static float _nextShipLog;
    private static string _lastState = "";

    /// In-game test Startup_TamingReflection: BaseAI.MoveTo was found. Expected outcome: true.
    internal static bool SelfCheck()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollWaterKeep.SelfCheck: entered (tick {Environment.TickCount})");
        }

        bool selfCheck = MoveTo != null;
        if (RuleLog.IsOn() && RuleLog.Due("TrollWaterKeep.SelfCheck:47", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWaterKeep.SelfCheck:47", RuleLog.StatusSeconds,
                $"TrollWaterKeep.SelfCheck: returns {selfCheck}");
        }

        return selfCheck;
    }

    /// The troll keeps its distance now: tamed troll, the rule on (distance &gt; 0), in water. Expected outcome: true
    /// while in water.
    internal static bool Keeps(Character c)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollWaterKeep.Keeps", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWaterKeep.Keeps", RuleLog.StatusSeconds, $"TrollWaterKeep.Keeps(c={c})");
        }

        if (c == null || !ModSettings.On || ModSettings.WaterKeepDistance.Value <= 0f ||
            !TamedTrollStats.IsTamedTroll(c))
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollWaterKeep.Keeps:70", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollWaterKeep.Keeps:70", RuleLog.StatusSeconds,
                    $"TrollWaterKeep.Keeps: returns false - inputs (c={c})");
            }

            return false;
        }

        bool inWater = BreakRules.InWater(c.GetLiquidLevel() - c.transform.position.y, c.IsSwimming());
        if (RuleLog.IsOn() && RuleLog.Due("TrollWaterKeep.Keeps:81", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWaterKeep.Keeps:81", RuleLog.StatusSeconds, $"TrollWaterKeep.Keeps: returns {inWater}");
        }

        return inWater;
    }

    /// The ring point: `keep` metres from the player towards the troll (flat), at the troll's height. Expected outcome:
    /// a world point.
    internal static Vector3 RingPoint(Vector3 troll, Vector3 player, float keep)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollWaterKeep.RingPoint", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWaterKeep.RingPoint", RuleLog.StatusSeconds,
                $"TrollWaterKeep.RingPoint(troll={troll}, player={player}, keep={keep})");
        }

        Vector3 dir = troll - player;
        dir.y = 0f;
        if (dir.sqrMagnitude < TinySquare)
        {
            dir = Vector3.forward;
        }

        Vector3 p = player + dir.normalized * keep;
        p.y = troll.y;
        Vector3 ringPoint = p;
        if (RuleLog.IsOn() && RuleLog.Due("TrollWaterKeep.RingPoint:112", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollWaterKeep.RingPoint:112", RuleLog.StatusSeconds,
                $"TrollWaterKeep.RingPoint: returns {ringPoint}");
        }

        return ringPoint;
    }

    // Harmony hook: src/Integrations/Harmony/TrollsWaterPatches.cs, TrollWaterKeep_KeepAway (MIGRATION_DECISIONS A5)
    internal static class KeepAway
    {
        private const float LogPause = 5f;
        private const float ArrivedMetres = 0.5f;

        internal static bool Prefix(BaseAI __instance, GameObject go, float dt)
        {
            bool applies = go != null && MoveTo != null && go.GetComponent<Player>() != null;
            Character c = applies ? __instance.GetComponent<Character>() : null;
            applies = applies && Keeps(c);
            if (applies)
            {
                Keep(__instance, c, go, dt);
            }

            if (RuleLog.IsOn() && RuleLog.Due("KeepAway.Prefix:135", RuleLog.StatusSeconds))
            {
                RuleLog.Every("KeepAway.Prefix:135", RuleLog.StatusSeconds,
                    $"KeepAway.Prefix: returns {!applies} - inputs (__instance={__instance}, go={go}, " +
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
                MoveTo(ai, dt, RingPoint(c.transform.position, go.transform.position, keep), ArrivedMetres, true);
                state = d < keep ? "backs off" : "follows to";
            }

            if (state != _lastState || Time.time >= _nextLog)
            {
                _lastState = state;
                _nextLog = Time.time + LogPause;
                ModLog.Verbose("TrollWaterKeep: " + TrollTaming.Tag(c) + " in water (swimming " + c.IsSwimming() +
                               ") " + state + " the " + keep.ToString("0", CultureInfo.InvariantCulture) + " m ring around "
                               + go.GetComponent<Player>().GetPlayerName() + " (now " + d.ToString("F1", CultureInfo.InvariantCulture) + " m)");
            }

            if (RuleLog.IsOn() && RuleLog.Due("KeepAway.Keep:0", RuleLog.StatusSeconds))
            {
                RuleLog.Every("KeepAway.Keep:0", RuleLog.StatusSeconds, $"KeepAway.Keep: {state} - distance {d:F1} m");
            }
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsWaterPatches.cs, TrollWaterKeep_NoShipDamage (MIGRATION_DECISIONS
    // A5)
    internal static class NoShipDamage
    {
        private const float ShipLogPause = 3f;

        internal static bool Prefix(WearNTear __instance, HitData hit)
        {
            if (hit == null || __instance == null || !ModSettings.On)
            {
                if (RuleLog.IsOn() && RuleLog.Due("NoShipDamage.Prefix:189", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("NoShipDamage.Prefix:189", RuleLog.StatusSeconds,
                        $"NoShipDamage.Prefix: returns true - inputs (__instance={__instance}, " +
                        $"hit={hit})");
                }

                return true;
            }

            Character a = hit.GetAttacker();
            if (a == null || !TamedTrollStats.IsTamedTroll(a) || __instance.GetComponentInParent<Ship>() == null)
            {
                if (RuleLog.IsOn() && RuleLog.Due("NoShipDamage.Prefix:204", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("NoShipDamage.Prefix:204", RuleLog.StatusSeconds,
                        $"NoShipDamage.Prefix: returns true - inputs (__instance={__instance}, " +
                        $"hit={hit})");
                }

                return true;
            }

            if (Time.time >= _nextShipLog)
            {
                _nextShipLog = Time.time + ShipLogPause;
                ModLog.Info("TrollWaterKeep: " + a.name + " hit the ship " +
                            __instance.GetComponentInParent<Ship>().name + " (" + __instance.name +
                            ") - no damage (D-131)");
            }

            if (RuleLog.IsOn() && RuleLog.Due("NoShipDamage.Prefix:223", RuleLog.StatusSeconds))
            {
                RuleLog.Every("NoShipDamage.Prefix:223", RuleLog.StatusSeconds,
                    $"NoShipDamage.Prefix: returns false - inputs (__instance={__instance}, hit={hit})");
            }

            return false;
        }
    }
}
