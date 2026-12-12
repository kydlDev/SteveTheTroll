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

// Size split of TamedTrollSpeed (PROJECT_RULES 7): the members of TamedTrollSpeed.cs that did not fit the 500-line limit, unchanged.
internal static partial class TamedTrollSpeed
{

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
                    if (RuleLog.IsOn() && ModLog.IsDue("AttackClip.Postfix:491", 2d))
                    {
                        ModLog.Every("AttackClip.Postfix:337", 2d,
                            $"AttackClip.Postfix: returns (line 491) - inputs (__instance={__instance}, " +
                            $"speedScale={speedScale})");
                    }

                    return;
                }
            }

            Animator anim = EventAnimator(__instance);
            if (anim == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("AttackClip.Postfix:506", 2d))
                    {
                        ModLog.Every("AttackClip.Postfix:343", 2d,
                            $"AttackClip.Postfix: returns (line 506) - inputs (__instance={__instance}, " +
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
