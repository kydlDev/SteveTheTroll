// RidingTestHooks.cs - T-213: TestLab hooks of the rideable troll (suite ride-mount-dismount). They drive the ...

using System.Globalization;
using System.Text;
using KydlCore.Common;
using SteveTheTroll.Features.Riding.Domain;
using SteveTheTroll.Features.Riding.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     T-213: TestLab hooks of the rideable troll (suite ride-mount-dismount). They drive the REAL alt-key path
///     (RideInteract.Prefix) and read the real session.
/// </summary>
internal static partial class RidingTestHooks
{
    private const float ShortestLine = 0.3f;

    private const float CentimetresPerMetre = 100f;
    private const float LongestLine = 8f;
    private const int FewestPoints = 2;

    // 2026-11-17 (runs 20261117-152354 and -195055): the lab re-finds a tag ONCE when the relog ends; the troll (moved
    // near the bed at logout) was sometimes not loaded yet, the tag was lost for good and every later check said
    // "'troll' not found" (the meta negative test then passed for the wrong reason). The test remembers the troll's own
    // id before the relog and tags it again once it is loaded.
    private static string _relogTrollId = "";

    /// Puts the halter and seat into the player's inventory. Expected outcome: true when it is there afterwards.
    [TestHook("stt.rideGiveHalter")]
    private static bool GiveHalter()
    {
        Player p = Player.m_localPlayer;
        if (p == null)
        {
            return false;
        }

        if (!RideItem.InInventory(p))
        {
            ItemDrop.ItemData item = p.GetInventory().AddItem(RideRecipe.PrefabName, 1, 1, 0, 0L, "", false);
            ModLog.Verbose($"RidingTestHooks: halter added {item != null}");
        }

        return RideItem.InInventory(p);
    }

    /// Does the player carry the halter and seat? T-213 relog recovery: does the troll's ZDO still say "ridden by the
    /// local player"? Expected outcome: true while riding, false after a dismount or the recovery.
    [TestHook("stt.rideMarkedByMe")]
    private static bool MarkedByMe(GameObject troll)
    {
        Character c = troll != null ? troll.GetComponent<Character>() : null;
        return c != null && Player.m_localPlayer != null &&
               RideSession.RiderOf(c) == Player.m_localPlayer.GetPlayerID();
    }

    /// Remembers the troll's id (stt_id) before a relog. Expected outcome: the id, "" when the object is no tamed troll
    /// with an id.
    [TestHook("stt.rememberTroll")]
    private static string RememberTroll(GameObject troll)
    {
        Character c = troll != null ? troll.GetComponent<Character>() : null;
        _relogTrollId = c != null ? TrollRegistry.IdOf(c) ?? "" : "";
        string objectName = troll != null ? troll.name : "null";
        ModLog.Info("RidingTestHooks: rememberTroll - " + (_relogTrollId.Length > 0
            ? "troll " + _relogTrollId
            : "no troll id (object " + objectName + ")"));
        return _relogTrollId;
    }

    /// Is the remembered troll loaded again (after the relog)? Expected outcome: true once its zone is loaded.
    [TestHook("stt.rememberedTrollLoaded")]
    private static bool RememberedTrollLoaded()
    {
        return _relogTrollId.Length > 0 && TrollRegistry.FindLoaded(_relogTrollId) != null;
    }

    /// The remembered troll, for `as` (tags it again after the relog). Expected outcome: its GameObject; null (logged)
    /// when it is not loaded.
    [TestHook("stt.rememberedTroll")]
    private static GameObject RememberedTroll()
    {
        Character c = _relogTrollId.Length > 0 ? TrollRegistry.FindLoaded(_relogTrollId) : null;
        ModLog.Info("RidingTestHooks: rememberedTroll - troll " +
                    (_relogTrollId.Length > 0 ? _relogTrollId : "(none remembered)") +
                    (c != null ? " found at " + c.transform.position.ToString("F0", CultureInfo.InvariantCulture)
                        : " NOT loaded"));
        return c != null ? c.gameObject : null;
    }

    /// T-213: the mount file as a word: "empty" (no ride stored), "stored" (a ride line) or "other" (anything else).
    [TestHook("stt.rideMountFile")]
    private static string MountFileState()
    {
        string t = RideSession.ReadMountFile().Trim();
        string state = "other";
        if (t.Length == 0)
        {
            state = "empty";
        }
        else if (t.Contains("troll="))
        {
            state = "stored";
        }
        else
        {
            // nothing else to do for this case
        }

        return state;
    }

    /// T-213: the relog recovery's last step ("released", "waiting", "other rider", "new ride", "") plus " (pending)"
    /// while a troll still waits.
    [TestHook("stt.rideRecovery")]
    private static string Recovery()
    {
        return RideRecovery.Last + (RideRecovery.Pending.Length > 0 ? " (pending)" : "");
    }

    [TestHook("stt.rideHasHalter")]
    private static bool HasHalter()
    {
        return RideItem.InInventory(Player.m_localPlayer);
    }

    /// The alternative interact key on this troll, through the real handler. Returns what it decided: "mount",
    /// "dismount", "blocked" or "game" (the game's own handling would run).
    [TestHook("stt.rideAlt")]
    private static string Alt(GameObject troll)
    {
        Tameable t = troll.GetComponent<Tameable>();
        Player p = Player.m_localPlayer;
        if (t == null || p == null)
        {
            return "no troll / player";
        }

        MountVerdict v = RideInteract.VerdictFor(t, p);
        bool result = false;
        bool runGame = RideInteract.Prefix(t, p, false, true, ref result);
        string verdictText = $"blocked ({v})";
        if (v == MountVerdict.Mount)
        {
            verdictText = "mount";
        }
        else if (v == MountVerdict.Dismount)
        {
            verdictText = "dismount";
        }
        else
        {
            // nothing else to do for this case
        }

        return runGame ? $"game ({v})" : $"{verdictText} result {result}";
    }

    /// The hover prompt verdict for this troll ("Mount", "NoHalter", ...).
    [TestHook("stt.rideVerdict")]
    private static string Verdict(GameObject troll)
    {
        Tameable t = troll.GetComponent<Tameable>();
        return t != null && Player.m_localPlayer != null
            ? RideInteract.VerdictFor(t, Player.m_localPlayer).ToString()
            : "none";
    }

    /// Is this client riding that troll now, with the player attached?
    [TestHook("stt.rideRidden")]
    private static bool Ridden(GameObject troll)
    {
        Player p = Player.m_localPlayer;
        Character c = troll.GetComponent<Character>();
        return p != null && c != null && RideSession.IsRidden(c) && p.IsAttached();
    }

    /// Centimetres between the player and the seat point (the player sits on the seat).
    [TestHook("stt.rideSeatDelta")]
    private static int SeatDelta(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        Player p = Player.m_localPlayer;
        return s == null || s.Seat == null || p == null
            ? -1
            : Mathf.RoundToInt(Vector3.Distance(p.transform.position, s.Seat.position) * CentimetresPerMetre);
    }

    /// How many halter parts are on the troll now (BodyParts + HeadParts children); 0 when none.
    [TestHook("stt.rideParts")]
    private static int Parts(GameObject troll)
    {
        int n = 0;
        foreach (Transform t in troll.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "BodyParts" || t.name == "HeadParts")
            {
                n += t.childCount;
            }
        }

        return n;
    }

    /// Both leashes have a line with 14 points that ends at a hand and starts at the troll (lengths in metres as text).
    [TestHook("stt.rideLeashes")]
    private static string Leashes(GameObject troll)
    {
        var sb = new StringBuilder();
        int ok = 0;
        foreach (string n in new[] { "STT_LeashL", "STT_LeashR" })
        {
            LineRenderer lr = HalterVisual.TryFindDeep(troll.transform, n, out Transform a)
                ? a.GetComponent<LineRenderer>()
                : null;
            if (lr == null || lr.positionCount < FewestPoints)
            {
                sb.Append($"{n} missing; ");
                continue;
            }

            float len = Vector3.Distance(lr.GetPosition(0), lr.GetPosition(lr.positionCount - 1));
            sb.Append($"{n} {lr.positionCount} points, {len:F2} m; ");
            if (len > ShortestLine && len < LongestLine)
            {
                ok++;
            }
        }

        return $"{ok} of 2 leashes ok: {sb}";
    }

    /// Starts (on = 1) or stops collecting how far the rider moves inside the troll's frame. Expected outcome: reads
    /// back with stt.rideShake.
    [TestHook("stt.rideSample")]
    private static string Sample(GameObject troll, int on)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        if (s == null)
        {
            return "no saddle";
        }

        s.Sample(on != 0);
        return $"sampling {on != 0}";
    }

    /// 2026-11-15: the rider has been centred on the chair (the correction is frozen). Expected outcome: true a moment
    /// after mounting.
    [TestHook("stt.rideCentred")]
    private static bool RideCentred(GameObject troll)
    {
        HalterVisual v = troll.GetComponent<HalterVisual>();
        return v != null && v.Centred;
    }

    /// 2026-11-15 (user: the rider sat sideways in the chair): how far the rider's hips are off the chair's middle
    /// line, in cm (absolute). Expected outcome: a few cm at most.
    [TestHook("stt.rideSideCm")]
    private static int RideSideCm(GameObject troll)
    {
        HalterVisual v = troll.GetComponent<HalterVisual>();
        return v == null ? -1 : Mathf.RoundToInt(Mathf.Abs(v.HipsSideCm()));
    }

    /// 2026-11-15 (user: the rider's back goes through the chair): how far (cm) the rider's hips still sit too far
    /// back, inside the chair back. Expected outcome: 0. 2026-11-17 (run 20261117-180708 red: 2 cm against max 1, 5 s
    /// after a centring that left 0.0 cm): the hook logs the live numbers it returns - the centring runs once, the
    /// sitting animation moves the hips by a few cm afterwards, so a failure must show both.
    [TestHook("stt.rideIntoBackCm")]
    private static int RideIntoBackCm(GameObject troll)
    {
        HalterVisual v = troll.GetComponent<HalterVisual>();
        if (v == null)
        {
            ModLog.Info("RidingTestHooks: rideIntoBackCm - no HalterVisual on " + troll.name + " (-1)");
            return -1;
        }

        float back = v.HipsIntoBackCm();
        ModLog.Info("RidingTestHooks: rideIntoBackCm - hips " + back.ToString("0.0", CultureInfo.InvariantCulture) +
                    " cm off the chair line front/back, " + v.HipsSideCm().ToString("0.0",
                        CultureInfo.InvariantCulture) +
                    " cm sideways (live; re-centres this ride: " + v.Recentres + ")");
        return Mathf.RoundToInt(back);
    }

    /// 2026-11-15 (user: the name tag flies around): how far (cm) the name tag's anchor (what the game's EnemyHud
    /// reads) is from straight above the ridden troll's root. Expected outcome: 0.
    [TestHook("stt.rideTagSideCm")]
    private static int RideTagSideCm(GameObject troll)
    {
        Character c = troll.GetComponent<Character>();
        if (c == null)
        {
            return -1;
        }

        Vector3 top = c.GetTopPoint();
        Vector3 root = c.transform.position;
        return Mathf.RoundToInt(new Vector2(top.x - root.x, top.z - root.z).magnitude * CentimetresPerMetre);
    }

    /// 2026-11-15: the height (cm) of the name tag's anchor above the troll's root. Expected outcome: the same all ride
    /// long.
    [TestHook("stt.rideTagHeightCm")]
    private static int RideTagHeightCm(GameObject troll)
    {
        Character c = troll.GetComponent<Character>();
        return c == null ? -1 : Mathf.RoundToInt((c.GetTopPoint().y - c.transform.position.y) * CentimetresPerMetre);
    }

    /// The biggest gap between the rider and the seat point since the sampling started, in cm (about 0 when the rider
    /// is pinned to the seat).
    [TestHook("stt.rideGap")]
    private static int Gap(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        if (s != null)
        {
            ModLog.Info($"RidingTestHooks: {s.SampleReport()}");
        }

        return s == null ? -1 : Mathf.RoundToInt(s.GapCm);
    }

    /// D-214 (user 2026-11-10: the rider clipped through the seat while the troll attacked, no test saw it): the
    /// biggest distance between the rider's seat point and the bone anchor it follows, since the sampling started, in
    /// cm. Expected outcome: 0 when the seat is exactly on the bone, a few cm when idle easing is on. The fastest
    /// ground speed of the ridden troll since the last stt.rideDrive, in cm/s.
    [TestHook("stt.rideSpeedMax")]
    private static int SpeedMax(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? -1 : Mathf.RoundToInt(s.SpeedMaxCm);
    }

    /// D-216: how often something other than the saddle set the ridden troll's move direction since the last
    /// stt.rideDrive (the farming brain used to do it every tick).
    [TestHook("stt.rideForeignMoveSets")]
    private static int ForeignMoveSets(GameObject troll)
    {
        return TrollSaddle.ForeignMoveSets;
    }

    /// T-217 R3: the biggest angle (whole degrees, rounded up) between the rider's lean and the seat's lean in attack
    /// frames since the sampling started. Expected outcome: a few degrees when the rider leans with the seat; about the
    /// seat's own lean (stt.rideSeatTiltAttack) when the rider stays upright.
    [TestHook("stt.rideTiltGapAttack")]
    private static int TiltGapAttack(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? -1 : Mathf.CeilToInt(s.Tilt.GapDegMax);
    }

    /// User 2026-11-10 10:37 (the rider is not glued to the chair): the biggest angle (whole degrees, rounded up)
    /// between the rider's lean and the seat's lean in ANY sampled frame since stt.rideSample. Expected outcome: about
    /// 0 for a rider who sits ON the chair whatever the troll's body does.
    [TestHook("stt.rideTiltGap")]
    private static int TiltGap(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? -1 : Mathf.CeilToInt(s.Tilt.GapDegAllMax);
    }

    /// T-217 R3: how far (whole degrees, rounded down) the seat itself leaned in attack frames - 0 means the attack
    /// never leaned the seat and the tilt gap proves nothing.
    [TestHook("stt.rideSeatTiltAttack")]
    private static int SeatTiltAttack(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? -1 : Mathf.FloorToInt(s.Tilt.AnchorTiltDegMax);
    }

    /// T-217 R2 / R5: the biggest flat distance (cm) of the ridden troll's root from the place where it settled, in any
    /// period without rider input since the last stt.rideSample / stt.rideStillReset. Expected outcome: a few cm for a
    /// standing troll; metres when something else moves it.
    [TestHook("stt.rideDrift")]
    private static int Drift(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? -1 : Mathf.CeilToInt(s.Still.DriftCm);
    }

    /// User 2026-11-28 (lab run q1stev1): the troll's speed on the ground in cm/s with or without a saddle (rideSpeedXZ
    /// only exists while it is ridden). Expected outcome: -1 when there is no troll.
    [TestHook("stt.trollSpeedCm")]
    private static int TrollSpeedCm(GameObject troll)
    {
        Character c = troll != null ? troll.GetComponent<Character>() : null;
        if (c == null)
        {
            return -1;
        }

        Vector3 v = c.GetVelocity();
        return Mathf.RoundToInt(new Vector2(v.x, v.z).magnitude * CentimetresPerMetre);
    }

    /// T-217 R5: the ridden troll's flat (XZ) speed now, cm/s.
    [TestHook("stt.rideSpeedXZ")]
    private static int SpeedXZ(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? -1 : Mathf.CeilToInt(s.Still.SpeedXZCm);
    }

    /// T-217 R5: what the saddle's standing watch says now: "Driven", "Settling", "Still" or "Drifting".
    [TestHook("stt.rideStill")]
    private static string StillNow(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? "no saddle" : s.Still.Last.ToString();
    }

    /// T-217 R5: forgets the biggest drift (a new standing measurement starts). Expected outcome: 0.
    [TestHook("stt.rideStillReset")]
    private static int StillReset(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? -1 : Mathf.RoundToInt(s.Still.Reset());
    }

    /// T-217 R5: is the saddle's autorun toggle on (1) or off (0)? A latched autorun is "driven", not drift.
    [TestHook("stt.rideAutoRun")]
    private static int AutoRun(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        int autoRun = -1;
        if (s != null)
        {
            autoRun = s.AutoRunOn ? 1 : 0;
        }

        return autoRun;
    }
}
