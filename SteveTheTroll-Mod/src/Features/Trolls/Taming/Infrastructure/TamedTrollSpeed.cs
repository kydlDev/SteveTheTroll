using System;
using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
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
///     is free (no attack,
///     no minor action, no emote); the postfix makes that 1 the factor and keeps the movement speeds scaled;
///     - CharacterAnimEvent.Speed: an attack clip's own speed event (scale) becomes scale x factor. D-130 (user
///     2026-10-29): swimming has its own update (Character.UpdateSwimming prefix, every physics tick the game swims the
///     troll), separate from the animation callback, and the troll keeps the fast factor while swimming. A freeze frame
///     (animator speed ~0, the hit pause) is never touched. The owner's animator speed reaches other clients through
///     ZSyncAnimation (s_animationSpeed). Wild trolls and every other creature stay vanilla.
/// </summary>
internal static class TamedTrollSpeed
{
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

        {
            bool selfCheck = EventCharacter != null && EventAnimator != null;
            if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.SelfCheck:51", 2d))
            {
                ModLog.Every("TamedTrollSpeed.SelfCheck:51", 2d,
                    $"TamedTrollSpeed.SelfCheck: returns {selfCheck} (line 51)");
            }

            return selfCheck;
        }
    }

    /// D-135: the factor of THIS troll (Troll Hubs: half speed without a hub within 750 m, x1.5 inside a hub circle).
    private static float FactorOf(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.FactorOf", 2d))
        {
            ModLog.Every("TamedTrollSpeed.FactorOf", 2d, $"TamedTrollSpeed.FactorOf(c={c})");
        }

        {
            float factorOf = RageRules.SpeedFactor(HubSpeed.Factor(c, Factor), TrollRage.IsRaging(c),
                ModSettings.RageSpeedFactor.Value);
            if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.FactorOf:58", 2d))
            {
                ModLog.Every("TamedTrollSpeed.FactorOf:58", 2d,
                    $"TamedTrollSpeed.FactorOf: returns {factorOf} (line 58)");
            }

            return factorOf;
        }
    }

    /// T-217 R7: entries of trolls that no longer exist are dropped when a new troll is added (the table had no removal
    /// path: it grew for the whole session, and a reused instance id would have read another troll's speeds). Expected
    /// outcome: how many entries were dropped (0 below PruneFromCount entries).
    private static int Prune()
    {
        if (Bases.Count < PruneFromCount)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.Prune:69", 2d))
                {
                    ModLog.Every("TamedTrollSpeed.Prune:69", 2d,
                        $"TamedTrollSpeed.Prune: returns 0 (line 69) (tick {Environment.TickCount})");
                }

                return 0;
            }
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
            {
                Base baseOf = b;
                if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.BaseOf:107", 2d))
                {
                    ModLog.Every("TamedTrollSpeed.BaseOf:107", 2d,
                        $"TamedTrollSpeed.BaseOf: returns {baseOf} (line 107)");
                }

                return baseOf;
            }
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
        {
            Base baseOfResult = b;
            if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.BaseOf:126", 2d))
            {
                ModLog.Every("TamedTrollSpeed.BaseOf:126", 2d,
                    $"TamedTrollSpeed.BaseOf: returns {baseOfResult} (line 126)");
            }

            return baseOfResult;
        }
    }

    /// Keeps the instance's movement speeds at vanilla x factor (factor 1 = vanilla; also puts them back when the troll
    /// is no longer tamed). Expected outcome: the run speed now in use equals the vanilla run speed x the factor.
    internal static bool Movement(Character c, float factor)
    {
        if (c == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.Movement:135", 2d))
                {
                    ModLog.Every("TamedTrollSpeed.Movement:135", 2d,
                        $"TamedTrollSpeed.Movement: returns false (line 135) - inputs (c={c}, factor={factor})");
                }

                return false;
            }
        }

        Base b = BaseOf(c);
        if (!Mathf.Approximately(b.FactorSet, factor))
        {
            c.m_speed = b.Speed * factor;
            c.m_walkSpeed = b.Walk * factor;
            c.m_runSpeed = b.Run * factor;
            ModLog.Info("TamedTrollSpeed: " + TrollTaming.Tag(c) + " speed x" + factor.ToString("0.00") + " (was x" +
                        b.FactorSet.ToString("0.00") + "): jog " + c.m_speed.ToString("F1")
                        + ", walk " + c.m_walkSpeed.ToString("F1") + ", run " + c.m_runSpeed.ToString("F1") + " m/s");
            b.FactorSet = factor;
            ModLog.Check("TamedTrollSpeed: " + TrollTaming.Tag(c) + " run speed", c.m_runSpeed, b.Run * factor, 0.001,
                "m/s");
        }

        {
            bool approximately = Mathf.Approximately(c.m_runSpeed, b.Run * factor);
            if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.Movement:152", 2d))
            {
                ModLog.Every("TamedTrollSpeed.Movement:152", 2d,
                    $"TamedTrollSpeed.Movement: returns {approximately} (line 152)");
            }

            return approximately;
        }
    }

    /// D-129: wading state of the troll from the water depth at its feet; logs every change. Expected outcome: the
    /// movement factor to use.
    internal static float Wade(Character c, float tamedFactor)
    {
        Base b;
        if (c == null || !Bases.TryGetValue(c.gameObject.GetInstanceID(), out b))
        {
            {
                float wadeResult = tamedFactor;
                if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.Wade:161", 2d))
                {
                    ModLog.Every("TamedTrollSpeed.Wade:161", 2d,
                        $"TamedTrollSpeed.Wade: returns {wadeResult} (line 161)");
                }

                return wadeResult;
            }
        }

        float depth = c.GetLiquidLevel() - c.transform.position.y;
        bool now = BreakRules.Wading(b.Wading, depth, ModSettings.WadeDepth.Value, c.IsSwimming());
        if (now != b.Wading)
        {
            b.Wading = now;
            ModLog.Info("TamedTrollSpeed: " + TrollTaming.Tag(c) + (now ? " wades" : " out of deep water") +
                        " (water " + depth.ToString("F1") + " m, wade from " +
                        ModSettings.WadeDepth.Value.ToString("F1")
                        + " m, swimming " + c.IsSwimming() + ") -> speed x" + BreakRules
                            .MoveFactor(now || c.IsSwimming(), tamedFactor, ModSettings.WadeFactor.Value)
                            .ToString("0.00"));
        }

        // D-130: keep the wade factor while the game has the troll swimming too (no drop to the tamed factor at the
        // swim edge: the legs and the ground speed stay fast, the troll leaves the water already at speed).
        {
            float moveFactor =
                BreakRules.MoveFactor(now || c.IsSwimming(), tamedFactor, ModSettings.WadeFactor.Value);
            if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.Wade:179", 2d))
            {
                ModLog.Every("TamedTrollSpeed.Wade:179", 2d,
                    $"TamedTrollSpeed.Wade: returns {moveFactor} (line 179)");
            }

            return moveFactor;
        }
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
        if (c == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.Swim:193", 2d))
                {
                    ModLog.Every("TamedTrollSpeed.Swim:193", 2d,
                        $"TamedTrollSpeed.Swim: returns 0f (line 193) - inputs (c={c}, tamed={tamed})");
                }

                return 0f;
            }
        }

        Base b;
        if (!tamed)
        {
            if (!Bases.TryGetValue(c.gameObject.GetInstanceID(), out b))
            {
                {
                    float swimResult = c.m_swimSpeed;
                    if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.Swim:201", 2d))
                    {
                        ModLog.Every("TamedTrollSpeed.Swim:201", 2d,
                            $"TamedTrollSpeed.Swim: returns {swimResult} (line 201)");
                    }

                    return swimResult;
                }
            }

            c.m_swimSpeed = b.SwimSpeed;
            c.m_swimDepth = b.SwimDepth;
            c.m_swimAcceleration = b.SwimAccel;
            c.m_swimTurnSpeed = b.SwimTurn;
            {
                float m_swimSpeedResult = c.m_swimSpeed;
                if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.Swim:208", 2d))
                {
                    ModLog.Every("TamedTrollSpeed.Swim:208", 2d,
                        $"TamedTrollSpeed.Swim: returns {m_swimSpeedResult} (line 208)");
                }

                return m_swimSpeedResult;
            }
        }

        b = BaseOf(c);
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

        float want = BreakRules.SwimSpeed(b.SwimSpeed, b.Run, ModSettings.SwimRunFactor.Value, player != null, playerSpeed,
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

        if (Time.time >= _nextSwimLog)
        {
            _nextSwimLog = Time.time + 5f;
            ModLog.Verbose("TamedTrollSpeed: " + TrollTaming.Tag(c) + " swims at " + want.ToString("F1") +
                           " m/s, real " + c.GetVelocity().magnitude.ToString("F1") + " m/s (vanilla swim " +
                           b.SwimSpeed.ToString("F1")
                           + ", run " + b.Run.ToString("F1") + ", following " + (player != null
                               ? player.GetPlayerName() + " at " + playerSpeed.ToString("F1") + " m/s, " +
                                 distance.ToString("F1") + " m away"
                               : "nobody")
                           + "), acceleration " + c.m_swimAcceleration.ToString("F2") + ", turn " +
                           c.m_swimTurnSpeed.ToString("F0") + ", swim depth " + c.m_swimDepth.ToString("F1") + " m");
        }

        {
            float m_swimSpeedValue = c.m_swimSpeed;
            if (RuleLog.IsOn() && ModLog.IsDue("TamedTrollSpeed.Swim:257", 2d))
            {
                ModLog.Every("TamedTrollSpeed.Swim:257", 2d,
                    $"TamedTrollSpeed.Swim: returns {m_swimSpeedValue} (line 257)");
            }

            return m_swimSpeedValue;
        }
    }

    private sealed class Base
    {
        public float Speed, Walk, Run, FactorSet, SwimSpeed, SwimDepth, SwimAccel, SwimTurn;
        public bool Wading;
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
            if (RuleLog.IsOn() && ModLog.IsDue("SwimUpdate.Prefix", 2d))
            {
                ModLog.Every("SwimUpdate.Prefix", 2d, $"SwimUpdate.Prefix(__instance={__instance})");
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
        internal static void Postfix(CharacterAnimEvent __instance)
        {
            Character c = EventCharacter(__instance);
            if (c == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Free.Postfix:289", 2d))
                    {
                        ModLog.Every("Free.Postfix:289", 2d,
                            $"Free.Postfix: returns (line 289) - inputs (__instance={__instance})");
                    }

                    return;
                }
            }

            bool tamed = TamedTrollStats.IsTamedTroll(c);
            if (!tamed)
            {
                if (Bases.ContainsKey(c.gameObject.GetInstanceID()))
                {
                    Movement(c, 1f);
                    Swim(c, false);
                } // no longer tamed / mod off: vanilla again

                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Free.Postfix:301", 2d))
                    {
                        ModLog.Every("Free.Postfix:301", 2d,
                            $"Free.Postfix: returns (line 301) - inputs (__instance={__instance})");
                    }

                    return;
                }
            }

            float f = Wade(c, FactorOf(c)); // D-129: WadeFactor x in water from WadeDepth, else the tamed factor
            Movement(c, f); // D-130: swimming is handled by SwimUpdate, not here
            Animator anim = EventAnimator(__instance);
            if (anim == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Free.Postfix:309", 2d))
                    {
                        ModLog.Every("Free.Postfix:309", 2d,
                            $"Free.Postfix: returns (line 309) - inputs (__instance={__instance})");
                    }

                    return;
                }
            }

            float was = anim.speed;
            float now = TamingRules.FreeAnimSpeed(was, f);
            if (!Mathf.Approximately(now, was))
            {
                anim.speed = now;
            }

            if (Time.time >= _nextLog)
            {
                _nextLog = Time.time + 5f;
                ModLog.Verbose("TamedTrollSpeed: " + TrollTaming.Tag(c) + " animator speed " + was.ToString("F3") +
                               " -> " + now.ToString("F3") + " (factor " + f.ToString("F2") + ", real speed " +
                               c.GetVelocity().magnitude.ToString("F1") + " m/s, attack " + c.InAttack() + ")");
            }
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TamedTrollSpeed_AttackClip (MIGRATION_DECISIONS
    // A5)
    internal static class AttackClip
    {
        internal static void Postfix(CharacterAnimEvent __instance, float speedScale)
        {
            Character c = EventCharacter(__instance);
            if (!TamedTrollStats.IsTamedTroll(c))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("AttackClip.Postfix:337", 2d))
                    {
                        ModLog.Every("AttackClip.Postfix:337", 2d,
                            $"AttackClip.Postfix: returns (line 337) - inputs (__instance={__instance}, " +
                            $"speedScale={speedScale})");
                    }

                    return;
                }
            }

            Animator anim = EventAnimator(__instance);
            if (anim == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("AttackClip.Postfix:343", 2d))
                    {
                        ModLog.Every("AttackClip.Postfix:343", 2d,
                            $"AttackClip.Postfix: returns (line 343) - inputs (__instance={__instance}, " +
                            $"speedScale={speedScale})");
                    }

                    return;
                }
            }

            anim.speed = TamingRules.AttackAnimSpeed(speedScale, FactorOf(c));
            ModLog.Verbose("TamedTrollSpeed: " + TrollTaming.Tag(c) + " attack clip speed " +
                           speedScale.ToString("F2") + " -> " + anim.speed.ToString("F2"));
        }
    }
}
