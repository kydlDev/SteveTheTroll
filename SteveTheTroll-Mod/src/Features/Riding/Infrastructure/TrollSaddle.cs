using System;
using System.Collections.Generic;
using System.Text;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Riding.Domain;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>
///     T-213: put on a ridden troll (modelled on the game's Sadle). The player's controls reach the troll through
///     IDoodadController: the troll's own AI is skipped while this component is there (RidingPatches), so it only does
///     what the rider says. The mouse buttons are the troll's attacks (left = a swing, secondary = the overhead /
///     chopping attack).
/// </summary>
internal sealed partial class TrollSaddle : MonoBehaviour, IDoodadController
{
    /// True while the saddle itself sets the troll's move direction (the trace patch ignores that).
    internal static bool Setting { get; set; }

    /// True while the saddle itself starts an attack (the block patch lets that one through).
    internal static bool Attacking { get; set; }

    /// D-216: how many times something other than the saddle set the ridden troll's move direction (the trace patch
    /// counts them); must stay 0.
    internal static int ForeignMoveSets { get; set; }

    private readonly StringBuilder _big = new();
    private readonly List<float> _camSteps = new();

    private readonly List<MonoBehaviour> _suspended = new();

    private float
        _anchorGapMax,
        _anchorGapAttackMax; // D-214: seat point vs the bone anchor (m), overall and while the troll attacks

    private int _bigCount;

    private Rigidbody _body;
    private int _camFrames, _camStutter;
    private Vector3 _camLast;
    private float _camSum, _camSumSq, _camMax;
    private float _gapMax, _stepMax;
    private Humanoid _human;
    private Vector3 _lastLocal;
    private bool _lastRun;
    private float _lastYaw;
    private float _nextSuspend;
    private RigidbodyInterpolation _oldInterpolation;

    private bool _prevAuto;
    private CameraProbe _probe;
    private float _sampleStart;
    private int _samples;

    // Lab only: how well the rider keeps to the seat: the biggest gap between the player and the seat point, and the
    // biggest jump of the rider inside the troll's frame from one frame to the next.
    private bool _sampling;

    private float
        // D-214: the fastest ground speed of the ridden troll since the last Sample() (m/s); the rider asked for a run
        // (Shift / autorun) in _lastRun
        _speedMax;

    private Character _troll;

    /// Lab: the autorun toggle as the saddle sees it.
    internal bool AutoRunOn { get; private set; }

    internal Transform Seat { get; private set; }

    /// T-217 R2 / R5: the troll's root while the rider asks for nothing (drift, flat speed, verdict).
    internal RideStillWatch Still { get; } = new();

    /// T-217 R3, lab: the rider's lean against the seat's lean during attacks.
    internal RideTiltProbe Tilt { get; } = new();

    internal float GapCm => _gapMax * 100f;

    internal float StepCm => _stepMax * 100f;

    /// D-214: the biggest distance (cm) between the rider's seat point and the bone anchor it follows since the
    /// sampling started (the old rideGap compares the rider with the seat point, which is pinned to it by construction
    /// - it could not see a seat that stays behind the bone).
    internal float AnchorGapCm => _anchorGapMax * 100f;

    /// D-214: the same, only for frames in which the troll was in an attack.
    internal float AnchorGapAttackCm => _anchorGapAttackMax * 100f;

    /// D-214: frames sampled while the troll was in an attack (0 = the lab never saw an attack, so the attack gap
    /// proves nothing).
    internal int AttackFrames { get; private set; }

    /// D-214 (user 2026-11-10: "are the trolls walking slower than 125 % / 150 % when I ride them? it feels so slow"):
    /// the fastest speed seen while ridden, in cm/s.
    internal float SpeedMaxCm => _speedMax * 100f;

    /// Lab only: the saddle presses the primary attack button by itself while on.
    internal bool TestAttack { get; set; }

    /// The last movement the rider asked for, as a world direction (the lab reads it).
    internal Vector3 LastMove { get; private set; }

    /// Lab only: walk forward as if W were held.
    internal bool TestDrive { get; set; }

    /// Lab: the rider holds the run key while the saddle drives the troll (D-214: a ridden troll must reach its run
    /// speed, 125 % / 150 % of vanilla).
    internal bool TestRun { get; set; }

    private void Update()
    {
        SuspendBehaviours();
        bool live = _human != null && _troll != null && InputFree();
        if (live)
        {
            Watch();
            FireAttack();
        }

        if (RuleLog.IsOn() && ModLog.IsDue("CameraProbe.Update:0", 2d))
        {
            ModLog.Every("CameraProbe.Update:0", 2d, $"CameraProbe.Update: live {live} (tick {Environment.TickCount})");
        }
    }

    // T-217 R2 / R5: the root is watched while nothing is asked of the troll (a zero move direction does not prove it
    // stands). T-217 R8: the two status texts are only built when they are due (they were formatted every frame).
    private void Watch()
    {
        bool movementExpected = LastMove != Vector3.zero || AutoRunOn || _human.InAttack() || _troll.IsStaggering() ||
                                !_troll.IsOnGround() || _troll.IsSwimming();
        StillVerdict still = Still.Tick(_troll, movementExpected, Time.time);
        if (ModLog.IsDue("TrollSaddle.detail", 2d))
        {
            ZNetView view = _troll.GetComponent<ZNetView>();
            ModLog.Every("TrollSaddle.detail", 2d,
                $"TrollSaddle: detail - owner {view != null && view.IsValid() && view.IsOwner()}, move dir in " +
                $"effect {_troll.GetMoveDir():F2}, last asked {LastMove:F2}, run asked {_lastRun}, " +
                $"autorun {AutoRunOn}, running {_troll.IsRunning()}, run speed in use {_troll.m_runSpeed:F1} " +
                $"jog {_troll.m_speed:F1} m/s, can move {_troll.CanMove()}, " +
                $"staggering {_troll.IsStaggering()}, in attack {_human.InAttack()}, on " +
                $"ground {_troll.IsOnGround()}, speed {_troll.GetVelocity().magnitude:F2} m/s " +
                $"(flat {Still.SpeedXZCm / 100f:F2} m/s), standing verdict {still} (biggest " +
                $"drift with no input {Still.DriftCm:F0} cm), foreign move " +
                $"sets {ForeignMoveSets}, swimming {_troll.IsSwimming()}, " +
                $"tamed {_troll.IsTamed()}");
        }

        if (ModLog.IsDue("TrollSaddle.status", 10d))
        {
            ModLog.Every("TrollSaddle.status", 10d,
                $"TrollSaddle: {_troll.name} ridden, last move {LastMove:F2}, attacking {_human.InAttack()}");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.Watch:0", 2d))
        {
            ModLog.Every("TrollSaddle.Watch:0", 2d, $"TrollSaddle.Watch: done - verdict {still}");
        }
    }

    // The mouse buttons attack with the troll's own weapon; held = keeps attacking.
    private void FireAttack()
    {
        bool primary = ZInput.GetButton("Attack") || ZInput.GetButton("JoyAttack") || TestAttack;
        bool secondary = ZInput.GetButton("SecondaryAttack") ||
                         (ZInput.GetButton("JoyAltKeys") && ZInput.GetButton("JoyAttack"));
        if ((primary || secondary) && !_human.InAttack())
        {
            Swing(secondary);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.FireAttack:0", 2d))
        {
            ModLog.Every("TrollSaddle.FireAttack:0", 2d, $"TrollSaddle.FireAttack: done - primary {primary}, secondary {secondary}");
        }
    }

    // The troll's attacks are its items, not the weapon's secondary mode: left = a horizontal swing (punch / log
    // swing), secondary = the overhead / chopping one when it has one.
    private void Swing(bool secondary)
    {
        ItemDrop.ItemData weapon = secondary
            ? TrollWeapons.Pick(_human, Attack.AttackType.Vertical, true) ??
              TrollWeapons.Pick(_human, Attack.AttackType.Vertical, false)
            : TrollWeapons.Pick(_human, Attack.AttackType.Horizontal, false);
        if (weapon != null && !_human.IsItemEquiped(weapon))
        {
            _human.EquipItem(weapon, false);
        }

        Attacking = true;
        bool started = weapon != null && _human.StartAttack(null, false);
        Attacking = false;
        ModLog.Every("TrollSaddle.attack", 1d,
            $"TrollSaddle: {(secondary ? "secondary" : "primary")} attack asked - started {started}, " +
            $"weapon {(weapon != null ? weapon.m_shared.m_name : "none")}");
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.Swing:0", 2d))
        {
            ModLog.Every("TrollSaddle.Swing:0", 2d, $"TrollSaddle.Swing: done - started {started} - inputs (secondary={secondary})");
        }
    }

    private void LateUpdate()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.LateUpdate", 2d))
        {
            ModLog.Every("TrollSaddle.LateUpdate", 2d,
                $"TrollSaddle.LateUpdate: entered (tick {Environment.TickCount})");
        }

        Player p = Player.m_localPlayer;
        if (!_sampling || p == null || _troll == null || Seat == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.LateUpdate:224", 2d))
                {
                    ModLog.Every("TrollSaddle.LateUpdate:168", 2d,
                        $"TrollSaddle.LateUpdate: returns (line 224) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        Vector3 local = _troll.transform.InverseTransformPoint(p.transform.position);
        if (_samples++ > 0)
        {
            float step = Vector3.Distance(local, _lastLocal);
            _stepMax = Mathf.Max(_stepMax, step);
            // D-201 (g16b-2 ride-shake-still: 14 cm, the log did not say what the troll's body was doing): every big
            // step names the troll's animation, how far its body turned since the last frame and its speed, so a bone
            // animation can be told from a turning body or a late rider
            float turn = Mathf.Abs(Mathf.DeltaAngle(_lastYaw, _troll.transform.eulerAngles.y));
            if (step > 0.04f && _bigCount++ < 6)
            {
                _big.Append(
                    $" [t {Time.time - _sampleStart:F2} step {step * 100f:F1} cm, dt {Time.deltaTime * 1000f:F0} ms, " +
                    $"delta {local - _lastLocal:F2}, body turned {turn:F2} deg, anim {AnimState()}]");
            }
        }

        _lastYaw = _troll.transform.eulerAngles.y;
        _lastLocal = local;
        _gapMax = Mathf.Max(_gapMax, Vector3.Distance(p.transform.position, Seat.position));
        HalterVisual halter = _troll.GetComponent<HalterVisual>();
        if (halter != null)
        {
            _anchorGapMax = Mathf.Max(_anchorGapMax, halter.AnchorGap);
            _speedMax = Mathf.Max(_speedMax, new Vector2(_troll.GetVelocity().x, _troll.GetVelocity().z).magnitude);
            bool attacking = _human != null && _human.InAttack();
            if (attacking)
            {
                AttackFrames++;
                _anchorGapAttackMax = Mathf.Max(_anchorGapAttackMax, halter.AnchorGap);
            }

            Tilt.Frame(_troll.transform, p.transform, halter.SeatAnchor, attacking, Time.time);
        }
    }

    private void OnDestroy()
    {
        if (_body != null)
        {
            _body.interpolation = _oldInterpolation;
        }

        // T-217 R7: only what THIS saddle switched off comes back on (each was enabled when it was caught, so "on" is
        // its state from before the ride); a component that is gone, or that something else has switched on again
        // meanwhile, is left alone and said so
        int restored = 0, leftAlone = 0;
        foreach (MonoBehaviour mb in _suspended)
        {
            if (mb != null && !mb.enabled)
            {
                mb.enabled = true;
                restored++;
            }
            else
            {
                leftAlone++;
            }
        }

        ModLog.Info(
            $"TrollSaddle: ride over - {restored} paused behaviour(s) switched on again, {leftAlone} left alone " +
            $"(gone or already on), body interpolation back to {_oldInterpolation}");
        _suspended.Clear();
    }

    /// The rider's controls: walk, look, run. The troll's attacks come from the mouse buttons (Update), not from here.
    public void ApplyControlls(Vector3 moveDir, Vector3 lookDir, bool run, bool autoRun, bool block)
    {
        if (_troll != null)
        {
            Drive(moveDir, lookDir, run, autoRun, block);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("CameraProbe.ApplyControlls:0", 2d))
        {
            ModLog.Every("CameraProbe.ApplyControlls:0", 2d,
                $"CameraProbe.ApplyControlls: done - inputs (moveDir={moveDir}, lookDir={lookDir}, run={run}, " +
                $"autoRun={autoRun}, block={block})");
        }
    }

    // Turns the rider's input into the troll's walk, run and look direction.
    private void Drive(Vector3 moveDir, Vector3 lookDir, bool run, bool autoRun, bool block)
    {
        if (TestDrive)
        {
            moveDir = _troll.transform.forward;
            lookDir = _troll.transform.forward;
        }

        // the game hands over the input in the rider's own frame (x right, z forward, like the Lox saddle reads it):
        // turn it into a world direction along the camera
        Vector3 flat = lookDir;
        flat.y = 0f;
        flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : _troll.transform.forward;
        UpdateAutoRun(autoRun, block, moveDir);
        Vector3 world = WalkDir(moveDir, flat);
        LastMove = world;
        Setting = true;
        _troll.SetMoveDir(world);
        Setting = false;
        _lastRun = (run || AutoRunOn || TestRun) && world != Vector3.zero;
        _troll.SetRun(_lastRun);
        _troll.SetLookDir(FaceDir(flat, world));
        if (world == Vector3.zero)
        {
            CalmIdle();
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.Drive:0", 2d))
        {
            ModLog.Every("TrollSaddle.Drive:0", 2d, $"TrollSaddle.Drive: done - world {world}, run {_lastRun} - inputs (moveDir={moveDir}, lookDir={lookDir})");
        }
    }

    // 2026-11-06 (user: "the troll does not follow autorun"): the game clears the autorun flag for a doodad
    // controller, so the toggle lives here: the key switches it on / off, S or block switches it off, and while it is
    // on the troll walks the way the camera looks when no key is held.
    private void UpdateAutoRun(bool autoRun, bool block, Vector3 moveDir)
    {
        if (autoRun && !_prevAuto)
        {
            AutoRunOn = !AutoRunOn;
        }

        _prevAuto = autoRun;
        if (block || moveDir.z < -0.5f)
        {
            AutoRunOn = false;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.UpdateAutoRun:0", 2d))
        {
            ModLog.Every("TrollSaddle.UpdateAutoRun:0", 2d, $"TrollSaddle.UpdateAutoRun: done - auto run {AutoRunOn} - inputs (autoRun={autoRun}, block={block}, moveDir={moveDir})");
        }
    }

    // The world direction the troll walks: S alone stops (a troll does not walk backwards); anything else walks the
    // way the camera and keys say; with no key held, auto run walks the way the camera looks.
    private Vector3 WalkDir(Vector3 moveDir, Vector3 flat)
    {
        Vector3 world = Vector3.zero;
        if (TestDrive)
        {
            world = _troll.transform.forward;
        }
        else if (moveDir.sqrMagnitude > 0.01f && !(moveDir.z < -0.5f && Mathf.Abs(moveDir.x) < 0.5f))
        {
            world = (Quaternion.LookRotation(flat) * moveDir).normalized;
        }

        if (AutoRunOn && world == Vector3.zero && !TestDrive)
        {
            world = flat;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.WalkDir:390", 2d))
        {
            ModLog.Every("TrollSaddle.WalkDir:390", 2d, $"TrollSaddle.WalkDir: returns {world} (line 390) - inputs (moveDir={moveDir}, flat={flat})");
        }

        return world;
    }

    // 2026-11-28 (repeat runs a38sttfix1-5: a troll that was mounted while it walked kept turning towards the camera
    // for 2.5 s and swung the rider's hips +-5 cm): with no input the troll keeps its own heading; only the rider's
    // steering (and an attack, which aims where the camera looks) turns it.
    private Vector3 FaceDir(Vector3 flat, Vector3 world)
    {
        bool attacking = _human != null && _human.InAttack();
        Vector3 faceDir = _troll.transform.forward;
        if (attacking)
        {
            faceDir = flat;
        }
        else if (world != Vector3.zero)
        {
            faceDir = world;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.FaceDir:414", 2d))
        {
            ModLog.Every("TrollSaddle.FaceDir:414", 2d, $"TrollSaddle.FaceDir: returns {faceDir} (line 414) - inputs (flat={flat}, world={world})");
        }

        return faceDir;
    }

    /// The game calls this when the rider lets go of the control (the Use key): the ride ends like a normal dismount.
    public void OnUseStop(Player player)
    {
        string seatDistance = player != null && Seat != null
            ? Vector3.Distance(player.transform.position, Seat.position).ToString("F1")
            : "?";
        ModLog.Info(
            $"TrollSaddle: the game released the rider's control (Use key or too far from the " +
            $"seat:" +
            $" {seatDistance} m) - the ride ends");
        RideSession.End(player, EndReason.PlayerDismounted);
    }

    public Component GetControlledComponent()
    {
        {
            Character getControlledComponent = _troll;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TrollSaddle.GetControlledComponent: returns {getControlledComponent} (line 439)");
            }

            return getControlledComponent;
        }
    }

    public Vector3 GetPosition()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CameraProbe.GetPosition", 2d))
        {
            ModLog.Every("CameraProbe.GetPosition", 2d,
                $"CameraProbe.GetPosition: entered (tick {Environment.TickCount})");
        }

        // the game stops doodad control when the rider is further than the interact distance from this point: the seat
        // is where the rider is, the troll's feet are 6 m below
        {
            Vector3 getPosition = transform.position;
            if (Seat != null)
            {
                getPosition = Seat.position;
            }
            else if (_troll != null)
            {
                getPosition = _troll.transform.position;
            }

            if (RuleLog.IsOn() && ModLog.IsDue("CameraProbe.GetPosition:470", 2d))
            {
                ModLog.Every("CameraProbe.GetPosition:447", 2d,
                    $"CameraProbe.GetPosition: returns {getPosition} (line 470)");
            }

            return getPosition;
        }
    }

    public bool IsValid()
    {
        {
            bool isValid = _troll != null && !_troll.IsDead();
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollSaddle.IsValid:483", 2d, $"TrollSaddle.IsValid: returns {isValid} (line 483)");
            }

            return isValid;
        }
    }

    /// Lab only: what the troll's animator plays (clip, normalised time, transition), whether it attacks and how fast
    /// it moves
    /// - for the big-step log.
    private string AnimState()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.AnimState", 2d))
        {
            ModLog.Every("TrollSaddle.AnimState", 2d, $"TrollSaddle.AnimState: entered (tick {Environment.TickCount})");
        }

        Animator an = _troll != null ? _troll.GetComponentInChildren<Animator>() : null;
        if (an == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.AnimState:507", 2d))
                {
                    ModLog.Every("TrollSaddle.AnimState:47", 2d,
                        $"TrollSaddle.AnimState: returns \"no animator\" (line 507) (tick {Environment.TickCount})");
                }

                return "no animator";
            }
        }

        AnimatorClipInfo[] clips = an.GetCurrentAnimatorClipInfo(0);
        string clip = clips.Length > 0 && clips[0].clip != null ? clips[0].clip.name : "-";
        {
            string animState =
                $"{clip} {an.GetCurrentAnimatorStateInfo(0).normalizedTime:F2}" +
                $"{(an.IsInTransition(0) ? " (in transition)" : "")}" +
                $"{(_human != null && _human.InAttack() ? ", attacking" : "")}, " +
                $"speed {_troll.GetVelocity().magnitude:F2} m/s";
            if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.AnimState:525", 2d))
            {
                ModLog.Every("TrollSaddle.AnimState:52", 2d,
                    $"TrollSaddle.AnimState: returns {animState} (line 525)");
            }

            return animState;
        }
    }

    // Lab only (user 2026-11-06 "there is some jitter still"): how smoothly the CAMERA moves while riding - sampled
    // after the game camera has been placed for the frame.
    private void CameraFrame()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.CameraFrame", 2d))
        {
            ModLog.Every("TrollSaddle.CameraFrame", 2d,
                $"TrollSaddle.CameraFrame: entered (tick {Environment.TickCount})");
        }

        if (!_sampling || GameCamera.instance == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.CameraFrame:548", 2d))
                {
                    ModLog.Every("TrollSaddle.CameraFrame:209", 2d,
                        $"TrollSaddle.CameraFrame: returns (line 548) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        Vector3 c = GameCamera.instance.transform.position;
        if (_camFrames > 0 || _camLast != Vector3.zero)
        {
            _camSteps.Add(Vector3.Distance(c, _camLast));
            _camFrames++;
        }

        _camLast = c;
    }

    /// Expected outcome: the troll and the seat transform are remembered.
    internal bool Setup(Character troll, Transform seat)
    {
        _troll = troll;
        _human = troll.GetComponent<Humanoid>();
        Seat = seat;
        // 2026-11-06 (lab ride-cam: troll body interpolation None, player body Interpolate, fixed step 20 ms, frames 6
        // - 12 ms): the troll root moved in 50 Hz steps, so the seat, the rider and the camera stepped with it = the
        // jitter the user sees. A ridden troll is interpolated like the player; the old setting comes back when the
        // saddle goes.
        _body = troll.GetComponent<Rigidbody>();
        if (_body != null)
        {
            _oldInterpolation = _body.interpolation;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        ModLog.Verbose($"TrollSaddle: seat on {troll.name} at {(seat != null ? seat.name : "-")}");
        return Seat != null;
    }

    private static bool InputFree()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CameraProbe.InputFree", 2d))
        {
            ModLog.Every("CameraProbe.InputFree", 2d, $"CameraProbe.InputFree: entered (tick {Environment.TickCount})");
        }

        return !(Chat.instance != null && Chat.instance.HasFocus()) && !Console.IsVisible() && !Menu.IsVisible() &&
               !(InventoryGui.instance != null && InventoryGui.IsVisible()) && !TextInput.IsVisible();
    }

    /// The mod's own troll behaviours (farming, recovery, return home, rage, slam, chase, arrival) would drive the
    /// troll under its rider; they are switched off while it is ridden and switched on again when the ride ends. New
    /// ones that start meanwhile (an order, a hit) are caught within half a second.
    private void SuspendBehaviours()
    {
        if (Time.time < _nextSuspend || _troll == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("CameraProbe.SuspendBehaviours:608", 2d))
                {
                    ModLog.Every("CameraProbe.SuspendBehaviours:284", 2d,
                        $"CameraProbe.SuspendBehaviours: returns (line 608) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        _nextSuspend = Time.time + 0.5f;
        foreach (MonoBehaviour mb in _troll.GetComponents<MonoBehaviour>())
        {
            string ns = mb.GetType().Namespace;
            if (mb.enabled && ns != null && ns.StartsWith("SteveTheTroll.Features.Trolls.") &&
                !mb.GetType().Name.StartsWith("Backpack"))
            {
                mb.enabled = false;
                if (!_suspended.Contains(mb))
                {
                    _suspended.Add(mb);
                }

                ModLog.Info($"TrollSaddle: {mb.GetType().Name} paused on the ridden {_troll.name}");
            }
        }
    }

    [DefaultExecutionOrder(32000)]
    private sealed class CameraProbe : MonoBehaviour
    {
        internal TrollSaddle Owner;

        private void LateUpdate()
        {
            if (RuleLog.IsOn() && ModLog.IsDue("CameraProbe.LateUpdate", 2d))
            {
                ModLog.Every("CameraProbe.LateUpdate", 2d,
                    $"CameraProbe.LateUpdate: entered (tick {Environment.TickCount})");
            }

            if (Owner != null)
            {
                Owner.CameraFrame();
            }
        }
    }
}
