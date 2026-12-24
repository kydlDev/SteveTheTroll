// OrdersV2Tests.cs - D-170 orders slice: the attack key's meaning (same branches as the old ...

using System.Linq;
using KydlCore.Core;
using SteveTheTroll.Features.Trolls.Orders.Application;
using SteveTheTroll.Features.Trolls.Orders.Domain;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     D-170 orders slice: the attack key's meaning (same branches as the old TrollOrders.Tick) and the validation
///     order of the pipeline.
/// </summary>
[TestFixture]
public class OrdersV2Tests
{
    private static readonly OrderInput KeyDown = new() { KeyPressed = true, PlayerAlive = true };
    private static readonly OrderInput Pressed = KeyDown with { HasTroll = true, CanSteer = true };

    [Test]
    public void Rules_CreatureBeatsSource()
    {
        Assert.That(OrderRules.Decide(Pressed with { HasCreature = true, HasSource = true }),
            Is.EqualTo(OrderKind.Attack));
    }

    [Test]
    public void Rules_Wall_Source_Nothing()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(OrderRules.Decide(Pressed with { HasSource = true, SourceIsWall = true }),
                Is.EqualTo(OrderKind.BreakWall));
            Assert.That(OrderRules.Decide(Pressed with { HasSource = true }), Is.EqualTo(OrderKind.BreakSource));
            Assert.That(OrderRules.Decide(Pressed), Is.EqualTo(OrderKind.FarmFocus));
        }
    }

    [Test]
    public void Pipeline_NoKey_Ignored_Silently()
    {
        OrderInput input = Pressed with { KeyPressed = false, HasTroll = false };
        OperationResponse<OrderKind> r = new OrderPipeline().Evaluate(input);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.Status, Is.EqualTo(ResponseStatus.Ignored));
            Assert.That(r.Reason, Is.EqualTo(OrderPipeline.NoKey));
        }
    }

    [Test]
    public void Pipeline_DeadOrMenu_Ignored()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(new OrderPipeline().Evaluate(Pressed with { PlayerAlive = false }).Reason,
                Is.EqualTo(OrderPipeline.Dead));
            Assert.That(new OrderPipeline().Evaluate(Pressed with { UiBlocked = true }).Reason,
                Is.EqualTo(OrderPipeline.Blocked));
            Assert.That(new OrderPipeline().Evaluate(Pressed with { UiBlocked = true }).Status,
                Is.EqualTo(ResponseStatus.Ignored));
        }
    }

    [Test]
    public void Pipeline_NoTroll_Rejected_BeforeSteer()
    {
        OrderInput input = Pressed with { HasTroll = false, CanSteer = false };
        OperationResponse<OrderKind> r = new OrderPipeline().Evaluate(input);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.Status, Is.EqualTo(ResponseStatus.Rejected));
            Assert.That(r.Reason, Is.EqualTo(OrderPipeline.NoTroll));
            Assert.That(new OrderPipeline().Evaluate(Pressed with { CanSteer = false }).Reason,
                Is.EqualTo(OrderPipeline.NoSteer));
        }
    }

    [Test]
    public void Pipeline_Valid_Decides()
    {
        OperationResponse<OrderKind> r = new OrderPipeline().Evaluate(Pressed with { HasSource = true });
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.IsSuccess, Is.True);
            Assert.That(r.Value, Is.EqualTo(OrderKind.BreakSource));
        }
    }

    // the old Tick, as the reference: each early "return false" = not Success; otherwise the branch taken
    private static string Old(OrderInput i)
    {
        string source = i.SourceIsWall ? "BreakWall" : "BreakSource";
        (bool Ends, string Result)[] steps =
        {
            (!i.KeyPressed || !i.PlayerAlive || i.UiBlocked, "none"),
            (!i.HasTroll, "notroll"),
            (!i.CanSteer, "nosteer"),
            (i.HasCreature, "Attack"),
            (i.HasSource, source),
            (true, "FarmFocus")
        };
        return steps.First(step => step.Ends).Result;
    }

    [Test]
    public void Pipeline_EqualsTheOldTick_ForEveryCombination()
    {
        var p = new OrderPipeline();
        for (int b = 0; b < 256; b++)
        {
            bool key = (b & 1) != 0,
                alive = (b & 2) != 0,
                blocked = (b & 4) != 0,
                troll = (b & 8) != 0,
                steer = (b & 16) != 0,
                creature = (b & 32) != 0,
                source = (b & 64) != 0,
                wall = (b & 128) != 0;
            if (wall && !source)
            {
                continue;
            }

            var input = new OrderInput
            {
                KeyPressed = key,
                PlayerAlive = alive,
                UiBlocked = blocked,
                HasTroll = troll,
                CanSteer = steer,
                HasCreature = creature,
                HasSource = source,
                SourceIsWall = wall
            };
            OperationResponse<OrderKind> r = p.Evaluate(input);
            string steers = r.Reason == OrderPipeline.NoSteer ? "nosteer" : "none";
            string reason = r.Reason == OrderPipeline.NoTroll ? "notroll" : steers;
            string got = r.IsSuccess ? r.Value.ToString() : reason;
            Assert.That(got, Is.EqualTo(Old(input)), "bits " + b);
        }
    }
}
