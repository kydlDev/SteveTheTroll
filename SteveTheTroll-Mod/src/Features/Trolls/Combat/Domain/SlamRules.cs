using SteveTheTroll.Core;
namespace SteveTheTroll.Features.Trolls.Combat.Domain;

/// <summary>D-171 (P5): the game-free decisions of TrollSlam (D-065 / D-084).</summary>
internal static class SlamRules
{
    /// All slams done and the last one finished, or the time is up. Expected outcome: true = the slam series ends.
    internal static bool Done(int left, bool inAttack, float elapsed, float maxSeconds)
    {
        if (RuleLog.Due("SlamRules.Done", 2d)) RuleLog.Every("SlamRules.Done", 2d, $"SlamRules.Done(left={left}, inAttack={inAttack}, elapsed={elapsed}, maxSeconds={maxSeconds})");
        { var returnedAt11 = (left <= 0 && !inAttack) || elapsed > maxSeconds; if (RuleLog.Due("SlamRules.Done:11", 2d)) RuleLog.Every("SlamRules.Done:11", 2d, $"SlamRules.Done: returns {returnedAt11} (line 11)"); return returnedAt11; }
    }

    /// Ready for the next slam: slams left, no attack running, the gap passed, facing the aim.
    internal static bool Ready(int left, bool inAttack, bool gapPassed, bool facing)
    {
        if (RuleLog.Due("SlamRules.Ready", 2d)) RuleLog.Every("SlamRules.Ready", 2d, $"SlamRules.Ready(left={left}, inAttack={inAttack}, gapPassed={gapPassed}, facing={facing})");
        { var returnedAt18 = left > 0 && !inAttack && gapPassed && facing; if (RuleLog.Due("SlamRules.Ready:18", 2d)) RuleLog.Every("SlamRules.Ready:18", 2d, $"SlamRules.Ready: returns {returnedAt18} (line 18)"); return returnedAt18; }
    }
}
