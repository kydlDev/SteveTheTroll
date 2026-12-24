// TamedTrollSpeed.cs - D-111 (user 2026-10-28: "tamed trolls have extra 25% speed (walking and hitting ...

using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Water.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Taming.Infrastructure;

/// <summary>
///     D-111 (user 2026-10-28: "tamed trolls have extra 25% speed (walking and hitting animations)"): an own or
///     anyone's tamed Troll moves TamedSpeedFactor x faster (the instance's m_speed / m_walkSpeed / m_runSpeed; the
///     prefab stays vanilla) and its animations play TamedSpeedFactor x faster, so the legs match the speed and every
///     swing / slam hits sooner. Hooks (1.0.21):
///     - CharacterAnimEvent.CustomFixedUpdate: the game puts the animator speed back to 1 there whenever the character
///     is free (no attack, no minor action, no emote); the postfix makes that 1 the factor and keeps the movement
///     speeds scaled;
///     - CharacterAnimEvent.Speed: an attack clip's own speed event (scale) becomes scale x factor. D-130 (user
///     2026-10-29): swimming has its own update (Character.UpdateSwimming prefix, every physics tick the game swims the
///     troll), separate from the animation callback, and the troll keeps the fast factor while swimming. A freeze frame
///     (animator speed ~0, the hit pause) is never touched. The owner's animator speed reaches other clients through
///     ZSyncAnimation (s_animationSpeed). Wild trolls and every other creature stay vanilla.
/// </summary>
internal static partial class TamedTrollSpeed
{
    private const float SwimLogPause = 5f;
    private const double CheckTolerance = 0.001;

    private const int PruneFromCount = 16;

    private static readonly AccessTools.FieldRef<CharacterAnimEvent, Character> EventCharacter =
        AccessTools.FieldRefAccess<CharacterAnimEvent, Character>("m_character");

    private static readonly AccessTools.FieldRef<CharacterAnimEvent, Animator> EventAnimator =
        AccessTools.FieldRefAccess<CharacterAnimEvent, Animator>("m_animator");

    private static readonly Dictionary<int, Base>
        Bases = new(); // by GameObject instance id: the instance's own vanilla speeds (a few per session)

    private static float _nextLog;

    private static float _nextSwimLog;

    private static float Factor => ModSettings.TamedSpeedFactor.Value;

    /// In-game test Startup_TamingReflection: the two private fields exist. Expected outcome: whether both were found.
    internal static bool SelfCheck()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TamedTrollSpeed.SelfCheck: entered (tick {Environment.TickCount})");
        }

        bool selfCheck = EventCharacter != null && EventAnimator != null;
        if (RuleLog.Due("TamedTrollSpeed.SelfCheck:65", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollSpeed.SelfCheck:65", RuleLog.StatusSeconds,
                $"TamedTrollSpeed.SelfCheck: returns {selfCheck}");
        }

        return selfCheck;
    }

    /// D-135: the factor of THIS troll (Troll Hubs: half speed without a hub within 750 m, x1.5 inside a hub circle).
    private static float FactorOf(Character c)
    {
        if (RuleLog.Due("TamedTrollSpeed.FactorOf", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollSpeed.FactorOf", RuleLog.StatusSeconds, $"TamedTrollSpeed.FactorOf(c={c})");
        }

        float factorOf = RageRules.SpeedFactor(HubSpeed.Factor(c, Factor), TrollRage.IsRaging(c),
            ModSettings.RageSpeedFactor.Value);
        if (RuleLog.Due("TamedTrollSpeed.FactorOf:86", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollSpeed.FactorOf:86", RuleLog.StatusSeconds,
                $"TamedTrollSpeed.FactorOf: returns {factorOf}");
        }

        return factorOf;
    }

    /// T-217 R7: entries of trolls that no longer exist are dropped when a new troll is added (the table had no removal
    /// path: it grew for the whole session, and a reused instance id would have read another troll's speeds). Expected
    /// outcome: how many entries were dropped (0 below PruneFromCount entries).
    private static int Prune()
    {
        if (Bases.Count < PruneFromCount)
        {
            if (RuleLog.Due("TamedTrollSpeed.Prune:104", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TamedTrollSpeed.Prune:104", RuleLog.StatusSeconds,
                    $"TamedTrollSpeed.Prune: returns 0 (tick {Environment.TickCount})");
            }

            return 0;
        }

        var alive = new HashSet<int>();
        foreach (Character other in Character.GetAllCharacters())
        {
            if (other != null)
            {
                alive.Add(other.gameObject.GetInstanceID());
            }
        }

        var gone = new List<int>();
        foreach (int known in Bases.Keys)
        {
            if (!alive.Contains(known))
            {
                gone.Add(known);
            }
        }

        foreach (int id in gone)
        {
            Bases.Remove(id);
        }

        ModLog.Verbose("TamedTrollSpeed: " + gone.Count + " speed entr(ies) of trolls that are gone dropped, " +
                       Bases.Count + " kept (" + alive.Count + " characters loaded)");
        return gone.Count;
    }

    /// The instance's own vanilla speeds, taken the first time the troll is seen (by the animation callback or the swim
    /// update, whichever comes first - both run before this mod changes anything on it). Expected outcome: the Base of
    /// this troll.
    private static Base BaseOf(Character c)
    {
        int id = c.gameObject.GetInstanceID();
        Base b;
        if (Bases.TryGetValue(id, out b))
        {
            Base baseOf = b;
            if (RuleLog.Due("TamedTrollSpeed.BaseOf:153", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TamedTrollSpeed.BaseOf:153", RuleLog.StatusSeconds,
                    $"TamedTrollSpeed.BaseOf: returns {baseOf}");
            }

            return baseOf;
        }

        Prune();
        b = new Base
        {
            Speed = c.m_speed,
            Walk = c.m_walkSpeed,
            Run = c.m_runSpeed,
            FactorSet = 1f,
            SwimSpeed = c.m_swimSpeed,
            SwimDepth = c.m_swimDepth,
            SwimAccel = c.m_swimAcceleration,
            SwimTurn = c.m_swimTurnSpeed
        };
        Bases[id] = b;
        ModLog.Verbose("TamedTrollSpeed: " + TrollTaming.Tag(c) + " vanilla speeds jog " + b.Speed + ", walk " +
                       b.Walk + ", run " + b.Run + " m/s, swim " + b.SwimSpeed + " m/s, swim acceleration "
                       + b.SwimAccel + ", swim turn " + b.SwimTurn);
        Base baseOfResult = b;
        if (RuleLog.Due("TamedTrollSpeed.BaseOf:181", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollSpeed.BaseOf:181", RuleLog.StatusSeconds,
                $"TamedTrollSpeed.BaseOf: returns {baseOfResult}");
        }

        return baseOfResult;
    }

    /// Keeps the instance's movement speeds at vanilla x factor (factor 1 = vanilla; also puts them back when the troll
    /// is no longer tamed). Expected outcome: the run speed now in use equals the vanilla run speed x the factor.
    internal static bool Movement(Character c, float factor)
    {
        if (c == null)
        {
            if (RuleLog.Due("TamedTrollSpeed.Movement:198", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TamedTrollSpeed.Movement:198", RuleLog.StatusSeconds,
                    $"TamedTrollSpeed.Movement: returns false - inputs (c={c}, factor={factor})");
            }

            return false;
        }

        Base b = BaseOf(c);
        if (!Mathf.Approximately(b.FactorSet, factor))
        {
            c.m_speed = b.Speed * factor;
            c.m_walkSpeed = b.Walk * factor;
            c.m_runSpeed = b.Run * factor;
            ModLog.Info("TamedTrollSpeed: " + TrollTaming.Tag(c) + " speed x"
                        + factor.ToString("0.00", CultureInfo.InvariantCulture) + " (was x" +
                        b.FactorSet.ToString("0.00", CultureInfo.InvariantCulture) + "): jog "
                        + c.m_speed.ToString("F1", CultureInfo.InvariantCulture)
                        + ", walk " + c.m_walkSpeed.ToString("F1", CultureInfo.InvariantCulture) + ", run "
                        + c.m_runSpeed.ToString("F1", CultureInfo.InvariantCulture) + " m/s");
            b.FactorSet = factor;
            ModLog.Check("TamedTrollSpeed: " + TrollTaming.Tag(c) + " run speed", c.m_runSpeed, b.Run * factor,
                CheckTolerance,
                "m/s");
        }

        bool approximately = Mathf.Approximately(c.m_runSpeed, b.Run * factor);
        if (RuleLog.Due("TamedTrollSpeed.Movement:224", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollSpeed.Movement:224", RuleLog.StatusSeconds,
                $"TamedTrollSpeed.Movement: returns {approximately}");
        }

        return approximately;
    }

    /// D-129: wading state of the troll from the water depth at its feet; logs every change. Expected outcome: the
    /// movement factor to use.
    internal static float Wade(Character c, float tamedFactor)
    {
        Base b;
        if (c == null || !Bases.TryGetValue(c.gameObject.GetInstanceID(), out b))
        {
            float wadeResult = tamedFactor;
            if (RuleLog.Due("TamedTrollSpeed.Wade:243", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TamedTrollSpeed.Wade:243", RuleLog.StatusSeconds,
                    $"TamedTrollSpeed.Wade: returns {wadeResult}");
            }

            return wadeResult;
        }

        float depth = c.GetLiquidLevel() - c.transform.position.y;
        bool now = BreakRules.Wading(b.Wading, depth, ModSettings.WadeDepth.Value, c.IsSwimming());
        if (now != b.Wading)
        {
            b.Wading = now;
            ModLog.Info("TamedTrollSpeed: " + TrollTaming.Tag(c) + (now ? " wades" : " out of deep water") +
                        " (water " + depth.ToString("F1", CultureInfo.InvariantCulture) + " m, wade from " +
                        ModSettings.WadeDepth.Value.ToString("F1", CultureInfo.InvariantCulture)
                        + " m, swimming " + c.IsSwimming() + ") -> speed x" + BreakRules
                            .MoveFactor(now || c.IsSwimming(), tamedFactor, ModSettings.WadeFactor.Value)
                            .ToString("0.00", CultureInfo.InvariantCulture));
        }

        // D-130: keep the wade factor while the game has the troll swimming too (no drop to the tamed factor at the
        // swim edge: the legs and the ground speed stay fast, the troll leaves the water already at speed).
        float moveFactor =
            BreakRules.MoveFactor(now || c.IsSwimming(), tamedFactor, ModSettings.WadeFactor.Value);
        if (RuleLog.Due("TamedTrollSpeed.Wade:271", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollSpeed.Wade:271", RuleLog.StatusSeconds,
                $"TamedTrollSpeed.Wade: returns {moveFactor}");
        }

        return moveFactor;
    }

    /// D-122 (user: "swim animation for trolls; up to 300% of base run speed while swimming; when following a slower
    /// player, keep up with the player's speed") + D-130 (user 2026-10-29: faster ramp-up, a minimum speed advantage
    /// over the followed player): a tamed troll swims where the game lets it (its own swim depth, 5 m - D-129: changing
    /// it did not work) at BreakRules.SwimSpeed: vanilla run x SwimRunFactor when nobody is followed; following a
    /// player: the player's speed + SwimFollowAdvantage, rising to the full speed when the troll is 3 - 8 m behind.
    /// Swim acceleration and turn speed are raised so it reaches that speed quickly. `tamed` false puts the vanilla
    /// values back. Called every physics tick by the UpdateSwimming prefix (not by the animation callback). The troll
    /// has no swim animation of its own (user 2026-10-29). Expected outcome: the swim speed in use.
    internal static float Swim(Character c, bool tamed)
    {
        float speed = 0f;
        if (c != null)
        {
            speed = tamed ? SwimTamed(c) : SwimWild(c);
        }

        if (RuleLog.Due("TamedTrollSpeed.Swim:297", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollSpeed.Swim:297", RuleLog.StatusSeconds,
                $"TamedTrollSpeed.Swim: returns {speed} - inputs (c={c}, tamed={tamed})");
        }

        return speed;
    }

    // An untamed troll gets the game's own swim values back.
    private static float SwimWild(Character c)
    {
        Base b;
        if (Bases.TryGetValue(c.gameObject.GetInstanceID(), out b))
        {
            c.m_swimSpeed = b.SwimSpeed;
            c.m_swimDepth = b.SwimDepth;
            c.m_swimAcceleration = b.SwimAccel;
            c.m_swimTurnSpeed = b.SwimTurn;
        }

        float speed = c.m_swimSpeed;
        if (RuleLog.Due("TamedTrollSpeed.SwimWild:318", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollSpeed.SwimWild:318", RuleLog.StatusSeconds,
                $"TamedTrollSpeed.SwimWild: returns {speed} - inputs (c={c})");
        }

        return speed;
    }

    // A tamed troll swims as fast as the player it follows (and as it runs), catching up when behind.
    private static float SwimTamed(Character c)
    {
        Base b = BaseOf(c);
        c.m_swimDepth = b.SwimDepth; // D-129: the game's own swim depth (changing it only sank / lifted the body)
        MonsterAI ai = c.GetComponent<MonsterAI>();
        GameObject target = ai != null ? ai.GetFollowTarget() : null;
        Player player = target != null ? target.GetComponent<Player>() : null;
        float playerSpeed = player != null ? player.GetVelocity().magnitude : 0f;
        float distance = player != null ? Vector3.Distance(c.transform.position, player.transform.position) : 0f;
        if (player != null && TrollWaterKeep.Keeps(c))
        {
            distance = BreakRules.BehindRing(distance,
                ModSettings.WaterKeepDistance.Value); // D-131: catch up to the ring, not to the player
        }

        float want = BreakRules.SwimSpeed(b.SwimSpeed, b.Run, ModSettings.SwimRunFactor.Value, player != null,
            playerSpeed,
            distance, ModSettings.SwimFollowAdvantage.Value);
        if (!Mathf.Approximately(c.m_swimSpeed, want))
        {
            c.m_swimSpeed = want;
        }

        float accel = Mathf.Max(b.SwimAccel, ModSettings.SwimAcceleration.Value);
        if (!Mathf.Approximately(c.m_swimAcceleration, accel))
        {
            c.m_swimAcceleration = accel;
        }

        float turn = b.SwimTurn * ModSettings.SwimTurnFactor.Value;
        if (!Mathf.Approximately(c.m_swimTurnSpeed, turn))
        {
            c.m_swimTurnSpeed = turn;
        }

        LogSwim(c, b, want, player, playerSpeed, distance);
        float speed = c.m_swimSpeed;
        return RuleLog.Decision("TamedTrollSpeed.SwimTamed:363", speed);
    }

    // The swim values every 5 s.
    private static void LogSwim(Character c, Base b, float want, Player player, float playerSpeed, float distance)
    {
        if (Time.time >= _nextSwimLog)
        {
            _nextSwimLog = Time.time + SwimLogPause;
            ModLog.Verbose("TamedTrollSpeed: " + TrollTaming.Tag(c) + " swims at "
                           + want.ToString("F1", CultureInfo.InvariantCulture) +
                           " m/s, real " + c.GetVelocity().magnitude.ToString("F1", CultureInfo.InvariantCulture)
                           + " m/s (vanilla swim " +
                           b.SwimSpeed.ToString("F1", CultureInfo.InvariantCulture)
                           + ", run " + b.Run.ToString("F1", CultureInfo.InvariantCulture) + ", following "
                           + (player != null
                               ? player.GetPlayerName() + " at "
                                                        + playerSpeed.ToString("F1", CultureInfo.InvariantCulture) +
                                                        " m/s, " +
                                                        distance.ToString("F1", CultureInfo.InvariantCulture) +
                                                        " m away"
                               : "nobody")
                           + "), acceleration " + c.m_swimAcceleration.ToString("F2", CultureInfo.InvariantCulture)
                           + ", turn " +
                           c.m_swimTurnSpeed.ToString("F0", CultureInfo.InvariantCulture) + ", swim depth "
                           + c.m_swimDepth.ToString("F1", CultureInfo.InvariantCulture) + " m");
        }

        if (RuleLog.Due("TamedTrollSpeed.LogSwim:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamedTrollSpeed.LogSwim:0", RuleLog.StatusSeconds,
                $"TamedTrollSpeed.LogSwim: done - want {want} - inputs (c={c})");
        }
    }

    private sealed class Base
    {
        internal float FactorSet;
        internal float Run;
        internal float Speed;
        internal float SwimAccel;
        internal float SwimDepth;
        internal float SwimSpeed;
        internal float SwimTurn;
        internal bool Wading;
        internal float Walk;
    }

    /// D-130: the dedicated swimming update. The game calls UpdateSwimming every physics tick while a character swims;
    /// the prefix sets the tamed troll's swim speed, acceleration and turn speed just before the game uses them (the
    /// animation callback no longer does this).
    // Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollSpeed_SwimUpdate (MIGRATION_DECISIONS
    // A5)
    internal static class SwimUpdate
    {
        internal static void Prefix(Character __instance)
        {
            if (RuleLog.Due("SwimUpdate.Prefix", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SwimUpdate.Prefix", RuleLog.StatusSeconds,
                    $"SwimUpdate.Prefix(__instance={__instance})");
            }

            if (TamedTrollStats.IsTamedTroll(__instance))
            {
                Swim(__instance, true);
            }
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollSpeed_Free (MIGRATION_DECISIONS A5)
    internal static class Free
    {
        private const float LogPause = 5f;

        internal static void Postfix(CharacterAnimEvent __instance)
        {
            Character c = EventCharacter(__instance);
            if (c != null)
            {
                if (TamedTrollStats.IsTamedTroll(c))
                {
                    ApplyFree(__instance, c);
                }
                else if (Bases.ContainsKey(c.gameObject.GetInstanceID()))
                {
                    Movement(c, 1f); // no longer tamed / mod off: vanilla again
                    Swim(c, false);
                }
                else
                {
                    // nothing else to do for this case
                }
            }

            if (RuleLog.Due("Free.Postfix:491", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Free.Postfix:491", RuleLog.StatusSeconds,
                    $"Free.Postfix: returns - inputs (__instance={__instance}, c={c})");
            }
        }

        // A tamed troll: the movement factor (D-129 WadeFactor in water from WadeDepth, else the tamed factor; D-130
        // swimming is SwimUpdate's) and the animator speed that matches it.
        private static void ApplyFree(CharacterAnimEvent instance, Character c)
        {
            float f = Wade(c, FactorOf(c));
            Movement(c, f);
            Animator anim = EventAnimator(instance);
            if (anim != null)
            {
                float was = anim.speed;
                float now = TamingRules.FreeAnimSpeed(was, f);
                if (!Mathf.Approximately(now, was))
                {
                    anim.speed = now;
                }

                if (Time.time >= _nextLog)
                {
                    _nextLog = Time.time + LogPause;
                    ModLog.Verbose("TamedTrollSpeed: " + TrollTaming.Tag(c) + " animator speed "
                                   + was.ToString("F3", CultureInfo.InvariantCulture) +
                                   " -> " + now.ToString("F3", CultureInfo.InvariantCulture) + " (factor "
                                   + f.ToString("F2", CultureInfo.InvariantCulture) + ", real speed " +
                                   c.GetVelocity().magnitude.ToString("F1", CultureInfo.InvariantCulture)
                                   + " m/s, attack " + c.InAttack() + ")");
                }
            }

            if (RuleLog.Due("Free.ApplyFree:491", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Free.ApplyFree:491", RuleLog.StatusSeconds,
                    $"Free.ApplyFree: returns - factor {f}, anim {anim}");
            }
        }
    }
}
