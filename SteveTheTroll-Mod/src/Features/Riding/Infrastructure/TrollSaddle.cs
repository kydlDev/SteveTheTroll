// TrollSaddle.cs - T-213: put on a ridden troll (modelled on the game's Sadle). The player's controls ...

using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System;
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
    private const float BigStepMetres = 0.04f;
    private const float NoStick = 0.01f;
    private const float MillisecondsPerSecond = 1000f;

    private const float HalfStick = 0.5f;
    private const float TinySquare = 0.0001f;
    private const double StatusPause = 10d;
    private const int BigStepLogs = 6;
    private const float CentimetresPerMetre = 100f;

    private readonly StringBuilder _big = new();
    private readonly List<float> _camSteps = new();

    private readonly List<MonoBehaviour> _suspended = new();

    private float
        _anchorGapMax,
        _anchorGapAttackMax; // D-214: seat point vs the bone anchor (m), overall and while the troll attacks

    private int _bigCount;

    private Rigidbody _body;
    private int _camFrames;
    private int _camStutter;
    private Vector3 _camLast;
    private float _camSum;
    private float _camSumSq;
    private float _camMax;
    private float _gapMax;
    private float _stepMax;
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

    /// True while the saddle itself sets the troll's move direction (the trace patch ignores that).
    internal static bool Setting { get; set; }

    /// True while the saddle itself starts an attack (the block patch lets that one through).
    internal static bool Attacking { get; set; }

    /// D-216: how many times something other than the saddle set the ridden troll's move direction (the trace patch
    /// counts them); must stay 0.
    internal static int ForeignMoveSets { get; set; }

    /// Lab: the autorun toggle as the saddle sees it.
    internal bool AutoRunOn { get; private set; }

    internal Transform Seat { get; private set; }

    /// T-217 R2 / R5: the troll's root while the rider asks for nothing (drift, flat speed, verdict).
    internal RideStillWatch Still { get; } = new();

    /// T-217 R3, lab: the rider's lean against the seat's lean during attacks.
    internal RideTiltProbe Tilt { get; } = new();

    internal float GapCm => _gapMax * CentimetresPerMetre;

    internal float StepCm => _stepMax * CentimetresPerMetre;

    /// D-214: the biggest distance (cm) between the rider's seat point and the bone anchor it follows since the
    /// sampling started (the old rideGap compares the rider with the seat point, which is pinned to it by construction
    /// - it could not see a seat that stays behind the bone).
    internal float AnchorGapCm => _anchorGapMax * CentimetresPerMetre;

    /// D-214: the same, only for frames in which the troll was in an attack.
    internal float AnchorGapAttackCm => _anchorGapAttackMax * CentimetresPerMetre;

    /// D-214: frames sampled while the troll was in an attack (0 = the lab never saw an attack, so the attack gap
    /// proves nothing).
    internal int AttackFrames { get; private set; }

    /// D-214 (user 2026-11-10: "are the trolls walking slower than 125 % / 150 % when I ride them? it feels so slow"):
    /// the fastest speed seen while ridden, in cm/s.
    internal float SpeedMaxCm => _speedMax * CentimetresPerMetre;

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

        if (RuleLog.Due("CameraProbe.Update:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CameraProbe.Update:0", RuleLog.StatusSeconds, $"CameraProbe.Update: live {live} (tick {Environment.TickCount})");
        }
    }

    private void LateUpdate()
    {
        if (RuleLog.Due("TrollSaddle.LateUpdate", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.LateUpdate", RuleLog.StatusSeconds,
                $"TrollSaddle.LateUpdate: entered (tick {Environment.TickCount})");
        }

        Player p = Player.m_localPlayer;
        if (!_sampling || p == null || _troll == null || Seat == null)
        {
            RuleLog.Decision("TrollSaddle.LateUpdate:224", "nothing to do");
            return;
        }

        Vector3 local = _troll.transform.InverseTransformPoint(p.transform.position);
        SampleStep(local);

        _lastYaw = _troll.transform.eulerAngles.y;
        _lastLocal = local;
        _gapMax = Mathf.Max(_gapMax, Vector3.Distance(p.transform.position, Seat.position));
        HalterVisual halter = _troll.GetComponent<HalterVisual>();
        SampleHalter(halter, p);
    }

    private void SampleHalter(HalterVisual halter, Player p)
    {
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

        if (RuleLog.Due("TrollSaddle.SampleHalter", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.SampleHalter", RuleLog.StatusSeconds, $"TrollSaddle.SampleHalter: gap {_anchorGapMax} m, speed {_speedMax} m/s");
        }
    }

    private void SampleStep(Vector3 local)
    {
        if (_samples++ > 0)
        {
            float step = Vector3.Distance(local, _lastLocal);
            _stepMax = Mathf.Max(_stepMax, step);
            // D-201 (g16b-2 ride-shake-still: 14 cm, the log did not say what the troll's body was doing): every big
            // step names the troll's animation, how far its body turned since the last frame and its speed, so a bone
            // animation can be told from a turning body or a late rider
            float turn = Mathf.Abs(Mathf.DeltaAngle(_lastYaw, _troll.transform.eulerAngles.y));
            if (step > BigStepMetres && _bigCount++ < BigStepLogs)
            {
                _big.Append(
                    $" [t {Time.time - _sampleStart:F2} step {step * CentimetresPerMetre:F1} cm, dt {Time.deltaTime * MillisecondsPerSecond:F0} ms, " +
                    $"delta {local - _lastLocal:F2}, body turned {turn:F2} deg, anim {AnimState()}]");
            }
        }

        if (RuleLog.Due("TrollSaddle.SampleStep", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.SampleStep", RuleLog.StatusSeconds, $"TrollSaddle.SampleStep: {_samples} sample(s), biggest step {_stepMax} m");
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
        int restored = 0;
        int leftAlone = 0;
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

        if (RuleLog.Due("CameraProbe.ApplyControlls:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CameraProbe.ApplyControlls:0", RuleLog.StatusSeconds,
                $"CameraProbe.ApplyControlls: done - inputs (moveDir={moveDir}, lookDir={lookDir}, run={run}, " +
                $"autoRun={autoRun}, block={block})");
        }
    }

    /// The game calls this when the rider lets go of the control (the Use key): the ride ends like a normal dismount.
    public void OnUseStop(Player player)
    {
        string seatDistance = player != null && Seat != null
            ? Vector3.Distance(player.transform.position, Seat.position).ToString("F1", CultureInfo.InvariantCulture)
            : "?";
        ModLog.Info(
            $"TrollSaddle: the game released the rider's control (Use key or too far from the " +
            $"seat:" +
            $" {seatDistance} m) - the ride ends");
        RideSession.End(player, EndReason.PlayerDismounted);
    }

    public Component GetControlledComponent()
    {
        Character getControlledComponent = _troll;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollSaddle.GetControlledComponent: returns {getControlledComponent}");
        }

        return getControlledComponent;
    }

    public Vector3 GetPosition()
    {
        if (RuleLog.Due("CameraProbe.GetPosition", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CameraProbe.GetPosition", RuleLog.StatusSeconds,
                $"CameraProbe.GetPosition: entered (tick {Environment.TickCount})");
        }

        // the game stops doodad control when the rider is further than the interact distance from this point: the seat
        // is where the rider is, the troll's feet are 6 m below
        Vector3 getPosition = transform.position;
        if (Seat != null)
        {
            getPosition = Seat.position;
        }
        else if (_troll != null)
        {
            getPosition = _troll.transform.position;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("CameraProbe.GetPosition:470", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CameraProbe.GetPosition:470", RuleLog.StatusSeconds,
                $"CameraProbe.GetPosition: returns {getPosition}");
        }

        return getPosition;
    }

    // T-217 R2 / R5: the root is watched while nothing is asked of the troll (a zero move direction does not prove it
    // stands). T-217 R8: the two status texts are only built when they are due (they were formatted every frame).
    private void Watch()
    {
        bool driven = LastMove != Vector3.zero || AutoRunOn || _human.InAttack();
        bool thrown = _troll.IsStaggering() || !_troll.IsOnGround() || _troll.IsSwimming();
        bool movementExpected = driven || thrown;
        StillVerdict still = Still.Tick(_troll, movementExpected, Time.time);
        LogDetail(still);
        if (ModLog.IsDue("TrollSaddle.status", StatusPause))
        {
            ModLog.Every("TrollSaddle.status", StatusPause,
                $"TrollSaddle: {_troll.name} ridden, last move {LastMove:F2}, attacking {_human.InAttack()}");
        }

        if (RuleLog.Due("TrollSaddle.Watch:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.Watch:0", RuleLog.StatusSeconds, $"TrollSaddle.Watch: done - verdict {still}");
        }
    }

    // everything that decides whether the troll moves, in one line
    private void LogDetail(StillVerdict still)
    {
        if (RuleLog.Due("TrollSaddle.detail", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.detail", RuleLog.StatusSeconds,
                $"TrollSaddle: detail - owner {TrollIs.Ours(_troll.GetComponent<ZNetView>())}, move dir in " +
                $"effect {_troll.GetMoveDir():F2}, last asked {LastMove:F2}, run asked {_lastRun}, " +
                $"autorun {AutoRunOn}, running {_troll.IsRunning()}, run speed in use {_troll.m_runSpeed:F1} " +
                $"jog {_troll.m_speed:F1} m/s, can move {_troll.CanMove()}, " +
                $"staggering {_troll.IsStaggering()}, in attack {_human.InAttack()}, on " +
                $"ground {_troll.IsOnGround()}, speed {_troll.GetVelocity().magnitude:F2} m/s " +
                $"(flat {Still.SpeedXZCm / CentimetresPerMetre:F2} m/s), standing verdict {still} (biggest " +
                $"drift with no input {Still.DriftCm:F0} cm), foreign move sets {ForeignMoveSets}, " +
                $"swimming {_troll.IsSwimming()}, tamed {_troll.IsTamed()}");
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

        if (RuleLog.Due("TrollSaddle.FireAttack:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.FireAttack:0", RuleLog.StatusSeconds,
                $"TrollSaddle.FireAttack: done - primary {primary}, secondary {secondary}");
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollSaddle.attack", 1d,
                $"TrollSaddle: {(secondary ? "secondary" : "primary")} attack asked - started {started}, " +
                $"weapon {(weapon != null ? weapon.m_shared.m_name : "none")}");
        }

        if (RuleLog.Due("TrollSaddle.Swing:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.Swing:0", RuleLog.StatusSeconds,
                $"TrollSaddle.Swing: done - started {started} - inputs (secondary={secondary})");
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
        flat = flat.sqrMagnitude > TinySquare ? flat.normalized : _troll.transform.forward;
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

        if (RuleLog.Due("TrollSaddle.Drive:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.Drive:0", RuleLog.StatusSeconds,
                $"TrollSaddle.Drive: done - world {world}, run {_lastRun} - inputs (moveDir={moveDir}, " +
                $"lookDir={lookDir})");
        }
    }

    // 2026-11-06 (user: "the troll does not follow autorun"): the game clears the autorun flag for a doodad controller,
    // so the toggle lives here: the key switches it on / off, S or block switches it off, and while it is on the troll
    // walks the way the camera looks when no key is held.
    private void UpdateAutoRun(bool autoRun, bool block, Vector3 moveDir)
    {
        if (autoRun && !_prevAuto)
        {
            AutoRunOn = !AutoRunOn;
        }

        _prevAuto = autoRun;
        if (block || moveDir.z < -HalfStick)
        {
            AutoRunOn = false;
        }

        if (RuleLog.Due("TrollSaddle.UpdateAutoRun:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.UpdateAutoRun:0", RuleLog.StatusSeconds,
                $"TrollSaddle.UpdateAutoRun: done - auto run {AutoRunOn} - inputs (autoRun={autoRun}, block={block}, " +
                $"moveDir={moveDir})");
        }
    }

    // The world direction the troll walks: S alone stops (a troll does not walk backwards); anything else walks the way
    // the camera and keys say; with no key held, auto run walks the way the camera looks.
    private Vector3 WalkDir(Vector3 moveDir, Vector3 flat)
    {
        Vector3 world = Vector3.zero;
        if (TestDrive)
        {
            world = _troll.transform.forward;
        }
        else if (moveDir.sqrMagnitude > NoStick && !(moveDir.z < -HalfStick && Mathf.Abs(moveDir.x) < HalfStick))
        {
            world = (Quaternion.LookRotation(flat) * moveDir).normalized;
        }
        else
        {
            // nothing else to do for this case
        }

        if (AutoRunOn && world == Vector3.zero && !TestDrive)
        {
            world = flat;
        }

        if (RuleLog.Due("TrollSaddle.WalkDir:390", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.WalkDir:390", RuleLog.StatusSeconds,
                $"TrollSaddle.WalkDir: returns {world} - inputs (moveDir={moveDir}, flat={flat})");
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
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("TrollSaddle.FaceDir:414", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.FaceDir:414", RuleLog.StatusSeconds,
                $"TrollSaddle.FaceDir: returns {faceDir} - inputs (flat={flat}, world={world})");
        }

        return faceDir;
    }
}
