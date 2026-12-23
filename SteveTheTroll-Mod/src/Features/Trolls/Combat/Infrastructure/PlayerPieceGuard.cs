// PlayerPieceGuard.cs - D-172 (user 2026-11-02: "Protect player pieces"): a tamed troll never damages a piece ...

using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     D-172 (user 2026-11-02: "Protect player pieces"): a tamed troll never damages a piece a player built. The
///     troll's swings hit everything in their area - a rage at a rock next to a player's wall damaged the wall (run
///     151111). WearNTear.Damage is where every hit on a building piece arrives (before the RPC to the piece's owner),
///     so a troll's hit on a player-built piece is dropped there. The decision is game-free
///     (BreakRules.TrollHitDamagesPiece).
/// </summary>
internal static class PlayerPieceGuard
{
    private static readonly HashSet<int> Said = new();

    // Harmony hook: src/Integrations/Harmony/TrollsCombatPatches.cs, PlayerPieceGuard_GuardDamage (MIGRATION_DECISIONS
    // A5)
    internal static class GuardDamage
    {
        private const int MostRemembered = 500;

        internal static bool Prefix(WearNTear __instance, HitData hit)
        {
            Character attacker = hit != null && __instance != null && ModSettings.On ? hit.GetAttacker() : null;
            bool troll = attacker != null && attacker.IsTamed() && TrollTaming.IsTroll(attacker);
            Piece piece = troll ? __instance.GetComponent<Piece>() : null;
            bool playerBuilt = piece != null && piece.IsPlacedByPlayer();
            bool pass = !troll || BreakRules.TrollHitDamagesPiece(troll, playerBuilt);
            if (!pass)
            {
                SayOnce(__instance, attacker);
            }

            if (RuleLog.IsOn() && RuleLog.Due("GuardDamage.Prefix:43", RuleLog.StatusSeconds))
            {
                RuleLog.Every("GuardDamage.Prefix:43", RuleLog.StatusSeconds,
                    $"GuardDamage.Prefix: returns {pass} - inputs (__instance={__instance}, hit={hit})");
            }

            return pass;
        }

        // A troll hit a player-built piece (no damage): says so once per piece.
        private static void SayOnce(WearNTear piece, Character attacker)
        {
            if (Said.Count > MostRemembered)
            {
                Said.Clear();
            }

            if (Said.Add(piece.GetInstanceID()))
            {
                ModLog.Info("PlayerPieceGuard: " + TrollTaming.Tag(attacker) + " hit the player-built " +
                            piece.name + " - no damage (D-172)");
            }

            if (RuleLog.IsOn() && RuleLog.Due("GuardDamage.SayOnce:0", RuleLog.StatusSeconds))
            {
                RuleLog.Every("GuardDamage.SayOnce:0", RuleLog.StatusSeconds, $"GuardDamage.SayOnce: said {Said.Count} piece(s)");
            }
        }
    }
}
