// TrollOrders.cs - T-008d / D-065: the attack key ([Controls] AttackKey, Mouse 4 = the mouse's back ...

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System;
using BepInEx.Configuration;
using KydlCore.Common;
using KydlCore.Core;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Application;
using SteveTheTroll.Features.Trolls.Orders.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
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
    private const float WatchSeconds = 2f;
    private const float WatchPause = 0.05f;

    internal static readonly RaycastHit[] Hits = new RaycastHit[32];

    private static readonly OrderPipeline Pipeline = new();

    private static readonly KeyRecord Record = new();

    private static bool _fakeThisFrame;
    private static Character _watch;
    private static float _watchUntil;
    private static float _nextWatch;
    private static string _watchLast = "";

    /// User 2026-12-12: the attack key reaches 30 m (F6 [Trolls] AttackRange: 30 / 20 / 15 m), for the creature you
    /// look at and for the troll that gets the order.
    internal static float RayMetres => ModSettings.AttackRangeMetres;

    internal static float OrderRange => ModSettings.AttackRangeMetres;
    internal static int _mask { get; set; }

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
    internal static string _lastRay { get; set; } = "";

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

        bool tickResult = result;
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Tick:104", RuleLog.StatusSeconds))
        {
            ModLog.Every("KeyRecord.Tick:104", RuleLog.StatusSeconds, $"KeyRecord.Tick: returns {tickResult}");
        }

        return tickResult;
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

            if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Watch:126", RuleLog.StatusSeconds))
            {
                ModLog.Every("KeyRecord.Watch:116", RuleLog.StatusSeconds,
                    $"KeyRecord.Watch: returns (tick {Environment.TickCount})");
            }

            return;
        }

        _nextWatch = Time.time + WatchPause;
        string now = TrollGuard.Describe(_watch);
        if (now != _watchLast)
        {
            ModLog.Info("TrollOrders: watch (" + (_watchUntil - Time.time).ToString("F1", CultureInfo.InvariantCulture) + " s left) - " +
                        TrollTaming.Tag(_watch) + " holds: " + now);
            _watchLast = now;
        }
    }

    private static bool TickCore(KeyRecord rec)
    {
        OrderScene scene = ReadKey(rec);
        if (scene.Alive && !scene.Blocked)
        {
            TrollOrderScene.Find(rec, ref scene);
        }

        OperationResponse<OrderKind> decision = Pipeline.Evaluate(TrollOrderScene.Input(in scene));
        rec.Decision = decision.IsSuccess ? decision.Value.ToString() : "refused: " + decision.Reason;
        bool given = decision.IsSuccess
            ? TrollOrderSend.Execute(rec, in scene, decision.Value)
            : TrollOrderScene.Explain(in scene, decision);
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.TickCore:158", RuleLog.StatusSeconds))
        {
            ModLog.Every("KeyRecord.TickCore:158", RuleLog.StatusSeconds,
                $"KeyRecord.TickCore: returns {given} - decision {rec.Decision}");
        }

        return given;
    }

    // The key (or the gamepad combo) and whether the player may act now, written into the key record.
    private static OrderScene ReadKey(KeyRecord rec)
    {
        KeyboardShortcut shortcut =
            ModSettings.AttackKey != null ? ModSettings.AttackKey.Value : KeyboardShortcut.Empty;
        KeyCode key = shortcut.MainKey;
        _fakeThisFrame = false;
        _lastRay = "";
        bool padDown = ModSettings.AttackPad != null && ModSettings.AttackPad.Down();
        bool pressed = (key != KeyCode.None && shortcut.Modifiers.All(Input.GetKey) && Pressed(key)) || padDown;
        rec.KeyPressed = pressed;
        rec.Fake = _fakeThisFrame;
        rec.Pad = padDown;
        Player p = Player.m_localPlayer;
        bool alive = pressed && p != null && !p.IsDead();
        rec.Alive = alive;
        bool blocked = alive && IsUiBlocked();
        rec.Blocked = blocked;
        var scene = new OrderScene { Player = p, Pressed = pressed, Alive = alive, Blocked = blocked };
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.ReadKey:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("KeyRecord.ReadKey:0", RuleLog.StatusSeconds,
                $"KeyRecord.ReadKey: pressed {pressed}, alive {alive}, blocked {blocked} (returns the scene)");
        }

        return scene;
    }

    // A menu, the chat or the console is open: the key does not give orders.
    private static bool IsUiBlocked()
    {
        bool blocked = KyHub.IsOpen || InventoryGui.IsVisible() || Menu.IsVisible() || Console.IsVisible() ||
                       (Chat.instance != null && Chat.instance.HasFocus()) || TextInput.IsVisible();
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.IsUiBlocked:196", RuleLog.StatusSeconds))
        {
            ModLog.Every("KeyRecord.IsUiBlocked:196", RuleLog.StatusSeconds, $"KeyRecord.IsUiBlocked: returns {blocked}");
        }

        return blocked;
    }

    /// The watch of the 2 s after an attack order (see Watch): what the troll holds is logged when it changes.
    internal static void WatchAttack(Character troll, string now)
    {
        _watch = troll;
        _watchUntil = Time.time + WatchSeconds;
        _nextWatch = 0f;
        _watchLast = now;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollOrders.WatchAttack:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollOrders.WatchAttack:0", RuleLog.StatusSeconds,
                $"TrollOrders.WatchAttack: troll {TrollTaming.Tag(troll)} holds {now}");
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
                if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Pressed:234", RuleLog.StatusSeconds))
                {
                    ModLog.Every("KeyRecord.Pressed:265", RuleLog.StatusSeconds,
                        $"KeyRecord.Pressed: returns true - inputs (key={key})");
                }

                return true;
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

        bool pressedResult = down;
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Pressed:264", RuleLog.StatusSeconds))
        {
            ModLog.Every("KeyRecord.Pressed:264", RuleLog.StatusSeconds, $"KeyRecord.Pressed: returns {pressedResult}");
        }

        return pressedResult;
    }

    internal static string Shown(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Shown", RuleLog.StatusSeconds))
        {
            ModLog.Every("KeyRecord.Shown", RuleLog.StatusSeconds, $"KeyRecord.Shown(troll={troll})");
        }

        string shownName = TrollTaming.ShownName(troll);
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Shown:282", RuleLog.StatusSeconds))
        {
            ModLog.Every("KeyRecord.Shown:282", RuleLog.StatusSeconds, $"KeyRecord.Shown: returns {shownName}");
        }

        return shownName;
    }

    /// D-176 (user: "diagnostic lines do not change behaviour"): everything that happens between a key press and the
    /// troll's target, in ONE record per press - was the press consumed (test or real), player alive, UI blocking,
    /// which troll, is it ours to steer, is there a camera, what the ray hit, which creature, what the pipeline
    /// decided, whether the command was accepted, and what the troll holds right afterwards (AI target / forced target
    /// / chase).
    internal sealed class KeyRecord
    {
        internal bool KeyPressed;
        internal bool Fake;
        internal bool Pad;
        internal bool Alive;
        internal bool Blocked;
        internal bool Camera;
        internal bool Steer;
        internal bool Sent;
        internal bool SentKnown;
        internal string Troll = "none";
        internal string Owner = "-";
        internal string Candidate = "none";
        internal string Decision = "-";
        internal string Now = "-";

        /// Back to the start values (one record is reused every frame instead of a new object per frame - performance
        /// 2026-11-17).
        internal void Reset()
        {
            if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Reset", RuleLog.StatusSeconds))
            {
                ModLog.Every("KeyRecord.Reset", RuleLog.StatusSeconds, $"KeyRecord.Reset: entered (tick {Environment.TickCount})");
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
            if (RuleLog.IsOn() && ModLog.IsDue("Comparer.Compare", RuleLog.StatusSeconds))
            {
                ModLog.Every("Comparer.Compare", RuleLog.StatusSeconds, $"Comparer.Compare(a={a}, b={b})");
            }

            int compareTo = a.distance.CompareTo(b.distance);
            if (RuleLog.IsOn() && ModLog.IsDue("Comparer.Compare:332", RuleLog.StatusSeconds))
            {
                ModLog.Every("Comparer.Compare:332", RuleLog.StatusSeconds, $"Comparer.Compare: returns {compareTo}");
            }

            return compareTo;
        }
    }
}
