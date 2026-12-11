using System;
using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Core;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Application;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Orders.Domain;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Orders.Infrastructure;

/// <summary>
///     T-008d / D-065: the attack key ([Controls] AttackKey, Mouse 4 = the mouse's back button): the player looks at
///     something and presses it - his nearest own tamed troll (within OrderRange) attacks that creature, or breaks that
///     tree / log / rock / vein (then goes on farming), or, looking at nothing of that kind, farms its focus / the
///     default priority. Not while a menu, chat or the console is open.
///     D-170 (Architecture V2, orders slice): the Infrastructure adapter - key, raycast and ownership take-over here;
///     OrderPipeline / OrderRules decide; the order is a command handled by TrollOrderService.
/// </summary>
internal static class TrollOrders
{
    internal const float RayMetres = 80f, OrderRange = 100f;
    internal static int _mask { get; set; }
    internal static readonly RaycastHit[] Hits = new RaycastHit[32];

    private static readonly OrderPipeline Pipeline = new();

    /// D-171: TestLab only (hook stt.aimAt) - the next attack-key ray aims from the camera at this object's centre;
    /// used up by one press. null in normal play.
    internal static GameObject AimOverride { get; set; }

    /// D-171: TestLab only (hook stt.attackKeyPress) - presses of the attack key queued by a test, used up one per
    /// frame. 0 in normal play.
    internal static int FakePresses { get; set; }

    // What the player looks at: an enemy creature, or a farm source (tree, log, rock, vein, destructible). Expected
    // outcome: the creature or null (+ source). D-172 (review: "add a pre-press check that the actual GameCamera ray
    // intersects the target tree"): the test asks the SAME lookup the attack key uses, without an order
    internal static bool _probing { get; set; }

    private static readonly KeyRecord Record = new();

    private static bool _fakeThisFrame;
    internal static string _lastRay { get; set; } = "";
    private static Character _watch;
    private static float _watchUntil, _nextWatch;
    private static string _watchLast = "";

    internal static string KeyLog =>
        _probing ? "TrollOrders: test probe - the crosshair is on " : "TrollOrders: attack key on ";

    /// stt.reset: a failed test leaves no queued key press and no aim override behind. Expected outcome: none.
    internal static void ResetTestInput()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollOrders.ResetTestInput: entered (tick {Environment.TickCount})");
        }

        FakePresses = 0;
        AimOverride = null;
        _probing = false;
    }

    /// Plugin.Update. Expected outcome: whether an order was given this frame.
    internal static bool Tick()
    {
        Watch();
        KeyRecord r = Record;
        r.Reset();
        bool result = TickCore(r);
        if (r.KeyPressed)
        {
            string pressedBy = r.Pad ? "by the gamepad combo" : "real";
            if (r.Fake)
            {
                pressedBy = "by a test";
            }

            ModLog.Info("TrollOrders: key record - press " +
                        pressedBy + ", player alive " + r.Alive +
                        ", UI blocked " + r.Blocked + ", nearest troll " + r.Troll +
                        ", owner here " + r.Owner + ", steerable " + r.Steer + ", camera " + r.Camera + ", ray: " +
                        (_lastRay.Length > 0 ? _lastRay : "not cast") + ", creature " + r.Candidate +
                        ", decision " + r.Decision + ", command accepted " + (r.SentKnown ? r.Sent.ToString() : "n/a") +
                        ", troll now: " + r.Now + ", gave an order " + result);
        }

        {
            bool tickResult = result;
            if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Tick:103", 2d))
            {
                ModLog.Every("KeyRecord.Tick:103", 2d, $"KeyRecord.Tick: returns {tickResult} (line 103)");
            }

            return tickResult;
        }
    }

    /// For 2 s after an attack order: a change of what the troll holds (AI target / forced target / chase) is logged -
    /// the moment a target is lost shows with its time.
    private static void Watch()
    {
        if (_watch == null || Time.time > _watchUntil || Time.time < _nextWatch)
        {
            if (_watch != null && Time.time > _watchUntil)
            {
                _watch = null;
            }

            {
                if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Watch:116", 2d))
                {
                    ModLog.Every("KeyRecord.Watch:116", 2d,
                        $"KeyRecord.Watch: returns (line 116) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        _nextWatch = Time.time + 0.05f;
        string now = TrollGuard.Describe(_watch);
        if (now != _watchLast)
        {
            ModLog.Info("TrollOrders: watch (" + (_watchUntil - Time.time).ToString("F1") + " s left) - " +
                        TrollTaming.Tag(_watch) + " holds: " + now);
            _watchLast = now;
        }
    }

    private static bool TickCore(KeyRecord rec)
    {
        KeyCode key = ModSettings.AttackKey != null ? ModSettings.AttackKey.Value : KeyCode.None;
        _fakeThisFrame = false;
        _lastRay = "";
        bool padDown = ModSettings.AttackPad != null && ModSettings.AttackPad.Down();
        bool pressed = (key != KeyCode.None && Pressed(key)) || padDown;
        rec.KeyPressed = pressed;
        rec.Fake = _fakeThisFrame;
        rec.Pad = padDown;
        Player p = Player.m_localPlayer;
        bool alive = pressed && p != null && !p.IsDead();
        rec.Alive = alive;
        bool blocked = alive && (KyHub.IsOpen || InventoryGui.IsVisible() || Menu.IsVisible() || Console.IsVisible() ||
                                 (Chat.instance != null && Chat.instance.HasFocus()) || TextInput.IsVisible());
        rec.Blocked = blocked;
        Character troll = null, creature = null;
        GameObject source = null;
        ZNetView view = null;
        bool steer = false;
        if (alive && !blocked)
        {
            troll = TrollOrderTarget.Nearest(p);
            view = troll != null ? troll.GetComponent<ZNetView>() : null;
            rec.Troll = troll != null ? TrollTaming.Tag(troll) : "none";
            rec.Owner = view != null && view.IsValid() ? view.IsOwner().ToString() : "no valid view";
            if (view != null && view.IsValid() && !view.IsOwner())
            {
                // D-066 (TEST-029: "steered by another client" twice): the owner of the troll gives an order -> takes
                // over its steering
                ModLog.Info("TrollOrders: " + TrollTaming.Tag(troll) + " was steered by client " +
                            view.GetZDO().GetOwner() + " - " + p.GetPlayerName() + " takes it over");
                view.ClaimOwnership();
            }

            steer = view != null && view.IsValid() && view.IsOwner();
            rec.Steer = steer;
            rec.Camera = GameCamera.instance != null;
            if (steer)
            {
                creature = TrollOrderTarget.Look(p, out source);
                rec.Candidate = source != null ? source.name + " (a source)" : "none";
                if (creature != null)
                {
                    rec.Candidate = creature.name;
                }

            }
        }

        OperationResponse<OrderKind> decision = Pipeline.Evaluate(new OrderInput
        {
            KeyPressed = pressed,
            PlayerAlive = alive,
            UiBlocked = blocked,
            HasTroll = troll != null,
            CanSteer = steer,
            HasCreature = creature != null,
            HasSource = source != null,
            SourceIsWall = source != null && TrollWalls.IsWall(source)
        });
        rec.Decision = decision.IsSuccess ? decision.Value.ToString() : "refused: " + decision.Reason;
        if (!decision.IsSuccess)
        {
            if (decision.Reason == OrderPipeline.NoTroll)
            {
                ModLog.Info("TrollOrders: attack key - no own tamed troll within " + OrderRange + " m");
            }
            else if (decision.Reason == OrderPipeline.NoSteer)
            {
                ModLog.Warn("TrollOrders: " + TrollTaming.Tag(troll) + " cannot be steered here (valid " +
                            (view != null && view.IsValid()) + ")");
            }

            {
                bool isSuccess = decision.IsSuccess;
                if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.TickCore:194", 2d))
                {
                    ModLog.Every("KeyRecord.TickCore:194", 2d,
                        $"KeyRecord.TickCore: returns {isSuccess} (line 194)");
                }

                return isSuccess;
            }
        }

        string shown = Shown(troll);
        string focus = TrollFocus.Normalize(view.GetZDO().GetString(TrollRegistry.FocusKey));
        ModLog.Verbose("TrollOrders: " + TrollTaming.Tag(troll) + " order " + decision.Value);
        switch (decision.Value)
        {
            case OrderKind.Attack:
            {
                // D-176 (review of attack-key-creature): the answer of the command counts - a refused order is not
                // announced as an attack
                rec.Sent = TrollOrderService.Send(new AttackTargetCommand(troll, creature));
                rec.SentKnown = true;
                rec.Now = TrollGuard.Describe(troll);
                _watch = troll;
                _watchUntil = Time.time + 2f;
                _nextWatch = 0f;
                _watchLast = rec.Now;
                if (!rec.Sent)
                {
                    ModLog.Warn("TrollOrders: the attack order was not accepted by " + TrollTaming.Tag(troll) + " -> " +
                                creature.name);
                    return false;
                }

                Notify.Show(Loc.T("stevethetroll_order_attack", shown, creature.GetHoverName()), Notify.Kind.Attack);
                if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.TickCore:218", 2d))
                {
                    ModLog.Every("KeyRecord.TickCore:218", 2d,
                        $"KeyRecord.TickCore: returns true (line 218) - inputs (rec={rec})");
                }

                return true;
            }
            case OrderKind.BreakWall:
            case OrderKind.BreakSource:
            {
                // D-124: walls only for 2-star trolls (TrollWalls decides)
                bool ok = decision.Value == OrderKind.BreakWall
                    ? TrollOrderService.Send(new BreakWallCommand(troll, source, focus))
                    : TrollOrderService.Send(new BreakSourceCommand(troll, source, focus));
                rec.Sent = ok;
                rec.SentKnown = true;
                if (ok)
                {
                    Notify.Show(
                        Loc.T("stevethetroll_order_break", shown,
                            Localization.instance.Localize(TrollOrderTarget.Name(source))),
                        Notify.Kind.Farm);
                }

                bool tickCore = ok;
                if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.TickCore:233", 2d))
                {
                    ModLog.Every("KeyRecord.TickCore:233", 2d,
                        $"KeyRecord.TickCore: returns {tickCore} (line 233)");
                }

                return tickCore;
            }
            default:
            {
                bool started = TrollOrderService.Send(new FarmFocusCommand(troll, focus));
                rec.Sent = started;
                rec.SentKnown = true;
                if (started)
                {
                    Notify.Show(Loc.T("stevethetroll_gofarm_started", shown, Loc.T(TrollFocus.KeyOf(focus))),
                        Notify.Kind.Farm);
                }

                ModLog.Info("TrollOrders: attack key on nothing - " + TrollTaming.Tag(troll) + " farms (focus '" +
                            focus + "') " + started);
                bool tickCoreResult = started;
                if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.TickCore:246", 2d))
                {
                    ModLog.Every("KeyRecord.TickCore:246", 2d,
                        $"KeyRecord.TickCore: returns {tickCoreResult} (line 246)");
                }

                return tickCoreResult;
            }
        }
    }

    // ZInput first (the game's input), the plain Unity input as a fallback for the extra mouse buttons.
    private static bool Pressed(KeyCode key)
    {
        if (FakePresses > 0)
        {
            FakePresses--;
            _fakeThisFrame = true;
            ModLog.Info("TrollOrders: attack key " + key + " pressed by a test (" + FakePresses + " left)");
            return FakePresses >= 0;
        }

        try
        {
            if (ZInput.GetKeyDown(key, false))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Pressed:265", 2d))
                    {
                        ModLog.Every("KeyRecord.Pressed:265", 2d,
                            $"KeyRecord.Pressed: returns true (line 265) - inputs (key={key})");
                    }

                    return true;
                }
            }
        }
        catch (Exception e)
        {
            ModLog.Warn(
                $"TrollOrders: ZInput.GetKeyDown({key}) threw {e.GetType().FullName}: {e.Message} - falling back to " +
                $"UnityEngine.Input");
        }

        bool down = false;
        try
        {
            down = Input.GetKeyDown(key);
        }
        catch (Exception e)
        {
            ModLog.Warn(
                $"TrollOrders: Input.GetKeyDown({key}) threw {e.GetType().FullName}: {e.Message} - the key counts as " +
                $"not pressed this frame");
        }

        {
            bool pressedResult = down;
            if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Pressed:283", 2d))
            {
                ModLog.Every("KeyRecord.Pressed:283", 2d, $"KeyRecord.Pressed: returns {pressedResult} (line 283)");
            }

            return pressedResult;
        }
    }

    internal static string Shown(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Shown", 2d))
        {
            ModLog.Every("KeyRecord.Shown", 2d, $"KeyRecord.Shown(troll={troll})");
        }

        {
            string shownName = TrollTaming.ShownName(troll);
            if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Shown:461", 2d))
            {
                ModLog.Every("KeyRecord.Shown:461", 2d, $"KeyRecord.Shown: returns {shownName} (line 461)");
            }

            return shownName;
        }
    }

    /// D-176 (user: "diagnostic lines do not change behaviour"): everything that happens between a key press and the
    /// troll's target, in ONE record per press - was the press consumed (test or real), player alive, UI blocking,
    /// which troll, is it ours to steer, is there a camera, what the ray hit, which creature, what the pipeline
    /// decided, whether the command was accepted, and what the troll holds right afterwards (AI target / forced target
    /// / chase).
    private sealed class KeyRecord
    {
        internal bool KeyPressed, Fake, Pad, Alive, Blocked, Camera, Steer, Sent, SentKnown;
        internal string Troll = "none", Owner = "-", Candidate = "none", Decision = "-", Now = "-";

        /// Back to the start values (one record is reused every frame instead of a new object per frame - performance
        /// 2026-11-17).
        internal void Reset()
        {
            if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Reset", 2d))
            {
                ModLog.Every("KeyRecord.Reset", 2d, $"KeyRecord.Reset: entered (tick {Environment.TickCount})");
            }

            KeyPressed = Fake = Pad = Alive = Blocked = Camera = Steer = Sent = SentKnown = false;
            Troll = "none";
            Owner = "-";
            Candidate = "none";
            Decision = "-";
            Now = "-";
        }
    }

    internal sealed class Comparer : IComparer<RaycastHit>
    {
        internal static readonly Comparer Instance = new();

        public int Compare(RaycastHit a, RaycastHit b)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Comparer.Compare", 2d))
            {
                ModLog.Every("Comparer.Compare", 2d, $"Comparer.Compare(a={a}, b={b})");
            }

            {
                int compareTo = a.distance.CompareTo(b.distance);
                if (RuleLog.IsOn() && ModLog.IsDue("Comparer.Compare:471", 2d))
                {
                    ModLog.Every("Comparer.Compare:471", 2d, $"Comparer.Compare: returns {compareTo} (line 471)");
                }

                return compareTo;
            }
        }
    }
}
