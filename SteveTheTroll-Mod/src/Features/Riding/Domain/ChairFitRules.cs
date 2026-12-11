using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Riding.Domain;

/// <summary>
///     2026-11-17 (user: "re-run the centering once more if the back is detected 2 cm outside", "the limit starts from
///     the inside of the chair", "glue the back of the player to the chair or a bit forward"; lab run 20261117-180708:
///     the back was 2 cm inside the chair back 5 s after a centring that left 0.0 cm). Distances are in metres along
///     the troll's forward axis; 0 = the INSIDE face of the chair back (the cantle). The rider's back = hips centre
///     minus the hips depth. Game-free: HalterCentring measures, these rules decide.
/// </summary>
internal static class ChairFitRules
{
    /// Where the centring puts the rider's back: this far in front of the chair back's inside face ("glued, a bit
    /// forward").
    internal const float ForwardMarginM = 0.015f;

    /// The rider's back this far INSIDE the chair back (behind its inside face) starts the centring again.
    internal const float RecentreAtM = 0.02f;

    /// The centring is settled when both remaining errors are below this.
    internal const float SettledM = 0.01f;

    /// How often (s) a finished centring checks the rider's back again.
    internal const float WatchEverySeconds = 0.25f;

    /// The back must be RecentreAtM inside on this many checks IN A ROW (0.75 s) before a new centring: a single pose
    /// while the troll starts walking is not enough (repeat run rep-chair 2026-11-17, rep02: one re-centre at the start
    /// of a walk measured a passing pose and pushed the rider 15 cm sideways).
    internal const int RecentreAfterChecks = 3;

    /// The troll must walk slower than this (flat, m/s) for the centring to measure the rider's hips (user 2026-11-28,
    /// lab run q1stev1: a troll that was still walking at the mount made the hips read 12 cm off, a -12.2 cm correction
    /// was frozen and the rider sat 13.4 cm sideways once the pose settled; a standing troll gives about 1 cm).
    internal const float MeasureBelowSpeedMps = 0.3f;

    /// The centring waits at most this long (s since the mount) for the troll to stand; after that it measures anyway
    /// (a rider who walks on at once still gets centred).
    internal const float MeasureWaitMaxSeconds = 8f;

    /// The centring waits at most this long (s since the mount) for the chair to go calm (the walk animation blending
    /// out, the idle fidget): after that it measures when the troll stands (user 2026-11-29, run padste2:
    /// ride-mount-dismount mounts, waits 2 s and rides off; the chair was calm only after 2.5 s, so the centring waited
    /// for the whole walk and the rider was not centred in time). The sideways re-centre (NeedsSideRecentre) corrects
    /// what a not yet calm chair gets wrong.
    internal const float MeasureCalmWaitMaxSeconds = 1.8f;

    /// The rider's hips this far (m) off the chair's middle line, on RecentreAfterChecks checks in a row while the
    /// troll stands, start the centring again WITH the sideways correction (user 2026-11-28, repeat runs a38stt2-5: a
    /// troll mounted while it walked had the walking pose blend out after the centring froze, the hips ended 11 cm
    /// sideways).
    internal const float SideRecentreAtM = 0.015f;

    /// The troll must turn slower than this (deg/s) for the centring to measure: a troll mounted while it turned swung
    /// the rider's hips +-5 cm for 2.5 s (repeat run a38sttfix3).
    internal const float MeasureBelowTurnDegPerSec = 15f;

    /// The distance (m) from the hips centre to the chair back's inside face that the centring aims for. Expected
    /// outcome: hips depth + the forward margin.
    internal static float TargetGap(float hipsDepth)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.TargetGap", 2d, $"ChairFitRules.TargetGap(hipsDepth={hipsDepth})");
        }

        {
            float targetGap = hipsDepth + ForwardMarginM;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ChairFitRules.TargetGap:64", 2d,
                    $"ChairFitRules.TargetGap: returns {targetGap} (line 64)");
            }

            return targetGap;
        }
    }

    /// How far (m) the rider's back is INSIDE the chair back; 0 when it is in front of the inside face. `gap` = hips
    /// centre to the inside face. Expected outcome: >= 0.
    internal static float IntoBack(float gap, float hipsDepth)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.IntoBack", 2d, $"ChairFitRules.IntoBack(gap={gap}, hipsDepth={hipsDepth})");
        }

        {
            float max = Math.Max(0f, hipsDepth - gap);
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ChairFitRules.IntoBack:72", 2d, $"ChairFitRules.IntoBack: returns {max} (line 72)");
            }

            return max;
        }
    }

    /// The forward correction (m, + = towards the troll's head) still needed to reach the target - both ways, so the
    /// back stays glued to its place. Expected outcome: 0 at the target, + when the back is too far back, - when it
    /// sits too far forward.
    internal static float ForwardError(float gap, float hipsDepth)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.ForwardError", 2d,
                $"ChairFitRules.ForwardError(gap={gap}, hipsDepth={hipsDepth})");
        }

        {
            float forwardError = TargetGap(hipsDepth) - gap;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ChairFitRules.ForwardError:81", 2d,
                    $"ChairFitRules.ForwardError: returns {forwardError} (line 81)");
            }

            return forwardError;
        }
    }

    /// Is the back too far inside the chair back on this check? Expected outcome: true at RecentreAtM or more. (A tenth
    /// of a millimetre of tolerance: 0.17 - 0.15 in float is 0.0199999, and exactly 2 cm must count.)
    internal static bool TooFarInside(float intoBackM)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.TooFarInside", 2d, $"ChairFitRules.TooFarInside(intoBackM={intoBackM})");
        }

        {
            bool tooFarInside = intoBackM >= RecentreAtM - 0.0001f;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ChairFitRules.TooFarInside:89", 2d,
                    $"ChairFitRules.TooFarInside: returns {tooFarInside} (line 89)");
            }

            return tooFarInside;
        }
    }

    /// After the centring finished: start it again? `checksInARow` = how many checks in a row (this one included) found
    /// the back too far inside. Expected outcome: true from the RecentreAfterChecks-th check in a row on.
    internal static bool NeedsRecentre(float intoBackM, int checksInARow)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.NeedsRecentre", 2d,
                $"ChairFitRules.NeedsRecentre(intoBackM={intoBackM}, checksInARow={checksInARow})");
        }

        {
            bool tooFarInside = TooFarInside(intoBackM) && checksInARow >= RecentreAfterChecks;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ChairFitRules.NeedsRecentre:97", 2d,
                    $"ChairFitRules.NeedsRecentre: returns {tooFarInside} (line 97)");
            }

            return tooFarInside;
        }
    }

    /// A new centring after the ride started moves the rider forward / back only: the sideways place found when
    /// mounting stays (rep02). Expected outcome: the sideways error the centring may act on - 0 for a re-run.
    internal static float SideErrorFor(bool rerun, float sideErrorM)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.SideErrorFor", 2d,
                $"ChairFitRules.SideErrorFor(rerun={rerun}, sideErrorM={sideErrorM})");
        }

        {
            float sideErrorFor = rerun ? 0f : sideErrorM;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ChairFitRules.SideErrorFor:105", 2d,
                    $"ChairFitRules.SideErrorFor: returns {sideErrorFor} (line 105)");
            }

            return sideErrorFor;
        }
    }

    /// May the centring measure now? `flatSpeedMps` = the troll's speed on the ground, `sinceMountSeconds` = time since
    /// the mount. Expected outcome: true when the troll stands (below MeasureBelowSpeedMps) or the wait is over
    /// (MeasureWaitMaxSeconds or more).
    internal static bool MayMeasure(float flatSpeedMps, float sinceMountSeconds)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.MayMeasure", 2d,
                $"ChairFitRules.MayMeasure(flatSpeedMps={flatSpeedMps}, sinceMountSeconds={sinceMountSeconds})");
        }

        {
            bool mayMeasure = flatSpeedMps < MeasureBelowSpeedMps || sinceMountSeconds >= MeasureWaitMaxSeconds;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ChairFitRules.MayMeasure:114", 2d,
                    $"ChairFitRules.MayMeasure: returns {mayMeasure} (line 114)");
            }

            return mayMeasure;
        }
    }

    /// Does the troll stand (flat speed below MeasureBelowSpeedMps)? Expected outcome: true below the limit.
    internal static bool Stands(float flatSpeedMps)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.Stands", 2d, $"ChairFitRules.Stands(flatSpeedMps={flatSpeedMps})");
        }

        {
            bool standsResult = flatSpeedMps < MeasureBelowSpeedMps;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ChairFitRules.Stands:121", 2d,
                    $"ChairFitRules.Stands: returns {standsResult} (line 121)");
            }

            return standsResult;
        }
    }

    /// Is the rider too far off the middle line to leave it? Expected outcome: true at SideRecentreAtM or more (either
    /// side).
    internal static bool SideTooFar(float sideM)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.SideTooFar", 2d, $"ChairFitRules.SideTooFar(sideM={sideM})");
        }

        {
            bool sideTooFar = Math.Abs(sideM) >= SideRecentreAtM - 0.0001f;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ChairFitRules.SideTooFar:129", 2d,
                    $"ChairFitRules.SideTooFar: returns {sideTooFar} (line 129)");
            }

            return sideTooFar;
        }
    }

    /// After the centring finished: start it again, sideways included? Expected outcome: true when the troll stands and
    /// the sideways error lasted RecentreAfterChecks checks in a row.
    internal static bool NeedsSideRecentre(float sideM, int checksInARow, bool trollStands)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.NeedsSideRecentre", 2d,
                $"ChairFitRules.NeedsSideRecentre(sideM={sideM}, checksInARow={checksInARow}, " +
                $"trollStands={trollStands})");
        }

        {
            bool needsSideRecentre = trollStands && SideTooFar(sideM) && checksInARow >= RecentreAfterChecks;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ChairFitRules.NeedsSideRecentre:137", 2d,
                    $"ChairFitRules.NeedsSideRecentre: returns {needsSideRecentre} (line 137)");
            }

            return needsSideRecentre;
        }
    }

    /// May the centring measure now, with the turning checked too? Expected outcome: true when the troll stands and
    /// does not turn, or the wait is over (MeasureWaitMaxSeconds).
    internal static bool MayMeasureTurning(float flatSpeedMps, float turnDegPerSec, float sinceMountSeconds)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.MayMeasureTurning", 2d,
                $"ChairFitRules.MayMeasureTurning(flatSpeedMps={flatSpeedMps}, turnDegPerSec={turnDegPerSec}, " +
                $"sinceMountSeconds={sinceMountSeconds})");
        }

        return MayMeasure(flatSpeedMps, sinceMountSeconds) && (Math.Abs(turnDegPerSec) < MeasureBelowTurnDegPerSec ||
                                                               sinceMountSeconds >= MeasureWaitMaxSeconds);
    }

    /// Is the centring done? Expected outcome: true when both errors (sideways, forward) are below SettledM.
    internal static bool Settled(float sideErrorM, float forwardErrorM)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("ChairFitRules.Settled", 2d,
                $"ChairFitRules.Settled(sideErrorM={sideErrorM}, forwardErrorM={forwardErrorM})");
        }

        {
            bool settledResult = Math.Abs(sideErrorM) < SettledM && Math.Abs(forwardErrorM) < SettledM;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("ChairFitRules.Settled:153", 2d,
                    $"ChairFitRules.Settled: returns {settledResult} (line 153)");
            }

            return settledResult;
        }
    }
}
