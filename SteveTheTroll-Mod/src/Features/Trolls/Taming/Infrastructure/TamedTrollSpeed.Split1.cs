// TamedTrollSpeed.Split1.cs - Size split of TamedTrollSpeed (PROJECT_RULES 7): the members of TamedTrollSpeed.cs ...

using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Taming.Infrastructure;

// Size split of TamedTrollSpeed (PROJECT_RULES 7): the members of TamedTrollSpeed.cs that did not fit the 500-line
// limit, unchanged.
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
                if (RuleLog.IsOn() && RuleLog.Due("AttackClip.Postfix:491", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("AttackClip.Postfix:491", RuleLog.StatusSeconds,
                        $"AttackClip.Postfix: returns - inputs (__instance={__instance}, " +
                        $"speedScale={speedScale})");
                }

                return;
            }

            Animator anim = EventAnimator(__instance);
            if (anim == null)
            {
                if (RuleLog.IsOn() && RuleLog.Due("AttackClip.Postfix:506", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("AttackClip.Postfix:506", RuleLog.StatusSeconds,
                        $"AttackClip.Postfix: returns - inputs (__instance={__instance}, " +
                        $"speedScale={speedScale})");
                }

                return;
            }

            anim.speed = TamingRules.AttackAnimSpeed(speedScale, FactorOf(c));
            ModLog.Verbose("TamedTrollSpeed: " + TrollTaming.Tag(c) + " attack clip speed " +
                           speedScale.ToString("F2", CultureInfo.InvariantCulture) + " -> " + anim.speed.ToString("F2", CultureInfo.InvariantCulture));
        }
    }
}
