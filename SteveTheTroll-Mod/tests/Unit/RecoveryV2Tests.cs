// RecoveryV2Tests.cs - D-169 Recovery V2: the pipeline decides exactly what RecoveryMachine decided before ...

using System.Collections.Generic;
using KydlCore.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Recovery.Application;
using SteveTheTroll.Features.Trolls.Recovery.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Execution;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     D-169 Recovery V2: the pipeline decides exactly what RecoveryMachine decided before (behaviour unchanged),
///     checks alive / owner first, and the executor maps each command to its action and performs nothing for a client
///     that does not own the troll.
/// </summary>
[TestFixture]
public class RecoveryV2Tests
{
    private const float Stuck = StuckRules.StuckTrigger;

    private static readonly RecoveryInput Walking = new() { IsAlive = true, IsOwner = true };

    // ---- the pipeline ----
    [Test]
    public void NotStuck_SuccessWithNone()
    {
        OperationResponse<RecoveryDecision> r = new RecoveryPipeline().Evaluate(Walking with
        {
            Now = 0f, StuckSeconds =
            Stuck - 0.1f
        });
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.IsSuccess, Is.True);
            Assert.That(r.Value.IsNone, Is.True);
        }
    }

    [Test]
    public void DeadTroll_Ignored_MachineUntouched()
    {
        var p = new RecoveryPipeline();
        OperationResponse<RecoveryDecision> r = p.Evaluate(Walking with
        {
            Now = 0f, StuckSeconds = Stuck, Rageable =
            true,
            IsAlive = false
        });
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.Status, Is.EqualTo(ResponseStatus.Ignored));
            Assert.That(r.Reason, Is.EqualTo(RecoveryPipeline.NotAlive));
            Assert.That(p.Stage, Is.EqualTo(RecoveryStage.Travel));
            Assert.That(p.Machine.Raged, Is.False);
        }
    }

    [Test]
    public void NotOwner_Rejected_MachineUntouched()
    {
        var p = new RecoveryPipeline();
        OperationResponse<RecoveryDecision> r = p.Evaluate(Walking with
        {
            Now = 0f, StuckSeconds = Stuck, Rageable =
            true,
            IsOwner = false
        });
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.Status, Is.EqualTo(ResponseStatus.Rejected));
            Assert.That(r.Reason, Is.EqualTo(RecoveryPipeline.NotOwner));
            Assert.That(p.Machine.Raged, Is.False);
        }
    }

    [Test]
    public void Rage_DecisionCarriesTheStage()
    {
        var p = new RecoveryPipeline();
        RecoveryDecision d = p.Evaluate(Walking with { Now = 10f, StuckSeconds = Stuck, Rageable = true }).Value;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(d.Command, Is.EqualTo(RecoveryCmd.StartRage));
            Assert.That(d.Stage, Is.EqualTo(RecoveryStage.Rage));
            Assert.That(d.Raged, Is.True);
            Assert.That(p.Evaluate(Walking with { Now = 15f }).Value.Command, Is.EqualTo(RecoveryCmd.EndRage));
        }
    }

    [Test]
    public void Detour_DecisionCarriesDetourLegAndSide()
    {
        var p = new RecoveryPipeline();
        RecoveryDecision d1 = p.Evaluate(Walking with { Now = 0f, StuckSeconds = Stuck }).Value;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(d1.Command, Is.EqualTo(RecoveryCmd.StartLeg));
            Assert.That(d1.DetourNumber, Is.EqualTo(1));
            Assert.That(d1.Leg, Is.EqualTo(0));
            Assert.That(d1.LegSide, Is.EqualTo(Side.Right));
            Assert.That(p.Evaluate(Walking with { Now = 1f, LegDone = true }).Value.Command,
                Is.EqualTo(RecoveryCmd.EndLeg));
        }

        RecoveryDecision d2 = p.Evaluate(Walking with { Now = 2f, StuckSeconds = Stuck }).Value;
        Assert.That(d2.DetourNumber, Is.EqualTo(2));
        RecoveryDecision leg2 = p.Evaluate(Walking with { Now = 3f, LegDone = true }).Value;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(leg2.Command, Is.EqualTo(RecoveryCmd.StartLeg));
            Assert.That(leg2.Leg, Is.EqualTo(1));
            Assert.That(leg2.LegSide, Is.EqualTo(Side.Left), "the second leg of the L turns back");
        }
    }

    [Test]
    public void AfterAFailedCycle_TurnsLeftFirst()
    {
        var p = new RecoveryPipeline();
        p.BeginCycle(1);
        Assert.That(p.Evaluate(Walking with { Now = 0f, StuckSeconds = Stuck }).Value.LegSide, Is.EqualTo(Side.Left));
    }

    [Test]
    public void HeadOn_FirstDetourTurnsRight_EvenAfterAFailure()
    {
        var p = new RecoveryPipeline();
        p.BeginCycle(1);
        RecoveryDecision d = p.Evaluate(Walking with { Now = 0f, StuckSeconds = Stuck, HeadOn = true }).Value;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(d.HeadOn, Is.True);
            Assert.That(d.LegSide, Is.EqualTo(Side.Right));
        }
    }

    // behaviour unchanged: a scripted frame sequence gives the same commands through the pipeline as through the bare
    // machine of D-167
    [Test]
    public void Pipeline_EqualsTheBareMachine_OnAFullLadder()
    {
        var frames = new List<RecoveryInput>
        {
            Walking with { Now = 0f, StuckSeconds = 1f },
            Walking with { Now = 1f, StuckSeconds = Stuck, Rageable = true },
            Walking with { Now = 3f },
            Walking with { Now = 6f },
            Walking with { Now = 7f, StuckSeconds = Stuck },
            Walking with { Now = 8f },
            Walking with { Now = 9f, LegDone = true },
            Walking with { Now = 10f, StuckSeconds = Stuck },
            Walking with { Now = 11f, LegDone = true },
            Walking with { Now = 12f, LegDone = true },
            Walking with { Now = 13f, StuckSeconds = Stuck },
            Walking with { Now = 14f, StuckSeconds = 0f, SustainedSeconds = StuckRules.SustainedReset },
            Walking with { Now = 15f, StuckSeconds = Stuck, HeadOn = true },
            Walking with { Now = 16f, LegDone = true }
        };
        var m = new RecoveryMachine();
        var p = new RecoveryPipeline();
        foreach (RecoveryInput f in frames)
        {
            RecoveryCmd expected = m.Step(f);
            OperationResponse<RecoveryDecision> got = p.Evaluate(f);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(got.IsSuccess, Is.True);
                Assert.That(got.Value.Command, Is.EqualTo(expected), "frame " + f);
                Assert.That(p.Stage, Is.EqualTo(m.Stage), "frame " + f);
            }
        }
    }

    [Test]
    public void Abort_BackToTravel()
    {
        var p = new RecoveryPipeline();
        p.Evaluate(Walking with { Now = 0f, StuckSeconds = Stuck });
        Assert.That(p.Abort(), Is.EqualTo(RecoveryStage.Travel));
    }

    // ---- the executor ----
    private sealed class Owner : ITrollOwnership
    {
        internal bool Mine = true;
        public bool IsValid => Mine;
        public bool IsOwner => Mine;
    }

    private static RecoveryExecutor Exec(Owner o, List<string> log)
    {
        return new RecoveryExecutor(o, new RecoveryActions
        {
            StartRage = () => log.Add("rage"),
            EndRage = () => log.Add("endRage"),
            StartLeg = d => log.Add("leg" + d.DetourNumber + "." + d.Leg),
            EndLeg = () => log.Add("endLeg"),
            CycleFailed = () => log.Add("failed"),
            CycleReset = () => log.Add("reset")
        });
    }

    private static RecoveryDecision Decide(RecoveryPipeline p, RecoveryInput i)
    {
        return p.Evaluate(i).Value;
    }

    [Test]
    public void Executor_MapsEachCommandToItsAction()
    {
        var log = new List<string>();
        RecoveryExecutor x = Exec(new Owner(), log);
        var p = new RecoveryPipeline();
        Assert.That(x.Execute(Decide(p, Walking with { Now = 0f, StuckSeconds = Stuck, Rageable = true })).Value,
            Is.EqualTo(RecoveryCmd.StartRage));
        x.Execute(Decide(p, Walking with { Now = 5f }));
        x.Execute(Decide(p, Walking with { Now = 6f, StuckSeconds = Stuck }));
        x.Execute(Decide(p, Walking with { Now = 7f, LegDone = true }));
        x.Execute(Decide(p, Walking with { Now = 8f, StuckSeconds = Stuck }));
        x.Execute(Decide(p, Walking with { Now = 9f, LegDone = true }));
        x.Execute(Decide(p, Walking with { Now = 10f, LegDone = true }));
        x.Execute(Decide(p, Walking with { Now = 11f, StuckSeconds = Stuck }));
        Assert.That(log,
            Is.EqualTo(new[] { "rage", "endRage", "leg1.0", "endLeg", "leg2.0", "leg2.1", "endLeg", "failed" }));
        p.BeginCycle(0);
        p.Evaluate(Walking with { Now = 12f, StuckSeconds = Stuck });
        p.Evaluate(Walking with { Now = 13f, LegDone = true });
        using (Assert.EnterMultipleScope())
        {
            Assert.That(x.Execute(Decide(p, Walking with
                {
                    Now = 14f, StuckSeconds = 0f, SustainedSeconds =
                    StuckRules.SustainedReset
                })).Value,
                Is.EqualTo(RecoveryCmd.CycleReset));
            Assert.That(log[log.Count - 1], Is.EqualTo("reset"));
        }
    }

    [Test]
    public void Executor_None_Ignored_NothingRuns()
    {
        var log = new List<string>();
        OperationResponse<RecoveryCmd> r = Exec(new Owner(), log).Execute(Decide(new RecoveryPipeline(),
            Walking with { Now = 0f }));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.Status, Is.EqualTo(ResponseStatus.Ignored));
            Assert.That(log, Is.Empty);
        }
    }

    // the plan's key test: an executor must not act when the troll is no longer owned by the local client
    [Test]
    public void Executor_NotOwner_Rejected_NothingRuns()
    {
        var log = new List<string>();
        var o = new Owner();
        RecoveryExecutor x = Exec(o, log);
        RecoveryDecision d = Decide(new RecoveryPipeline(), Walking with
        {
            Now = 0f, StuckSeconds = Stuck, Rageable =
            true
        });
        o.Mine = false; // ownership moved to another peer between the decision and the execution
        OperationResponse<RecoveryCmd> r = x.Execute(d);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.Status, Is.EqualTo(ResponseStatus.Rejected));
            Assert.That(r.Reason, Is.EqualTo(RecoveryExecutor.NotOwner));
            Assert.That(log, Is.Empty);
        }
    }

    [Test]
    public void Executor_NullOwner_Rejected()
    {
        var log = new List<string>();
        Assert.That(
            new RecoveryExecutor(null, new RecoveryActions())
                .Execute(Decide(new RecoveryPipeline(), Walking with { Now = 0f, StuckSeconds = Stuck })).Status,
            Is.EqualTo(ResponseStatus.Rejected));
    }

    [Test]
    public void Executor_MissingAction_Ignored()
    {
        OperationResponse<RecoveryCmd> r =
            new RecoveryExecutor(new Owner(), new RecoveryActions()).Execute(Decide(new RecoveryPipeline(),
                Walking with { Now = 0f, StuckSeconds = Stuck }));
        Assert.That(r.Status, Is.EqualTo(ResponseStatus.Ignored));
    }
}
