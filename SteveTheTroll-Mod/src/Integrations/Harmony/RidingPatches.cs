// RidingPatches.cs - T-213: the Harmony patches of the Riding feature; each only forwards to the feature

using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Riding.Domain;
using SteveTheTroll.Features.Riding.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Integrations.Harmony;
// T-213: the Harmony patches of the Riding feature; each only forwards to the feature.

// A ridden troll takes no orders from its own AI: the rider steers it (TrollSaddle).
[HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
internal static class RidingPatch_SkipAi
{
    // D-216 (user 2026-11-10: "I pressed Shift, nothing happened"): this prefix must run BEFORE TrollFarming.Steer
    // (another UpdateAI prefix). Harmony skips the later prefixes only when an earlier one returns false; with the
    // default priority the farming brain ran first on the ridden troll and called Movement.Stop() (move dir 0,
    // SetRun(false)) every tick, wiping what the saddle had just set.
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(MonsterAI __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_SkipAi.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_SkipAi.Prefix", RuleLog.StatusSeconds, $"RidingPatch_SkipAi.Prefix(__instance={__instance})");
        }

        // performance: this runs for every creature's AI step - nobody rides (the usual case) = no component lookup at
        // all
        if (RideSession.Troll == null)
        {
            bool prefixResult = RideSession.Troll == null;
            if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_SkipAi.Prefix:23", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RidingPatch_SkipAi.Prefix:23", RuleLog.StatusSeconds,
                    $"RidingPatch_SkipAi.Prefix: returns {prefixResult}");
            }

            return prefixResult;
        }

        Character c = __instance.GetComponent<Character>();
        bool prefixValue = !RideSession.IsRidden(c);
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_SkipAi.Prefix:27", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_SkipAi.Prefix:27", RuleLog.StatusSeconds,
                $"RidingPatch_SkipAi.Prefix: returns {prefixValue}");
        }

        return prefixValue;
    }
}

// T-213: the alternative interact key mounts / dismounts (RideInteract). T-213: the game ends the doodad control on any
// click / dodge (the Lox saddle has no attacks). The troll's attacks are the mouse buttons here (TrollSaddle reads
// them), so while a troll is ridden the clicks are not passed on to the player (jump still gets you off).
[HarmonyPatch(typeof(Player), nameof(Player.SetControls))]
internal static class RidingPatch_Controls
{
    internal static void Prefix(Player __instance, ref bool attack, ref bool attackHold, ref bool secondaryAttack,
        ref bool secondaryAttackHold, ref bool dodge)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_Controls.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_Controls.Prefix", RuleLog.StatusSeconds,
                $"RidingPatch_Controls.Prefix(__instance={__instance}, attack={attack}, attackHold={attackHold}, " +
                $"secondaryAttack={secondaryAttack}, secondaryAttackHold={secondaryAttackHold}, dodge={dodge})");
        }

        if (__instance == Player.m_localPlayer && __instance.GetDoodadController() is TrollSaddle)
        {
            attack = false;
            attackHold = false;
            secondaryAttack = false;
            secondaryAttackHold = false;
            dodge = false;
        }
    }
}

[HarmonyPatch(typeof(Tameable), nameof(Tameable.Interact))]
internal static class RidingPatch_Interact
{
    internal static bool Prefix(Tameable __instance, Humanoid user, bool hold, bool alt, ref bool __result)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_Interact.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_Interact.Prefix", RuleLog.StatusSeconds,
                $"RidingPatch_Interact.Prefix(__instance={__instance}, user={user}, hold={hold}, alt={alt}, " +
                $"__result={__result})");
        }

        bool prefixResult = RideInteract.Prefix(__instance, user, hold, alt, ref __result);
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_Interact.Prefix:57", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_Interact.Prefix:57", RuleLog.StatusSeconds,
                $"RidingPatch_Interact.Prefix: returns {prefixResult}");
        }

        return prefixResult;
    }
}

// T-213: the hover prompt of a tamed troll shows "Ride" / "Get off" only when the key would do that.
[HarmonyPatch(typeof(Tameable), nameof(Tameable.GetHoverText))]
internal static class RidingPatch_Hover
{
    internal static void Postfix(Tameable __instance, ref string __result)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_Hover.Postfix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_Hover.Postfix", RuleLog.StatusSeconds,
                $"RidingPatch_Hover.Postfix(__instance={__instance}, __result={__result})");
        }

        RideInteract.Hover(__instance, ref __result);
    }
}

// T-213: the ride ends when the rider dies, the ridden troll dies, or the rider teleports.
[HarmonyPatch(typeof(Player), "OnDeath")]
internal static class RidingPatch_PlayerDeath
{
    internal static void Prefix(Player __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_PlayerDeath.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_PlayerDeath.Prefix", RuleLog.StatusSeconds,
                $"RidingPatch_PlayerDeath.Prefix(__instance={__instance})");
        }

        RideSession.End(__instance, EndReason.PlayerDied);
    }
}

[HarmonyPatch(typeof(Character), "OnDeath")]
internal static class RidingPatch_TrollDeath
{
    internal static void Prefix(Character __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_TrollDeath.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_TrollDeath.Prefix", RuleLog.StatusSeconds,
                $"RidingPatch_TrollDeath.Prefix(__instance={__instance})");
        }

        if (RideSession.IsRidden(__instance))
        {
            RideSession.End(Player.m_localPlayer, EndReason.TrollDied);
        }
    }
}

[HarmonyPatch(typeof(Player), nameof(Player.TeleportTo))]
internal static class RidingPatch_Teleport
{
    internal static void Prefix(Player __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_Teleport.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_Teleport.Prefix", RuleLog.StatusSeconds, $"RidingPatch_Teleport.Prefix(__instance={__instance})");
        }

        RideSession.End(__instance, EndReason.Teleported);
    }
}

// T-213 diagnosis: who sets the ridden troll's move direction besides the saddle? Logged (with the caller) while
// riding, at most once per second.
[HarmonyPatch(typeof(Character), nameof(Character.SetMoveDir))]
internal static class RidingPatch_MoveDirTrace
{
    private const int MostFrames = 5;

    internal static void Prefix(Character __instance, Vector3 dir)
    {
        if (!RideSession.IsRidden(__instance) || TrollSaddle.Setting)
        {
            if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_MoveDirTrace.Prefix:114", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RidingPatch_MoveDirTrace.Prefix:114", RuleLog.StatusSeconds,
                    $"RidingPatch_MoveDirTrace.Prefix: returns - inputs (__instance={__instance}, " +
                    $"dir={dir})");
            }

            return;
        }

        TrollSaddle.ForeignMoveSets++;
        // T-217 R8: the stack is only walked when the line is due (it was built on every call and thrown away by the
        // rate limit)
        if (!ModLog.IsDue("RidingPatch.moveDirTrace", 1d))
        {
            if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_MoveDirTrace.Prefix:121", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RidingPatch_MoveDirTrace.Prefix:121", RuleLog.StatusSeconds,
                    $"RidingPatch_MoveDirTrace.Prefix: returns - inputs (__instance={__instance}, " +
                    $"dir={dir})");
            }

            return;
        }

        var st = new StackTrace(2, false);
        string who = "";
        for (int i = 0; i < st.FrameCount && i < MostFrames; i++)
        {
            MethodBase m = st.GetFrame(i).GetMethod();
            who += (i > 0 ? " <- " : "") + m.DeclaringType + "." + m.Name;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("RidingPatch.moveDirTrace", 1d,
                $"RidingPatch: the ridden troll's move direction was set to {dir:F2} by {who} " +
                $"({TrollSaddle.ForeignMoveSets} foreign set(s) since the last count reset; expected 0 - every " +
                $"driver asks RiddenGate first)");
        }
    }
}

// T-213: while a troll is ridden nothing but the saddle may move, turn or swing it: the mod's own farming / recovery /
// return-home / guard code drives the troll through these game methods, and they are switched off for the ridden troll
// here (one place instead of every caller). The saddle itself sets Character.SetMoveDir / SetLookDir directly.
internal static class RidingBlock
{
    internal static bool Ridden(BaseAI ai)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RidingBlock.Ridden", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingBlock.Ridden", RuleLog.StatusSeconds, $"RidingBlock.Ridden(ai={ai})");
        }

        // performance: MoveTo / MoveTowards / StopMoving / LookAt / LookTowards of EVERY creature come through here -
        // nobody rides (the usual case) = no component lookup
        if (ai == null || RideSession.Troll == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("RidingBlock.Ridden:145", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RidingBlock.Ridden:145", RuleLog.StatusSeconds,
                    $"RidingBlock.Ridden: returns false - inputs (ai={ai})");
            }

            return false;
        }

        Character c = ai.GetComponent<Character>();
        bool isRidden = RideSession.IsRidden(c);
        if (RuleLog.IsOn() && RuleLog.Due("RidingBlock.Ridden:149", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingBlock.Ridden:149", RuleLog.StatusSeconds, $"RidingBlock.Ridden: returns {isRidden}");
        }

        return isRidden;
    }
}

[HarmonyPatch(typeof(BaseAI), "MoveTo")]
internal static class RidingPatch_BlockMoveTo
{
    internal static bool Prefix(BaseAI __instance, ref bool __result)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_BlockMoveTo.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_BlockMoveTo.Prefix", RuleLog.StatusSeconds,
                $"RidingPatch_BlockMoveTo.Prefix(__instance={__instance}, __result={__result})");
        }

        if (!RidingBlock.Ridden(__instance))
        {
            if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_BlockMoveTo.Prefix:161", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RidingPatch_BlockMoveTo.Prefix:161", RuleLog.StatusSeconds,
                    $"RidingPatch_BlockMoveTo.Prefix: returns true - inputs (__instance={__instance}, " +
                    $"__result={__result})");
            }

            return true;
        }

        __result = false;
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_BlockMoveTo.Prefix:165", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_BlockMoveTo.Prefix:165", RuleLog.StatusSeconds,
                $"RidingPatch_BlockMoveTo.Prefix: returns false - inputs (__instance={__instance}, " +
                $"__result={__result})");
        }

        return false;
    }
}

[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.MoveTowards))]
internal static class RidingPatch_BlockMoveTowards
{
    internal static bool Prefix(BaseAI __instance)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RidingPatch_BlockMoveTowards.Prefix", RuleLog.StatusSeconds,
                $"RidingPatch_BlockMoveTowards.Prefix(__instance={__instance})");
        }

        bool prefix2 = !RidingBlock.Ridden(__instance);
        if (RuleLog.IsOn())
        {
            ModLog.Every("RidingPatch_BlockMoveTowards.Prefix:313", RuleLog.StatusSeconds,
                $"RidingPatch_BlockMoveTowards.Prefix: returns {prefix2}");
        }

        return prefix2;
    }
}

[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.StopMoving))]
internal static class RidingPatch_BlockStop
{
    internal static bool Prefix(BaseAI __instance)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RidingPatch_BlockStop.Prefix", RuleLog.StatusSeconds, $"RidingPatch_BlockStop.Prefix(__instance={__instance})");
        }

        bool prefix2 = !RidingBlock.Ridden(__instance);
        if (RuleLog.IsOn())
        {
            ModLog.Every("RidingPatch_BlockStop.Prefix:323", RuleLog.StatusSeconds,
                $"RidingPatch_BlockStop.Prefix: returns {prefix2}");
        }

        return prefix2;
    }
}

[HarmonyPatch(typeof(BaseAI), "LookAt")]
internal static class RidingPatch_BlockLookAt
{
    internal static bool Prefix(BaseAI __instance)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RidingPatch_BlockLookAt.Prefix", RuleLog.StatusSeconds,
                $"RidingPatch_BlockLookAt.Prefix(__instance={__instance})");
        }

        bool prefix2 = !RidingBlock.Ridden(__instance);
        if (RuleLog.IsOn())
        {
            ModLog.Every("RidingPatch_BlockLookAt.Prefix:333", RuleLog.StatusSeconds,
                $"RidingPatch_BlockLookAt.Prefix: returns {prefix2}");
        }

        return prefix2;
    }
}

[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.LookTowards))]
internal static class RidingPatch_BlockLookTowards
{
    internal static bool Prefix(BaseAI __instance)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RidingPatch_BlockLookTowards.Prefix", RuleLog.StatusSeconds,
                $"RidingPatch_BlockLookTowards.Prefix(__instance={__instance})");
        }

        bool prefix2 = !RidingBlock.Ridden(__instance);
        if (RuleLog.IsOn())
        {
            ModLog.Every("RidingPatch_BlockLookTowards.Prefix:343", RuleLog.StatusSeconds,
                $"RidingPatch_BlockLookTowards.Prefix: returns {prefix2}");
        }

        return prefix2;
    }
}

// Swings: only the saddle (the mouse buttons) starts attacks of a ridden troll.
[HarmonyPatch(typeof(Humanoid), nameof(Humanoid.StartAttack))]
internal static class RidingPatch_BlockAttack
{
    internal static bool Prefix(Humanoid __instance, ref bool __result)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_BlockAttack.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_BlockAttack.Prefix", RuleLog.StatusSeconds,
                $"RidingPatch_BlockAttack.Prefix(__instance={__instance}, __result={__result})");
        }

        if (TrollSaddle.Attacking || !RideSession.IsRidden(__instance))
        {
            if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_BlockAttack.Prefix:202", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RidingPatch_BlockAttack.Prefix:202", RuleLog.StatusSeconds,
                    $"RidingPatch_BlockAttack.Prefix: returns true - inputs (__instance={__instance}, " +
                    $"__result={__result})");
            }

            return true;
        }

        __result = false;
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_BlockAttack.Prefix:206", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_BlockAttack.Prefix:206", RuleLog.StatusSeconds,
                $"RidingPatch_BlockAttack.Prefix: returns false - inputs (__instance={__instance}, " +
                $"__result={__result})");
        }

        return false;
    }
}

// 2026-11-15 (user): the ridden troll's name tag stays glued to the top of the troll (RideSession.NameTag).
[HarmonyPatch(typeof(Character), nameof(Character.GetTopPoint))]
internal static class RidingPatch_NameTag
{
    internal static void Postfix(Character __instance, ref Vector3 __result)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_NameTag.Postfix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_NameTag.Postfix", RuleLog.StatusSeconds,
                $"RidingPatch_NameTag.Postfix(__instance={__instance}, __result={__result})");
        }

        RideSession.NameTag(__instance, ref __result);
    }
}

// User 2026-12-11: a steady camera while riding (RideCamera): no roll with the leaning rider, the head anchor eased in
// the troll's space.
[HarmonyPatch(typeof(GameCamera), "GetCameraPosition")]
internal static class RidingPatch_Camera
{
    internal static void Postfix(float dt, ref Vector3 pos, ref Quaternion rot)
    {
        if (RideSession.Troll == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_Camera.Postfix:6", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RidingPatch_Camera.Postfix:6", RuleLog.StatusSeconds,
                    $"RidingPatch_Camera.Postfix: returns - nobody rides (dt={dt})");
            }

            return;
        }

        bool steadied = RideCamera.Steady(dt, ref pos, ref rot);
        if (RuleLog.IsOn() && RuleLog.Due("RidingPatch_Camera.Postfix:11", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RidingPatch_Camera.Postfix:11", RuleLog.StatusSeconds,
                $"RidingPatch_Camera.Postfix: returns - steadied {steadied}, camera at {pos}");
        }
    }
}
