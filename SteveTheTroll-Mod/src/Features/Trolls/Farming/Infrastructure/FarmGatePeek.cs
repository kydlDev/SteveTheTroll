// FarmGatePeek.cs - What the farming gate would decide for a troll now, without driving it

using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>What the farming gate would decide for a troll now, without driving it.</summary>
internal static class FarmGatePeek
{
    /// 2026-11-09 (analysis of instruction-latency: "home flag set" is not "the troll is allowed to walk home"): what
    /// the farming gate would decide for this troll now, and the facts behind it, WITHOUT driving anything (read-only,
    /// for the stt.gateGoesHome test hook). A fight target, a follow order or a running recovery manoeuvre come before
    /// GoHome in FarmGateRules.Decide, so a home order given then is accepted and the flag is set, but the troll does
    /// not walk - this tells a test which of the two failed. Expected outcome: "GoHome (...)" when the troll walks
    /// home.
    internal static string Of(TrollFarmer farmer)
    {
        MonsterAI ai = farmer.GetComponent<MonsterAI>();
        Humanoid me = farmer.Body;
        bool alive = me != null && !me.IsDead() && ai != null;
        Character target = alive ? ai.GetTargetCreature() : null;
        FarmGateInput input = farmer.GateInput(alive, alive && ai.GetFollowTarget() != null, target != null,
            farmer.GetComponent<TrollRecovery>(), true);
        FarmAction action = FarmGateRules.Decide(input);
        if (action == FarmAction.CheckFull)
        {
            // a full check that finds the backpack not full changes nothing else (Step does the same)
            input = input.Without(action);
            action = FarmGateRules.Decide(input);
        }

        string decided = $"{action} ({input}, target {(target != null ? target.name : "none")})";
        return RuleLog.Decision("FarmGatePeek.Of", decided);
    }
}
