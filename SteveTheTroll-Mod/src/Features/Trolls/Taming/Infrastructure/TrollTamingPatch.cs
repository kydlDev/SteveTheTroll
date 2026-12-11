using System;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Taming.Infrastructure;

/// <summary>
///     T-008a: Tameable.TamingUpdate (InvokeRepeating, owner of the ZDO only) is replaced for the game's Troll: no
///     food, no "not alerted" condition (D-038: the troll fights normally while it is tamed); the time counts down
///     while a slipper wearer is within TameRange (TamingRules). A wearer whose own tamed troll is within OwnTrollRange
///     calls that troll instead (it follows the wearer). Every other tameable creature keeps the vanilla code.
///     GetStatusString: a wild troll shows "taming" instead of "hungry".
/// </summary>
internal static class TrollTamingPatch
{
    // m_tameDeltaTime is a CONST (3 s in 1.0.20, Cecil: literal) - no field ref possible (TEST-012 / TEST-014 crashed
    // on FieldRefAccess and StaticFieldRefAccess). Read its constant value once; 3 s if the game ever changes it to
    // something unreadable.
    private const float FallbackTick = 3f;

    /// D-058: set in the player's custom data after the first troll this character tamed (big "is coming!" only once).
    internal const string FirstTameKey = "stevethetroll_first_tame";

    private const float DiagEverySeconds = 5f;

    private static readonly AccessTools.FieldRef<Tameable, Character> TCharacter =
        AccessTools.FieldRefAccess<Tameable, Character>("m_character");

    internal static readonly AccessTools.FieldRef<Tameable, MonsterAI> TAI =
        AccessTools.FieldRefAccess<Tameable, MonsterAI>("m_monsterAI");

    private static readonly AccessTools.FieldRef<Tameable, ZNetView> TView =
        AccessTools.FieldRefAccess<Tameable, ZNetView>("m_nview");

    private static readonly float TickSeconds = ReadTick();

    private static readonly Func<Tameable, float> GetRemaining =
        AccessTools.MethodDelegate<Func<Tameable, float>>(AccessTools.Method(typeof(Tameable), "GetRemainingTime"));

    private static readonly Action<Tameable> DoTame =
        AccessTools.MethodDelegate<Action<Tameable>>(AccessTools.Method(typeof(Tameable), "Tame"));

    private static float _nextDiag;

    private static float ReadTick()
    {
        FieldInfo f = AccessTools.Field(typeof(Tameable), "m_tameDeltaTime");
        try
        {
            object v = null;
            if (f != null && f.IsLiteral)
            {
                v = f.GetRawConstantValue();
            }
            else if (f != null && f.IsStatic)
            {
                v = f.GetValue(null);
            }

            float tick = v is float x && x > 0f ? x : FallbackTick;
            string fieldKind = "instance";
            if (f != null && f.IsLiteral)
            {
                fieldKind = "const";
            }
            else if (f != null && f.IsStatic)
            {
                fieldKind = "static";
            }

            ModLog.Verbose("TrollTamingPatch: m_tameDeltaTime " +
                           (f == null ? "not found" : fieldKind + " = " + v) +
                           " -> tick " + tick + " s");
            {
                float readTick = tick;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch.ReadTick:69", 2d))
                {
                    ModLog.Every("TrollTamingPatch.ReadTick:69", 2d,
                        $"TrollTamingPatch.ReadTick: returns {readTick} (line 69)");
                }

                return readTick;
            }
        }
        catch (InvalidOperationException e)
        {
            ModLog.Warn(
                "TrollTamingPatch: m_tameDeltaTime unreadable (" + e.GetType().FullName + ": " + e.Message +
                ") - tick " + FallbackTick + " s");
            {
                float fallbackTick = FallbackTick;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch.ReadTick:75", 2d))
                {
                    ModLog.Every("TrollTamingPatch.ReadTick:75", 2d,
                        $"TrollTamingPatch.ReadTick: returns {fallbackTick} (line 75)");
                }

                return fallbackTick;
            }
        }
    }

    /// For the in-game test Startup_TamingReflection: touching this runs the type initializer (all reflection lookups).
    /// Expected outcome: "tick N s" with the game's tick interval (> 0).
    internal static string SelfCheck()
    {
        float dt = TickSeconds;
        bool ok = dt > 0f && GetRemaining != null && DoTame != null;
        ModLog.Verbose("TrollTamingPatch: self check tick " + dt + " s, delegates " + (GetRemaining != null) + "/" +
                       (DoTame != null));
        return (ok ? "PASS: " : "FAIL: ") + "tick " + dt + " s, GetRemainingTime " + (GetRemaining != null) +
               ", Tame " + (DoTame != null);
    }

    // One taming tick of one troll (this client owns its ZDO).
    private static void Tick(Tameable t)
    {
        if (t != null && ModLog.IsDue("TrollTamingPatch.status", 10d))
        {
            ModLog.Every("TrollTamingPatch.status", 10d,
                "TrollTamingPatch: taming tick of " + t.name + ", tamed " +
                (TCharacter(t) != null && TCharacter(t).IsTamed()));
        }

        ZNetView nview = TView(t);
        Character troll = TCharacter(t);
        if (nview == null || !nview.IsValid() || !nview.IsOwner() || troll == null || troll.IsDead())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch.Tick:103", 2d))
                {
                    ModLog.Every("TrollTamingPatch.Tick:103", 2d,
                        $"TrollTamingPatch.Tick: returns (line 103) - inputs (t={t})");
                }

                return;
            }
        }

        bool diag = Time.time >= _nextDiag;
        if (troll.IsTamed())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch.Tick:109", 2d))
                {
                    ModLog.Every("TrollTamingPatch.Tick:109", 2d,
                        $"TrollTamingPatch.Tick: returns (line 109) - inputs (t={t})");
                }

                return;
            } // D-145: a tamed troll needs no diagnostic (it was 179 lines per test run)
        }

        if (!Mathf.Approximately(t.m_tamingTime, ModSettings.TameSeconds.Value))
        {
            ModLog.Verbose("TrollTamingPatch: " + TrollTaming.Tag(troll) + " taming time " + t.m_tamingTime + " -> " +
                           ModSettings.TameSeconds.Value + " s (Tunable changed)");
            t.m_tamingTime = ModSettings.TameSeconds.Value;
        }

        float wearerDist;
        Player wearer = TrollTaming.NearestWearer(troll.transform.position, out wearerDist);
        float ownDist;
        Character own = TrollTaming.OwnTroll(wearer, out ownDist);
        int ownNear = TrollTaming.OwnTrollCount(wearer, ModSettings.OwnTrollRange.Value);
        int limit = TrollTaming.TrollLimit(wearer);
        TamingRules.Step step = TamingRules.DecideWildLimit(wearerDist, ModSettings.TameRange.Value, ownNear, limit);
        // D-123: at most GlobalTameCap (15) living tamed trolls per player in total (known for the local player:
        // TrollRegistry)
        if (step == TamingRules.Step.CountDown && wearer == Player.m_localPlayer &&
            !BreakRules.MayTameMore(TrollRegistry.LivingCount(), ModSettings.GlobalTameCap.Value))
        {
            if (diag)
            {
                Diag(troll,
                    "wild - " + wearer.GetPlayerName() + " already has " + TrollRegistry.LivingCount() +
                    " living tamed trolls (cap " + ModSettings.GlobalTameCap.Value + ")");
            }

            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch.Tick:137", 2d))
                {
                    ModLog.Every("TrollTamingPatch.Tick:137", 2d,
                        $"TrollTamingPatch.Tick: returns (line 137) - inputs (t={t})");
                }

                return;
            }
        }

        float before = GetRemaining(t);
        if (diag)
        {
            Diag(troll, "wild, nearest wearer " + (wearer != null ? wearer.GetPlayerName() : "none") + " at " +
                        wearerDist.ToString("F1") + " m (range "
                        + ModSettings.TameRange.Value + "), own tamed troll " + (own != null ? own.name : "none") +
                        " at " + ownDist.ToString("F1") + " m (limit "
                        + ModSettings.OwnTrollRange.Value + " m: " + ownNear + " of " + limit + " allowed), left " +
                        before.ToString("F1") + " s (" + TamingRules.Percent(before, t.m_tamingTime) + " %), step " +
                        step);
        }

        if (step == TamingRules.Step.CallOwnTroll)
        {
            CallTroll(own, wearer);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch.Tick:155", 2d))
                {
                    ModLog.Every("TrollTamingPatch.Tick:155", 2d,
                        $"TrollTamingPatch.Tick: returns (line 155) - inputs (t={t})");
                }

                return;
            }
        }

        if (step != TamingRules.Step.CountDown)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch.Tick:160", 2d))
                {
                    ModLog.Every("TrollTamingPatch.Tick:160", 2d,
                        $"TrollTamingPatch.Tick: returns (line 160) - inputs (t={t})");
                }

                return;
            }
        }

        float left = TamingRules.CountDown(before, TickSeconds);
        nview.GetZDO().Set(ZDOVars.s_tameTimeLeft, left);
        float stored = GetRemaining(t);
        ModLog.Check("TrollTamingPatch: " + TrollTaming.Tag(troll) + " stored taming time", stored, left, 0.01, "s");
        ModLog.Verbose("TrollTamingPatch: " + TrollTaming.Tag(troll) + " taming by " + wearer.GetPlayerName() + " at " +
                       wearerDist.ToString("F1") + " m: " + before.ToString("F1") + " -> " + left.ToString("F1") +
                       " s left");
        if (!TamingRules.Done(left))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch.Tick:172", 2d))
                {
                    ModLog.Every("TrollTamingPatch.Tick:172", 2d,
                        $"TrollTamingPatch.Tick: returns (line 172) - inputs (t={t})");
                }

                return;
            }
        }

        bool owned = TrollTaming.SetOwner(troll, wearer);
        string id = TrollRegistry.IdOf(troll); // D-043: our id for the F6 lists
        string name = TrollRegistry.NameFor(troll);
        t.SetText(name); // D-044: Steve N (club) / Spencer N - before Tame, so every message uses it
        string baseName = name.Contains(" ") ? name.Substring(0, name.LastIndexOf(' ')) : name;
        DoTame(t);
        // D-047 / D-048: "Steve is coming!" (green, left) for the tamer when this is the tamer's client D-058: the very
        // first troll a player tames: the message big in the middle of the screen (once per character)
        if (wearer == Player.m_localPlayer)
        {
            bool first = !wearer.m_customData.ContainsKey(FirstTameKey);
            if (first)
            {
                wearer.m_customData[FirstTameKey] = "1";
                Notify.Big(Loc.T("stevethetroll_troll_coming", baseName), Notify.Kind.Good);
            }
            else
            {
                Notify.Show(Loc.T("stevethetroll_troll_coming", baseName), Notify.Kind.Good);
            }
        }
        else
        {
            ModLog.Verbose("TrollTamingPatch: tamer " + wearer.GetPlayerName() +
                           " is on another client - no 'is coming' message here");
        }

        ModLog.Info("TrollTamingPatch: " + TrollTaming.Tag(troll) + " tamed by " + wearer.GetPlayerName() + " as '" +
                    name + "' (owner set " + owned + ", tamed " + troll.IsTamed() + ")");
        ModLog.Check("TrollTamingPatch: " + TrollTaming.Tag(troll) + " tamed after the countdown",
            troll.IsTamed() ? 1 : 0, 1, 0, "");
        TamedTrollStats.Refresh(troll); // D-042: x3 health from now on
        ModLog.Verbose("TrollTamingPatch: " + TrollTaming.Tag(troll) + " item set kept: '" +
                       TrollSpawnBoost.Remember(troll) + "' (D-063)");
        TrollArrival.Begin(troll, wearer); // D-043: walk to the tamer, then wait for orders
        ModLog.Verbose("TrollTamingPatch: " + TrollTaming.Tag(troll) + " id " + id + ", walking to " +
                       wearer.GetPlayerName());
    }

    // D-037: the wearer's own tamed troll walks to the wearer (follows) instead of a second taming. Only the troll's
    // ZDO owner may steer it.
    private static void CallTroll(Character own, Player wearer)
    {
        MonsterAI ai = own != null ? own.GetComponent<MonsterAI>() : null;
        ZNetView view = own != null ? own.GetComponent<ZNetView>() : null;
        if (ai == null || wearer == null)
        {
            ModLog.VerboseWarn("TrollTamingPatch: cannot call the own troll (ai " + (ai != null) + ", wearer " +
                               (wearer != null) + ")");
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch.CallTroll:223", 2d))
                {
                    ModLog.Every("TrollTamingPatch.CallTroll:223", 2d,
                        $"TrollTamingPatch.CallTroll: returns (line 223) - inputs (own={own}, wearer={wearer})");
                }

                return;
            }
        }

        if (ai.GetFollowTarget() == wearer.gameObject)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch.CallTroll:228", 2d))
                {
                    ModLog.Every("TrollTamingPatch.CallTroll:228", 2d,
                        $"TrollTamingPatch.CallTroll: returns (line 228) - inputs (own={own}, wearer={wearer})");
                }

                return;
            }
        }

        if (view == null || !view.IsValid() || !view.IsOwner())
        {
            ModLog.Verbose("TrollTamingPatch: own troll " + TrollTaming.Tag(own) +
                           " is owned by another client - it is called on that client");
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTamingPatch.CallTroll:235", 2d))
                {
                    ModLog.Every("TrollTamingPatch.CallTroll:235", 2d,
                        $"TrollTamingPatch.CallTroll: returns (line 235) - inputs (own={own}, wearer={wearer})");
                }

                return;
            }
        }

        ai.SetFollowTarget(wearer.gameObject);
        TrollFollowTimeout.Touch(own);
        ModLog.Info("TrollTamingPatch: " + wearer.GetPlayerName() + " already has a tamed troll (" +
                    TrollTaming.Tag(own) + ") - no second taming, it now follows the wearer");
        ModLog.Check("TrollTamingPatch: called troll follows the wearer",
            ai.GetFollowTarget() == wearer.gameObject ? 1 : 0, 1, 0, "");
    }

    private static void Diag(Character troll, string what)
    {
        _nextDiag = Time.time + DiagEverySeconds;
        ModLog.Verbose("TrollTamingPatch: " + TrollTaming.Tag(troll) + " at " +
                       troll.transform.position.ToString("F0") + " " + what);
    }

    // Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TrollTamingPatch_TamingUpdate (MIGRATION_DECISIONS
    // A5)
    internal static class TamingUpdate
    {
        internal static bool Prefix(Tameable __instance)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TamingUpdate.Prefix", 2d))
            {
                ModLog.Every("TamingUpdate.Prefix", 2d, $"TamingUpdate.Prefix(__instance={__instance})");
            }

            if (!TrollTaming.IsTroll(__instance))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("TamingUpdate.Prefix:260", 2d))
                    {
                        ModLog.Every("TamingUpdate.Prefix:260", 2d,
                            $"TamingUpdate.Prefix: returns true (line 260) - inputs (__instance={__instance})");
                    }

                    return true;
                } // vanilla for every other creature
            }

            if (ModSettings.On)
            {
                Tick(__instance);
            }

            {
                if (RuleLog.IsOn() && ModLog.IsDue("TamingUpdate.Prefix:268", 2d))
                {
                    ModLog.Every("TamingUpdate.Prefix:268", 2d,
                        $"TamingUpdate.Prefix: returns false (line 268) - inputs (__instance={__instance})");
                }

                return false;
            }
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TrollTamingPatch_StatusString (MIGRATION_DECISIONS
    // A5)
    internal static class StatusString
    {
        internal static void Postfix(Tameable __instance, ref string __result)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("StatusString.Postfix", 2d))
            {
                ModLog.Every("StatusString.Postfix", 2d,
                    $"StatusString.Postfix(__instance={__instance}, __result={__result})");
            }

            // our trolls never eat: no "hungry"; tamed = happy (TEST-015 showed "Tame, Acclimatizing"), wild = taming
            // in progress
            if (__result == "$hud_tamehungry" && TrollTaming.IsTroll(__instance))
            {
                __result = __instance.IsTamed() ? "$hud_tamehappy" : "$hud_tameinprogress";
            }
        }
    }
}
