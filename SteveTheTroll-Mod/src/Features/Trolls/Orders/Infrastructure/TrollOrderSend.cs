// TrollOrderSend.cs - The attack key, step 3 (D-170, split out of TrollOrders for S3776): the pipeline said ...

using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Orders.Domain;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;

namespace SteveTheTroll.Features.Trolls.Orders.Infrastructure;

/// <summary>
///     The attack key, step 3 (D-170, split out of TrollOrders for S3776): the pipeline said Success, so the matching
///     command goes to TrollOrderService and the player gets the message.
/// </summary>
internal static class TrollOrderSend
{
    /// Sends the order the pipeline chose. Returns whether the command was accepted.
    internal static bool Execute(TrollOrders.KeyRecord rec, in OrderScene scene, OrderKind kind)
    {
        string shown = TrollOrders.Shown(scene.Troll);
        string focus = TrollFocus.Normalize(scene.View.GetZDO().GetString(TrollRegistry.FocusKey));
        ModLog.Verbose("TrollOrders: " + TrollTaming.Tag(scene.Troll) + " order " + kind);
        bool sent;
        switch (kind)
        {
            case OrderKind.Attack:
                sent = Attack(rec, scene, shown);
                break;
            case OrderKind.BreakWall:
            case OrderKind.BreakSource:
                sent = Break(rec, scene, kind, shown, focus);
                break;
            default:
                sent = Farm(rec, scene, shown, focus);
                break;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollOrderSend.Execute:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollOrderSend.Execute:0", RuleLog.StatusSeconds,
                $"TrollOrderSend.Execute: returns {sent} - order {kind}");
        }

        return sent;
    }

    // D-176 (review of attack-key-creature): the answer of the command counts - a refused order is not announced as an
    // attack.
    private static bool Attack(TrollOrders.KeyRecord rec, in OrderScene scene, string shown)
    {
        rec.Sent = TrollOrderService.Send(new AttackTargetCommand(scene.Troll, scene.Creature));
        rec.SentKnown = true;
        rec.Now = TrollGuard.Describe(scene.Troll);
        TrollOrders.WatchAttack(scene.Troll, rec.Now);
        if (rec.Sent)
        {
            Notify.Show(Loc.T("stevethetroll_order_attack", shown, scene.Creature.GetHoverName()), Notify.Kind.Attack);
        }
        else
        {
            ModLog.Warn("TrollOrders: the attack order was not accepted by " + TrollTaming.Tag(scene.Troll) + " -> " +
                        scene.Creature.name);
        }

        bool accepted = rec.Sent;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollOrderSend.Attack:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollOrderSend.Attack:0", RuleLog.StatusSeconds, $"TrollOrderSend.Attack: returns {accepted}");
        }

        return accepted;
    }

    // D-124: walls only for 2-star trolls (TrollWalls decides).
    private static bool Break(TrollOrders.KeyRecord rec, in OrderScene scene, OrderKind kind, string shown,
        string focus)
    {
        bool ok = kind == OrderKind.BreakWall
            ? TrollOrderService.Send(new BreakWallCommand(scene.Troll, scene.Source, focus))
            : TrollOrderService.Send(new BreakSourceCommand(scene.Troll, scene.Source, focus));
        rec.Sent = ok;
        rec.SentKnown = true;
        if (ok)
        {
            Notify.Show(
                Loc.T("stevethetroll_order_break", shown,
                    Localization.instance.Localize(TrollOrderTarget.Name(scene.Source))),
                Notify.Kind.Farm);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollOrderSend.Break:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollOrderSend.Break:0", RuleLog.StatusSeconds, $"TrollOrderSend.Break: returns {ok} - order {kind}");
        }

        return ok;
    }

    // Looking at nothing of that kind: the troll farms its focus / the default priority.
    private static bool Farm(TrollOrders.KeyRecord rec, in OrderScene scene, string shown, string focus)
    {
        bool started = TrollOrderService.Send(new FarmFocusCommand(scene.Troll, focus));
        rec.Sent = started;
        rec.SentKnown = true;
        if (started)
        {
            Notify.Show(Loc.T("stevethetroll_gofarm_started", shown, Loc.T(TrollFocus.KeyOf(focus))),
                Notify.Kind.Farm);
        }

        ModLog.Info("TrollOrders: attack key on nothing - " + TrollTaming.Tag(scene.Troll) + " farms (focus '" +
                    focus + "') " + started);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollOrderSend.Farm:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollOrderSend.Farm:0", RuleLog.StatusSeconds, $"TrollOrderSend.Farm: returns {started}");
        }

        return started;
    }
}
