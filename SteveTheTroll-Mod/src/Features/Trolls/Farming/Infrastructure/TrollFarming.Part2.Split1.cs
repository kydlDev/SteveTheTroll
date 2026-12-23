// TrollFarming.Part2.Split1.cs - Size split of TrollFarming (PROJECT_RULES 7): the members of TrollFarming.Part2.cs ...

using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

// Size split of TrollFarming (PROJECT_RULES 7): the members of TrollFarming.Part2.cs that did not fit the 500-line
// limit, unchanged.
internal static partial class TrollFarming
{
    // Harmony hook: src/Integrations/Harmony/TrollsFarmingPatches.cs, TrollFarming_Steer (MIGRATION_DECISIONS A5)
    internal static class Steer
    {
        // D-048: a PREFIX now - while the troll farms, the game's AI step (idle wandering, the feeding animation, its
        // own attack timer) is skipped completely; it runs again when farming hands back (fight, follow order, nothing
        // to farm).
        internal static bool Prefix(MonsterAI __instance, float dt, ref bool __result)
        {
            // true = the game's AI step runs; false = the mod drove the troll this step
            bool runGame = true;
            if (IsOwnTroll(__instance))
            {
                bool drove = StepTroll(__instance, dt);
                if (drove)
                {
                    __result = true;
                }

                runGame = !drove;
            }

            if (RuleLog.IsOn() && RuleLog.Due("Steer.Prefix:444", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Steer.Prefix:444", RuleLog.StatusSeconds,
                    $"Steer.Prefix: returns {runGame} - inputs (__instance={__instance}, dt={dt}, " +
                    $"__result={__result})");
            }

            return runGame;
        }

        // performance: this prefix runs for every creature's AI step; everything after it (slam, rage, chase, guard,
        // hold, return, farmer) exists on trolls only, so a boar or a greydwarf leaves here after one table lookup
        // instead of nine component searches
        private static bool IsOwnTroll(MonsterAI ai)
        {
            ZNetView view = ai != null && TrollTaming.IsTroll(ai) ? ai.GetComponent<ZNetView>() : null;
            // T-217 R1: a ridden troll has no autonomous driver; RidingPatch_SkipAi (Priority.First) already skips the
            // game's AI and normally this prefix with it - the gate holds whatever the patch order is
            bool own = view != null && view.IsValid() && view.IsOwner() &&
                       !RiddenGate.Refuses(ai.GetComponent<Character>(), "TrollFarming.Steer");
            if (RuleLog.IsOn() && RuleLog.Due("Steer.IsOwnTroll:462", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Steer.IsOwnTroll:462", RuleLog.StatusSeconds,
                    $"Steer.IsOwnTroll: returns {own} - inputs (ai={ai})");
            }

            return own;
        }

        /// The steps of an own troll in their order: slam, rage, chase, hold, spacing, walk back, farm. Returns whether
        /// one of them drove the troll.
        private static bool StepTroll(MonsterAI ai, float dt)
        {
            bool drove = FirstSteps(ai, dt) || Holding(ai) || Spacing(ai, dt) || WalkingBack(ai, dt) ||
                         FarmStep(ai, dt);
            if (RuleLog.IsOn() && RuleLog.Due("Steer.StepTroll:475", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Steer.StepTroll:475", RuleLog.StatusSeconds,
                    $"Steer.StepTroll: returns {drove} - inputs (ai={ai}, dt={dt})");
            }

            return drove;
        }

        // D-065: ground slams first; D-082: rage while the player is hit; D-084: goes for the one that hit it
        private static bool FirstSteps(MonsterAI ai, float dt)
        {
            TrollSlam slam = ai.GetComponent<TrollSlam>();
            TrollRage rage = ai.GetComponent<TrollRage>();
            TrollChase chase = ai.GetComponent<TrollChase>();
            bool stepped = (slam != null && slam.Step(ai)) || (rage != null && rage.Step(ai, dt)) ||
                           (chase != null && chase.Step(ai, dt));
            if (RuleLog.IsOn() && RuleLog.Due("Steer.FirstSteps:491", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Steer.FirstSteps:491", RuleLog.StatusSeconds,
                    $"Steer.FirstSteps: returns {stepped} - inputs (ai={ai}, dt={dt})");
            }

            return stepped;
        }

        /// D-063: a held troll stands still. Returns whether it holds.
        private static bool Holding(MonsterAI ai)
        {
            Character self = ai.GetComponent<Character>();
            if (TrollCounter.Ignoring(self) && !TrollGuard.HasForced(self) && ai.GetComponent<TrollFarmer>() != null)
            {
                TrollGuard.ClearTarget(ai); // D-084: hits ignored, keeps farming
            }

            TrollGuard.Keep(ai); // D-066: the forced target stays
            bool holds = TrollHold.Holds(ai);
            if (holds)
            {
                ai.StopMoving();
            }

            if (RuleLog.IsOn() && RuleLog.Due("Steer.Holding:515", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Steer.Holding:515", RuleLog.StatusSeconds, $"Steer.Holding: returns {holds} - inputs (ai={ai})");
            }

            return holds;
        }

        /// D-237: a following troll steps away from someone closer than 3 m. Returns whether it did.
        private static bool Spacing(MonsterAI ai, float dt)
        {
            bool spaced = TrollSpacing.Step(ai, dt);
            if (RuleLog.IsOn() && RuleLog.Due("Steer.Spacing:527", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Steer.Spacing:527", RuleLog.StatusSeconds,
                    $"Steer.Spacing: returns {spaced} - inputs (ai={ai}, dt={dt})");
            }

            return spaced;
        }

        /// D-162: past the hub's reach, no follow order - walks back. Returns whether it does.
        private static bool WalkingBack(MonsterAI ai, float dt)
        {
            TrollReturn back = ai.GetComponent<TrollReturn>();
            bool walking = back != null && back.Step(ai, dt);
            if (RuleLog.IsOn() && RuleLog.Due("Steer.WalkingBack:540", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Steer.WalkingBack:540", RuleLog.StatusSeconds,
                    $"Steer.WalkingBack: returns {walking} - inputs (ai={ai}, dt={dt})");
            }

            return walking;
        }

        /// D-170: the farmer moves through its TrollContext capability. Returns whether it drove the troll.
        private static bool FarmStep(MonsterAI ai, float dt)
        {
            TrollFarmer f = ai.GetComponent<TrollFarmer>();
            ZNetView view = f != null ? ai.GetComponent<ZNetView>() : null;
            bool drove = view != null && view.IsValid() && view.IsOwner() && f.Step(ai, dt);
            if (RuleLog.IsOn() && RuleLog.Due("Steer.FarmStep:554", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Steer.FarmStep:554", RuleLog.StatusSeconds,
                    $"Steer.FarmStep: returns {drove} - inputs (ai={ai}, dt={dt})");
            }

            return drove;
        }
    }
}
