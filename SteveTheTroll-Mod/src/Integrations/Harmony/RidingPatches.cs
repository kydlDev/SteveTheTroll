using HarmonyLib;
using SteveTheTroll.Features.Riding.Infrastructure;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Core;
using KydlCore.Common;
using UnityEngine;

namespace SteveTheTroll.Integrations.Harmony;
// T-213: the Harmony patches of the Riding feature; each only forwards to the feature.

// A ridden troll takes no orders from its own AI: the rider steers it (TrollSaddle).
[HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
internal static class RidingPatch_SkipAi
{
    // D-216 (user 2026-11-10: "I pressed Shift, nothing happened"): this prefix must run BEFORE TrollFarming.Steer (another UpdateAI prefix). Harmony skips the later prefixes only when an
    // earlier one returns false; with the default priority the farming brain ran first on the ridden troll and called Movement.Stop() (move dir 0, SetRun(false)) every tick, wiping what the saddle had just set.
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(MonsterAI __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_SkipAi.Prefix", 2d)) ModLog.Every("RidingPatch_SkipAi.Prefix", 2d, $"RidingPatch_SkipAi.Prefix(__instance={__instance})");
        // performance: this runs for every creature's AI step - nobody rides (the usual case) = no component lookup at all
        if (RideSession.Troll == null)
        {
            { var returnedAt23 = RideSession.Troll == null; if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_SkipAi.Prefix:23", 2d)) ModLog.Every("RidingPatch_SkipAi.Prefix:23", 2d, $"RidingPatch_SkipAi.Prefix: returns {returnedAt23} (line 23)"); return returnedAt23; }
        }

        var c = __instance.GetComponent<Character>();
        { var returnedAt27 = !RideSession.IsRidden(c); if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_SkipAi.Prefix:27", 2d)) ModLog.Every("RidingPatch_SkipAi.Prefix:27", 2d, $"RidingPatch_SkipAi.Prefix: returns {returnedAt27} (line 27)"); return returnedAt27; }
    }
}

// T-213: the alternative interact key mounts / dismounts (RideInteract).
// T-213: the game ends the doodad control on any click / dodge (the Lox saddle has no attacks). The troll's attacks are the mouse buttons here (TrollSaddle reads them), so while a troll is
// ridden the clicks are not passed on to the player (jump still gets you off).
[HarmonyPatch(typeof(Player), nameof(Player.SetControls))]
internal static class RidingPatch_Controls
{
    private static void Prefix(Player __instance, ref bool attack, ref bool attackHold, ref bool secondaryAttack, ref bool secondaryAttackHold, ref bool dodge)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_Controls.Prefix", 2d)) ModLog.Every("RidingPatch_Controls.Prefix", 2d, $"RidingPatch_Controls.Prefix(__instance={__instance}, attack={attack}, attackHold={attackHold}, secondaryAttack={secondaryAttack}, secondaryAttackHold={secondaryAttackHold}, dodge={dodge})");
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
    private static bool Prefix(Tameable __instance, Humanoid user, bool hold, bool alt, ref bool __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_Interact.Prefix", 2d)) ModLog.Every("RidingPatch_Interact.Prefix", 2d, $"RidingPatch_Interact.Prefix(__instance={__instance}, user={user}, hold={hold}, alt={alt}, __result={__result})");
        { var returnedAt57 = RideInteract.Prefix(__instance, user, hold, alt, ref __result); if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_Interact.Prefix:57", 2d)) ModLog.Every("RidingPatch_Interact.Prefix:57", 2d, $"RidingPatch_Interact.Prefix: returns {returnedAt57} (line 57)"); return returnedAt57; }
    }
}

// T-213: the hover prompt of a tamed troll shows "Ride" / "Get off" only when the key would do that.
[HarmonyPatch(typeof(Tameable), nameof(Tameable.GetHoverText))]
internal static class RidingPatch_Hover
{
    private static void Postfix(Tameable __instance, ref string __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_Hover.Postfix", 2d)) ModLog.Every("RidingPatch_Hover.Postfix", 2d, $"RidingPatch_Hover.Postfix(__instance={__instance}, __result={__result})");
        RideInteract.Hover(__instance, ref __result);
    }
}

// T-213: the ride ends when the rider dies, the ridden troll dies, or the rider teleports.
[HarmonyPatch(typeof(Player), "OnDeath")]
internal static class RidingPatch_PlayerDeath
{
    private static void Prefix(Player __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_PlayerDeath.Prefix", 2d)) ModLog.Every("RidingPatch_PlayerDeath.Prefix", 2d, $"RidingPatch_PlayerDeath.Prefix(__instance={__instance})");
        RideSession.End(__instance, SteveTheTroll.Features.Riding.Domain.EndReason.PlayerDied);
    }
}

[HarmonyPatch(typeof(Character), "OnDeath")]
internal static class RidingPatch_TrollDeath
{
    private static void Prefix(Character __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_TrollDeath.Prefix", 2d)) ModLog.Every("RidingPatch_TrollDeath.Prefix", 2d, $"RidingPatch_TrollDeath.Prefix(__instance={__instance})");
        if (RideSession.IsRidden(__instance))
        {
            RideSession.End(Player.m_localPlayer, SteveTheTroll.Features.Riding.Domain.EndReason.TrollDied);
        }
    }
}

[HarmonyPatch(typeof(Player), nameof(Player.TeleportTo))]
internal static class RidingPatch_Teleport
{
    private static void Prefix(Player __instance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_Teleport.Prefix", 2d)) ModLog.Every("RidingPatch_Teleport.Prefix", 2d, $"RidingPatch_Teleport.Prefix(__instance={__instance})");
        RideSession.End(__instance, SteveTheTroll.Features.Riding.Domain.EndReason.Teleported);
    }
}

// T-213 diagnosis: who sets the ridden troll's move direction besides the saddle? Logged (with the caller) while riding, at most once per second.
[HarmonyPatch(typeof(Character), nameof(Character.SetMoveDir))]
internal static class RidingPatch_MoveDirTrace
{
    private static void Prefix(Character __instance, UnityEngine.Vector3 dir)
    {
        if (!RideSession.IsRidden(__instance) || TrollSaddle.Setting)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_MoveDirTrace.Prefix:114", 2d)) ModLog.Every("RidingPatch_MoveDirTrace.Prefix:114", 2d, $"RidingPatch_MoveDirTrace.Prefix: returns (line 114) - inputs (__instance={__instance}, dir={dir})"); return; }
        }

        TrollSaddle.ForeignMoveSets++;
        // T-217 R8: the stack is only walked when the line is due (it was built on every call and thrown away by the rate limit)
        if (!global::KydlCore.Common.ModLog.IsDue("RidingPatch.moveDirTrace", 1d))
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_MoveDirTrace.Prefix:121", 2d)) ModLog.Every("RidingPatch_MoveDirTrace.Prefix:121", 2d, $"RidingPatch_MoveDirTrace.Prefix: returns (line 121) - inputs (__instance={__instance}, dir={dir})"); return; }
        }

        var st = new System.Diagnostics.StackTrace(2, false);
        string who = "";
        for (int i = 0; i < st.FrameCount && i < 5; i++)
        {
            System.Reflection.MethodBase m = st.GetFrame(i).GetMethod();
            who += (i > 0 ? " <- " : "") + m.DeclaringType + "." + m.Name;
        }
        global::KydlCore.Common.ModLog.Every("RidingPatch.moveDirTrace", 1d, $"RidingPatch: the ridden troll's move direction was set to {dir:F2} by {who} ({TrollSaddle.ForeignMoveSets} foreign set(s) since the last count reset; expected 0 - every driver asks RiddenGate first)");
    }
}

// T-213: while a troll is ridden nothing but the saddle may move, turn or swing it: the mod's own farming / recovery / return-home / guard code drives the troll through these
// game methods, and they are switched off for the ridden troll here (one place instead of every caller). The saddle itself sets Character.SetMoveDir / SetLookDir directly.
internal static class RidingBlock
{
    internal static bool Ridden(BaseAI ai)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RidingBlock.Ridden", 2d)) ModLog.Every("RidingBlock.Ridden", 2d, $"RidingBlock.Ridden(ai={ai})");
        // performance: MoveTo / MoveTowards / StopMoving / LookAt / LookTowards of EVERY creature come through here - nobody rides (the usual case) = no component lookup
        if (ai == null || RideSession.Troll == null)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("RidingBlock.Ridden:145", 2d)) ModLog.Every("RidingBlock.Ridden:145", 2d, $"RidingBlock.Ridden: returns false (line 145) - inputs (ai={ai})"); return false; }
        }

        var c = ai.GetComponent<Character>();
        { var returnedAt149 = RideSession.IsRidden(c); if (RuleLog.IsOn() && ModLog.IsDue("RidingBlock.Ridden:149", 2d)) ModLog.Every("RidingBlock.Ridden:149", 2d, $"RidingBlock.Ridden: returns {returnedAt149} (line 149)"); return returnedAt149; }
    }
}

[HarmonyPatch(typeof(BaseAI), "MoveTo")]
internal static class RidingPatch_BlockMoveTo
{
    private static bool Prefix(BaseAI __instance, ref bool __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_BlockMoveTo.Prefix", 2d)) ModLog.Every("RidingPatch_BlockMoveTo.Prefix", 2d, $"RidingPatch_BlockMoveTo.Prefix(__instance={__instance}, __result={__result})");
        if (!RidingBlock.Ridden(__instance))
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_BlockMoveTo.Prefix:161", 2d)) ModLog.Every("RidingPatch_BlockMoveTo.Prefix:161", 2d, $"RidingPatch_BlockMoveTo.Prefix: returns true (line 161) - inputs (__instance={__instance}, __result={__result})"); return true; }
        }

        __result = false;
        { if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_BlockMoveTo.Prefix:165", 2d)) ModLog.Every("RidingPatch_BlockMoveTo.Prefix:165", 2d, $"RidingPatch_BlockMoveTo.Prefix: returns false (line 165) - inputs (__instance={__instance}, __result={__result})"); return false; }
    }
}

[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.MoveTowards))]
internal static class RidingPatch_BlockMoveTowards
{
    private static bool Prefix(BaseAI __instance) => !RidingBlock.Ridden(__instance);
}

[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.StopMoving))]
internal static class RidingPatch_BlockStop
{
    private static bool Prefix(BaseAI __instance) => !RidingBlock.Ridden(__instance);
}

[HarmonyPatch(typeof(BaseAI), "LookAt")]
internal static class RidingPatch_BlockLookAt
{
    private static bool Prefix(BaseAI __instance) => !RidingBlock.Ridden(__instance);
}

[HarmonyPatch(typeof(BaseAI), nameof(BaseAI.LookTowards))]
internal static class RidingPatch_BlockLookTowards
{
    private static bool Prefix(BaseAI __instance) => !RidingBlock.Ridden(__instance);
}

// Swings: only the saddle (the mouse buttons) starts attacks of a ridden troll.
[HarmonyPatch(typeof(Humanoid), nameof(Humanoid.StartAttack))]
internal static class RidingPatch_BlockAttack
{
    private static bool Prefix(Humanoid __instance, ref bool __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_BlockAttack.Prefix", 2d)) ModLog.Every("RidingPatch_BlockAttack.Prefix", 2d, $"RidingPatch_BlockAttack.Prefix(__instance={__instance}, __result={__result})");
        if (TrollSaddle.Attacking || !RideSession.IsRidden(__instance))
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_BlockAttack.Prefix:202", 2d)) ModLog.Every("RidingPatch_BlockAttack.Prefix:202", 2d, $"RidingPatch_BlockAttack.Prefix: returns true (line 202) - inputs (__instance={__instance}, __result={__result})"); return true; }
        }

        __result = false;
        { if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_BlockAttack.Prefix:206", 2d)) ModLog.Every("RidingPatch_BlockAttack.Prefix:206", 2d, $"RidingPatch_BlockAttack.Prefix: returns false (line 206) - inputs (__instance={__instance}, __result={__result})"); return false; }
    }
}

// 2026-11-15 (user): the ridden troll's name tag stays glued to the top of the troll (RideSession.NameTag).
[HarmonyPatch(typeof(Character), nameof(Character.GetTopPoint))]
internal static class RidingPatch_NameTag
{
    private static void Postfix(Character __instance, ref UnityEngine.Vector3 __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_NameTag.Postfix", 2d)) ModLog.Every("RidingPatch_NameTag.Postfix", 2d, $"RidingPatch_NameTag.Postfix(__instance={__instance}, __result={__result})");
        RideSession.NameTag(__instance, ref __result);
    }
}

// User 2026-12-11: a steady camera while riding (RideCamera): no roll with the leaning rider, the head anchor eased in the troll's space.
[HarmonyPatch(typeof(GameCamera), "GetCameraPosition")]
internal static class RidingPatch_Camera
{
    private static void Postfix(float dt, ref Vector3 pos, ref Quaternion rot)
    {
        if (RideSession.Troll == null)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_Camera.Postfix:6", 2d)) ModLog.Every("RidingPatch_Camera.Postfix:6", 2d, $"RidingPatch_Camera.Postfix: returns - nobody rides (dt={dt})"); return; }
        }

        bool steadied = RideCamera.Steady(dt, ref pos, ref rot);
        { if (RuleLog.IsOn() && ModLog.IsDue("RidingPatch_Camera.Postfix:11", 2d)) ModLog.Every("RidingPatch_Camera.Postfix:11", 2d, $"RidingPatch_Camera.Postfix: returns - steadied {steadied}, camera at {pos}"); return; }
    }
}
