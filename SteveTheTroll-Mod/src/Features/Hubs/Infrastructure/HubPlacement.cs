// HubPlacement.cs - D-135: the hammer side of the Troll Hub. Unlock: the hub shows in the build menu once ...

using System.Globalization;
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
    private const float SamplesPerSide = 4f;
    private const int SampleSteps = 4;
    private const float CheckSeconds = 2f;

    internal const string UnlockKey = "stt_hub_unlocked";
    internal const float MaxUneven = 8f;
    private static float _next;

    internal static bool Unlocked(Player p)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.Unlocked", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.Unlocked", RuleLog.StatusSeconds, $"HubPlacement.Unlocked(p={p})");
        }

        bool unlockedResult = p != null && p.m_customData != null && p.m_customData.ContainsKey(UnlockKey);
        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.Unlocked:39", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.Unlocked:39", RuleLog.StatusSeconds,
                $"HubPlacement.Unlocked: returns {unlockedResult}");
        }

        return unlockedResult;
    }

    private static bool SetActive(Player p)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.SetActive", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.SetActive", RuleLog.StatusSeconds, $"HubPlacement.SetActive(p={p})");
        }

        int h = CostumeItems.SetEffectHash;
        bool setActive = p != null && h != 0 && p.GetSEMan() != null && p.GetSEMan().HaveStatusEffect(h);
        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.SetActive:59", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.SetActive:59", RuleLog.StatusSeconds,
                $"HubPlacement.SetActive: returns {setActive}");
        }

        return setActive;
    }

    /// Plugin.Update, every 2 s: the first time the set bonus is active the hub is unlocked. Expected outcome: true
    /// when it was unlocked now.
    internal static bool Tick()
    {
        bool now = false;
        if (Time.time >= _next && ModSettings.HubsOn)
        {
            _next = Time.time + CheckSeconds;
            Player p = Player.m_localPlayer;
            if (p != null)
            {
                now = Unlock(p);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.Tick:83", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.Tick:83", RuleLog.StatusSeconds,
                $"HubPlacement.Tick: returns {now} (tick {Environment.TickCount})");
        }

        return now;
    }

    // Unlocks the hub the first time the set bonus is active and shows the game's "new piece" popup. Expected outcome:
    // true when the hub was unlocked just now.
    private static bool Unlock(Player p)
    {
        bool now = false;
        bool go = true;
        if (!Unlocked(p))
        {
            go = HubUnlockRules.ShouldUnlock(false, SetActive(p));
            if (go)
            {
                p.m_customData[UnlockKey] = "1";
                now = true;
                ModLog.Info("HubPlacement: the set bonus is active for the first time - Troll Hub unlocked for " +
                            p.GetPlayerName());
            }
        }

        // the game's own "new piece" popup (also for a character that unlocked the hub before this was added)
        if (go && !PieceLearning.Learn(p, HubData.PrefabName) && now && !PieceLearning.KnowsPiece(p, HubPiece()))
        {
            Notify.Show(Loc.T("stevethetroll_hub_msg_unlocked"), Notify.Kind.Good);
        }

        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.Unlock:115", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.Unlock:115", RuleLog.StatusSeconds,
                $"HubPlacement.Unlock: returns {now} - inputs (p={p})");
        }

        return now;
    }

    private static Piece HubPiece()
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.HubPiece", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.HubPiece", RuleLog.StatusSeconds, $"HubPlacement.HubPiece: entered (tick {Environment.TickCount})");
        }

        GameObject go = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(HubData.PrefabName) : null;
        Piece hubPiece = go != null ? go.GetComponent<Piece>() : null;
        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.HubPiece:134", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.HubPiece:134", RuleLog.StatusSeconds,
                $"HubPlacement.HubPiece: returns {hubPiece}");
        }

        return hubPiece;
    }

    private static bool IsHub(Piece piece)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.IsHub", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.IsHub", RuleLog.StatusSeconds, $"HubPlacement.IsHub(piece={piece})");
        }

        bool isHubResult = piece != null && HubUnlockRules.IsHub(piece.gameObject.name, HubData.PrefabName);
        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.IsHub:152", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.IsHub:152", RuleLog.StatusSeconds, $"HubPlacement.IsHub: returns {isHubResult}");
        }

        return isHubResult;
    }

    /// Height difference of the ground under the hub's footprint (9 x 9 samples). Expected outcome: metres.
    internal static float Uneven(Vector3 at)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.Uneven", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.Uneven", RuleLog.StatusSeconds, $"HubPlacement.Uneven(at={at})");
        }

        ZoneSystem zs = ZoneSystem.instance;
        if (zs == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.Uneven:174", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubPlacement.Uneven:174", RuleLog.StatusSeconds,
                    $"HubPlacement.Uneven: returns 0f - inputs (at={at})");
            }

            return 0f;
        }

        float lo = float.MaxValue;
        float hi = float.MinValue;
        for (int ix = -SampleSteps; ix <= SampleSteps; ix++)
        {
            for (int iz = -SampleSteps; iz <= SampleSteps; iz++)
            {
                float h;
                if (!zs.GetGroundHeight(at + new Vector3(ix, 0f, iz) * (HubData.Radius / SamplesPerSide), out h))
                {
                    continue;
                }

                lo = Mathf.Min(lo, h);
                hi = Mathf.Max(hi, h);
            }
        }

        float unevenResult = hi >= lo ? hi - lo : 0f;
        if (RuleLog.IsOn() && RuleLog.Due("HubPlacement.Uneven:201", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPlacement.Uneven:201", RuleLog.StatusSeconds, $"HubPlacement.Uneven: returns {unevenResult}");
        }

        return unevenResult;
    }

    // Harmony hook: src/Integrations/Harmony/HubsPatches.cs, HubPlacement_Visible (MIGRATION_DECISIONS A5)
    internal static class Visible
    {
        internal static void Postfix(Player __instance, Piece piece, Player.RequirementMode mode, ref bool __result)
        {
            if (RuleLog.IsOn() && RuleLog.Due("Visible.Postfix", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Visible.Postfix", RuleLog.StatusSeconds,
                    $"Visible.Postfix(__instance={__instance}, piece={piece}, mode={mode}, __result={__result})");
            }

            // The hub is not in the build menu before the set bonus has been active once (the game's material rule
            // would show it earlier). Once unlocked, known materials are not required to see it.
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
                if (RuleLog.IsOn() && RuleLog.Due("Place.Prefix:239", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("Place.Prefix:239", RuleLog.StatusSeconds,
                        $"Place.Prefix: returns true - inputs (__instance={__instance}, " +
                        $"piece={piece}, pos={pos})");
                }

                return true;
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
                refuse = Loc.T("stevethetroll_hub_msg_tooclose", nearest.ToString("0", CultureInfo.InvariantCulture),
                    HubRules.MinSpacing.ToString("0", CultureInfo.InvariantCulture));
            }
            else if (Uneven(pos) > MaxUneven)
            {
                refuse = Loc.T("stevethetroll_hub_msg_uneven");
            }
            else
            {
                // nothing else to do for this case
            }

            if (refuse == null)
            {
                if (RuleLog.IsOn() && RuleLog.Due("Place.Prefix:274", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("Place.Prefix:274", RuleLog.StatusSeconds,
                        $"Place.Prefix: returns true - inputs (__instance={__instance}, " +
                        $"piece={piece}, pos={pos})");
                }

                return true;
            }

            __instance.Message(MessageHud.MessageType.Center, refuse);
            ModLog.Info("HubPlacement: refused - " + refuse);
            return false;
        }
    }
}
