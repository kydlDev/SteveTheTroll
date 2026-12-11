using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Combat.Domain;

/// <summary>D-171 (P5): the game-free decisions of TrollSlam (D-065 / D-084).</summary>
internal static class SlamRules
{
    /// All slams done and the last one finished, or the time is up. Expected outcome: true = the slam series ends.
    internal static bool Done(int left, bool inAttack, float elapsed, float maxSeconds)
    {
        if (RuleLog.Due("SlamRules.Done", 2d))
        {
            RuleLog.Every("SlamRules.Done", 2d,
                $"SlamRules.Done(left={left}, inAttack={inAttack}, elapsed={elapsed}, maxSeconds={maxSeconds})");
        }

        {
            bool doneResult = (left <= 0 && !inAttack) || elapsed > maxSeconds;
            if (RuleLog.Due("SlamRules.Done:11", 2d))
            {
                RuleLog.Every("SlamRules.Done:11", 2d, $"SlamRules.Done: returns {doneResult} (line 11)");
            }

            return doneResult;
        }
    }

    /// Ready for the next slam: slams left, no attack running, the gap passed, facing the aim.
    internal static bool Ready(int left, bool inAttack, bool gapPassed, bool facing)
    {
        if (RuleLog.Due("SlamRules.Ready", 2d))
        {
            RuleLog.Every("SlamRules.Ready", 2d,
                $"SlamRules.Ready(left={left}, inAttack={inAttack}, gapPassed={gapPassed}, facing={facing})");
        }

        {
            bool ready = left > 0 && !inAttack && gapPassed && facing;
            if (RuleLog.Due("SlamRules.Ready:18", 2d))
            {
                RuleLog.Every("SlamRules.Ready:18", 2d, $"SlamRules.Ready: returns {ready} (line 18)");
            }

            return ready;
        }
    }
}
