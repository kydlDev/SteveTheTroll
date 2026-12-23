// OrderRules.cs - D-170: what the attack key means (T-008d / D-065 / D-124)

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Orders.Domain;

/// <summary>D-170: what the attack key means (T-008d / D-065 / D-124).</summary>
internal enum OrderKind
{
    /// The player looks at an enemy creature: the nearest own troll attacks it.
    Attack,

    /// A fortress wall (D-124: only 2-star trolls; TrollWalls decides that).
    BreakWall,

    /// A tree / log / rock / vein / destructible: break THIS one, then farm on.
    BreakSource,

    /// Nothing of that kind: farm the troll's focus / the default priority.
    FarmFocus
}

/// <summary>
///     D-170: the facts of one attack-key frame, read by TrollOrders. Readonly struct (read every frame), game-free.
/// </summary>
internal record struct OrderInput
{
    internal bool KeyPressed { get; set; }
    internal bool PlayerAlive { get; set; }

    /// A menu, the KY hub, chat, the console or a text input is open.
    internal bool UiBlocked { get; set; }

    /// An own tamed troll is within the order range.
    internal bool HasTroll { get; set; }

    /// This client owns (steers) that troll now (after taking it over, D-066).
    internal bool CanSteer { get; set; }

    internal bool HasCreature { get; set; }
    internal bool HasSource { get; set; }
    internal bool SourceIsWall { get; set; }


    public override string ToString()
    {
        if (RuleLog.Due("OrderInput.ToString", RuleLog.StatusSeconds))
        {
            RuleLog.Every("OrderInput.ToString", RuleLog.StatusSeconds,
                $"OrderInput.ToString: entered (tick {Environment.TickCount})");
        }

        return "key " + KeyPressed + ", alive " + PlayerAlive + ", ui blocked " + UiBlocked + ", troll " + HasTroll +
               ", steer " + CanSteer + ", creature " + HasCreature + ", source " + HasSource + ", wall " + SourceIsWall;
    }
}

/// <summary>D-170: the order a valid attack-key press gives. Game-free, unit-tested.</summary>
internal static class OrderRules
{
    /// Expected outcome: Attack for a creature (it beats a source behind it), BreakWall / BreakSource for a source,
    /// else FarmFocus.
    internal static OrderKind Decide(OrderInput i)
    {
        if (RuleLog.Due("OrderRules.Decide", RuleLog.StatusSeconds))
        {
            RuleLog.Every("OrderRules.Decide", RuleLog.StatusSeconds, $"OrderRules.Decide(i={i})");
        }

        if (i.HasCreature)
        {
            const OrderKind decide = OrderKind.Attack;
            if (RuleLog.Due("OrderRules.Decide:57", RuleLog.StatusSeconds))
            {
                RuleLog.Every("OrderRules.Decide:57", RuleLog.StatusSeconds, $"OrderRules.Decide: returns {decide}");
            }

            return decide;
        }

        if (i.HasSource)
        {
            OrderKind decideResult = i.SourceIsWall ? OrderKind.BreakWall : OrderKind.BreakSource;
            if (RuleLog.Due("OrderRules.Decide:62", RuleLog.StatusSeconds))
            {
                RuleLog.Every("OrderRules.Decide:62", RuleLog.StatusSeconds,
                    $"OrderRules.Decide: returns {decideResult}");
            }

            return decideResult;
        }

        const OrderKind farmFocus = OrderKind.FarmFocus;
        if (RuleLog.Due("OrderRules.Decide:65", RuleLog.StatusSeconds))
        {
            RuleLog.Every("OrderRules.Decide:65", RuleLog.StatusSeconds, $"OrderRules.Decide: returns {farmFocus}");
        }

        return farmFocus;
    }
}
