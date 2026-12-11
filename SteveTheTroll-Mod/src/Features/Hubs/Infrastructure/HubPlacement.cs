using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Presentation.Notifications;
using UnityEngine;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     D-135: the hammer side of the Troll Hub. Unlock: the hub shows in the build menu once the player has had the
///     "Steve The Troll" set bonus active (stored on the character, so it stays). Placement: refused with a message
///     when the player has 10 hubs, another hub (anyone's) is closer than 2000 m, or the ground under it is too uneven
///     for the level op (more than 8 m between the highest and lowest point).
/// </summary>
internal static class HubPlacement
{
    internal const string UnlockKey = "stt_hub_unlocked";
    internal const float MaxUneven = 8f;
    private static float _next;

    internal static bool Unlocked(Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.Unlocked", 2d))
        {
            ModLog.Every("HubPlacement.Unlocked", 2d, $"HubPlacement.Unlocked(p={p})");
        }

        {
            bool unlockedResult = p != null && p.m_customData != null && p.m_customData.ContainsKey(UnlockKey);
            if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.Unlocked:28", 2d))
            {
                ModLog.Every("HubPlacement.Unlocked:28", 2d,
                    $"HubPlacement.Unlocked: returns {unlockedResult} (line 28)");
            }

            return unlockedResult;
        }
    }

    private static bool SetActive(Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.SetActive", 2d))
        {
            ModLog.Every("HubPlacement.SetActive", 2d, $"HubPlacement.SetActive(p={p})");
        }

        int h = CostumeItems.SetEffectHash;
        {
            bool setActive = p != null && h != 0 && p.GetSEMan() != null && p.GetSEMan().HaveStatusEffect(h);
            if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.SetActive:35", 2d))
            {
                ModLog.Every("HubPlacement.SetActive:35", 2d,
                    $"HubPlacement.SetActive: returns {setActive} (line 35)");
            }

            return setActive;
        }
    }

    /// Plugin.Update, every 2 s: the first time the set bonus is active the hub is unlocked. Expected outcome: true
    /// when it was unlocked now.
    internal static bool Tick()
    {
        if (Time.time < _next || !ModSettings.HubsOn)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.Tick:43", 2d))
                {
                    ModLog.Every("HubPlacement.Tick:43", 2d,
                        $"HubPlacement.Tick: returns false (line 43) (tick {Environment.TickCount})");
                }

                return false;
            }
        }

        _next = Time.time + 2f;
        Player p = Player.m_localPlayer;
        if (p == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.Tick:50", 2d))
                {
                    ModLog.Every("HubPlacement.Tick:50", 2d,
                        $"HubPlacement.Tick: returns false (line 50) (tick {Environment.TickCount})");
                }

                return false;
            }
        }

        bool now = false;
        if (!Unlocked(p))
        {
            if (!HubUnlockRules.ShouldUnlock(false, SetActive(p)))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.Tick:58", 2d))
                    {
                        ModLog.Every("HubPlacement.Tick:58", 2d,
                            $"HubPlacement.Tick: returns false (line 58) (tick {Environment.TickCount})");
                    }

                    return false;
                }
            }

            p.m_customData[UnlockKey] = "1";
            now = true;
            ModLog.Info("HubPlacement: the set bonus is active for the first time - Troll Hub unlocked for " +
                        p.GetPlayerName());
        }

        // the game's own "new piece" popup (also for a character that unlocked the hub before this was added)
        if (!PieceLearning.Learn(p, HubData.PrefabName) && now && !PieceLearning.KnowsPiece(p, HubPiece()))
        {
            Notify.Show(Loc.T("stevethetroll_hub_msg_unlocked"), Notify.Kind.Good);
        }

        {
            bool tickResult = now;
            if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.Tick:73", 2d))
            {
                ModLog.Every("HubPlacement.Tick:73", 2d, $"HubPlacement.Tick: returns {tickResult} (line 73)");
            }

            return tickResult;
        }
    }

    private static Piece HubPiece()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.HubPiece", 2d))
        {
            ModLog.Every("HubPlacement.HubPiece", 2d, $"HubPlacement.HubPiece: entered (tick {Environment.TickCount})");
        }

        GameObject go = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(HubData.PrefabName) : null;
        {
            Piece hubPiece = go != null ? go.GetComponent<Piece>() : null;
            if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.HubPiece:80", 2d))
            {
                ModLog.Every("HubPlacement.HubPiece:80", 2d,
                    $"HubPlacement.HubPiece: returns {hubPiece} (line 80)");
            }

            return hubPiece;
        }
    }

    private static bool IsHub(Piece piece)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.IsHub", 2d))
        {
            ModLog.Every("HubPlacement.IsHub", 2d, $"HubPlacement.IsHub(piece={piece})");
        }

        {
            bool isHubResult = piece != null && HubUnlockRules.IsHub(piece.gameObject.name, HubData.PrefabName);
            if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.IsHub:86", 2d))
            {
                ModLog.Every("HubPlacement.IsHub:86", 2d, $"HubPlacement.IsHub: returns {isHubResult} (line 86)");
            }

            return isHubResult;
        }
    }

    /// Height difference of the ground under the hub's footprint (9 x 9 samples). Expected outcome: metres.
    internal static float Uneven(Vector3 at)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.Uneven", 2d))
        {
            ModLog.Every("HubPlacement.Uneven", 2d, $"HubPlacement.Uneven(at={at})");
        }

        ZoneSystem zs = ZoneSystem.instance;
        if (zs == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.Uneven:96", 2d))
                {
                    ModLog.Every("HubPlacement.Uneven:96", 2d,
                        $"HubPlacement.Uneven: returns 0f (line 96) - inputs (at={at})");
                }

                return 0f;
            }
        }

        float lo = float.MaxValue, hi = float.MinValue;
        for (int ix = -4; ix <= 4; ix++)
        {
            for (int iz = -4; iz <= 4; iz++)
            {
                float h;
                if (!zs.GetGroundHeight(at + new Vector3(ix, 0f, iz) * (HubData.Radius / 4f), out h))
                {
                    continue;
                }

                lo = Mathf.Min(lo, h);
                hi = Mathf.Max(hi, h);
            }
        }

        {
            float unevenResult = hi >= lo ? hi - lo : 0f;
            if (RuleLog.IsOn() && ModLog.IsDue("HubPlacement.Uneven:113", 2d))
            {
                ModLog.Every("HubPlacement.Uneven:113", 2d, $"HubPlacement.Uneven: returns {unevenResult} (line 113)");
            }

            return unevenResult;
        }
    }

    // Harmony hook: src/Integrations/Harmony/HubsPatches.cs, HubPlacement_Visible (MIGRATION_DECISIONS A5)
    internal static class Visible
    {
        internal static void Postfix(Player __instance, Piece piece, Player.RequirementMode mode, ref bool __result)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Visible.Postfix", 2d))
            {
                ModLog.Every("Visible.Postfix", 2d,
                    $"Visible.Postfix(__instance={__instance}, piece={piece}, mode={mode}, __result={__result})");
            }

            // not in the build menu before the set bonus has been active once (the game's material rule would show it
            // earlier);
            // once unlocked, known materials are not required to SEE it
            bool isHub = IsHub(piece);
            __result = HubUnlockRules.KnownAnswer(__result, isHub, mode == Player.RequirementMode.IsKnown,
                isHub && Unlocked(__instance));
        }
    }

    // Harmony hook: src/Integrations/Harmony/HubsPatches.cs, HubPlacement_Place (MIGRATION_DECISIONS A5)
    internal static class Place
    {
        internal static bool Prefix(Player __instance, Piece piece, Vector3 pos)
        {
            if (!IsHub(piece))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Place.Prefix:137", 2d))
                    {
                        ModLog.Every("Place.Prefix:137", 2d,
                            $"Place.Prefix: returns true (line 137) - inputs (__instance={__instance}, " +
                            $"piece={piece}, pos={pos})");
                    }

                    return true;
                }
            }

            string refuse = null;
            float nearest;
            HubRules.Verdict verdict = HubRegistry.CanBuild(__instance.GetPlayerID(), pos, out nearest);
            if (!ModSettings.HubsOn || !Unlocked(__instance))
            {
                refuse = Loc.T("stevethetroll_hub_msg_locked");
            }
            else if (verdict == HubRules.Verdict.TooMany)
            {
                refuse = Loc.T("stevethetroll_hub_msg_toomany", HubRules.MaxHubs.ToString());
            }
            else if (verdict == HubRules.Verdict.TooClose)
            {
                refuse = Loc.T("stevethetroll_hub_msg_tooclose", nearest.ToString("0"),
                    HubRules.MinSpacing.ToString("0"));
            }
            else if (Uneven(pos) > MaxUneven)
            {
                refuse = Loc.T("stevethetroll_hub_msg_uneven");
            }

            if (refuse == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Place.Prefix:163", 2d))
                    {
                        ModLog.Every("Place.Prefix:163", 2d,
                            $"Place.Prefix: returns true (line 163) - inputs (__instance={__instance}, " +
                            $"piece={piece}, pos={pos})");
                    }

                    return true;
                }
            }

            __instance.Message(MessageHud.MessageType.Center, refuse);
            ModLog.Info("HubPlacement: refused - " + refuse);
            return false;
        }
    }
}
