// GuardTestHooks.cs - Test hooks: does a troll guard its player

using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>Test hooks: does a troll guard its player.</summary>
internal static class GuardTestHooks
{
    private const float LogPause = 2f;
    private static float _nextKillLog;
    private static float _nextSnapshotLog;

    /// D-175 (guard-mob): the mob goes for the player AT EVERY POLL (the game's own AI may drop a target it cannot
    /// sense; the real TrollGuard scan runs 4 times a second and only needs to see it once) and the answer is what the
    /// troll targets. The guard's own scan still decides - nothing here calls it. Expected outcome: the prefab name the
    /// troll targets.
    [TestHook("stt.guardTargetOf")]
    internal static string GuardTargetOf(GameObject mob, GameObject troll)
    {
        CombatTestHooks.MobTargetsPlayer(mob);
        return CombatTestHooks.Target(troll);
    }

    /// stt.guardKill for the creature stt.spawnMob made last: a named parameter cannot be resolved once the creature is
    /// destroyed (the lab says 'not found'), and a kill destroys it. Expected outcome: "dead" once it is dead / gone,
    /// else "alive".
    [TestHook("stt.guardKillLast")]
    internal static string GuardKillLast(GameObject troll)
    {
        return GuardKill(CombatTestHooks.LastMob, troll);
    }

    /// D-176: one line that places a guard fight on the decision tree - AI target, forced target, combat state (chase /
    /// rage / none), farmer, troll-to-creature distance, both no-hit states, the chase's swings / last blocker, and the
    /// creature's health. Logged at most every 2 s. Expected outcome: none.
    internal static void LogSnapshot(GameObject troll, string phase)
    {
        if (Time.time < _nextSnapshotLog)
        {
            return;
        }

        _nextSnapshotLog = Time.time + LogPause;
        Character t = troll != null ? troll.GetComponent<Character>() : null;
        Character m = CombatTestHooks.LastMob != null ? CombatTestHooks.LastMob.GetComponent<Character>() : null;
        if (t == null)
        {
            ModLog.Info("GuardTestHooks: snapshot (" + phase + ") - the troll is gone");
            return;
        }

        string mob = "creature gone";
        if (m != null)
        {
            Vector3 d = m.transform.position - t.transform.position;
            d.y = 0f;
            mob = "creature " + d.magnitude.ToString("F1", CultureInfo.InvariantCulture) + " m away, health "
                  + m.GetHealth().ToString("F0", CultureInfo.InvariantCulture) + " / " +
                  m.GetMaxHealth().ToString("F0", CultureInfo.InvariantCulture) + ", creature in no-hit zone " +
                  TrollNoHit.InZone(m.transform.position);
        }

        TrollChase ch = troll.GetComponent<TrollChase>();
        string chaseInfo = ", no chase";
        if (ch != null)
        {
            string heightDiff =
                m != null
                    ? (m.transform.position.y - t.transform.position.y).ToString("F1",
                        CultureInfo.InvariantCulture) + " m"
                    : "-";
            chaseInfo = ", chase swings " + ch.Swings + ", last blocker '" + ch.LastBlocker + "', last swing '" +
                        ch.LastSwing + "', height difference to the creature " + heightDiff;
        }

        ModLog.Info("GuardTestHooks: snapshot (" + phase + ") - " + TrollGuard.Describe(t) + ", combat state " +
                    CombatState(troll) + ", " + mob + ", troll in no-hit zone " +
                    TrollNoHit.InZone(t.transform.position) + ", troll speed " +
                    t.GetVelocity().magnitude.ToString("F1", CultureInfo.InvariantCulture) + " m/s" + chaseInfo);
    }

    /// D-176 (guard-mob-kills: "never hurt" did not say where the chase stopped): true once the troll is within
    /// `metres` (flat) of the creature stt.spawnMob made last, or the creature is dead / gone. Logs the distance once a
    /// second, so the log shows the approach (target assigned -> distance falls -> within reach -> swing -> damage ->
    /// dead). Expected outcome: true when near.
    [TestHook("stt.trollNearLastMob")]
    internal static bool TrollNearLastMob(GameObject troll, float metres)
    {
        Character c = CombatTestHooks.LastMob != null ? CombatTestHooks.LastMob.GetComponent<Character>() : null;
        if (c == null || c.IsDead())
        {
            return true;
        }

        Vector3 d = c.transform.position - troll.transform.position;
        d.y = 0f;
        if (Time.time >= CombatTestHooks.NextNearLog)
        {
            CombatTestHooks.NextNearLog = Time.time + 1f;
            ModLog.Info("GuardTestHooks: the troll is " + d.magnitude.ToString("F1", CultureInfo.InvariantCulture)
                                                        + " m from the creature (wants " +
                                                        metres.ToString("F1", CultureInfo.InvariantCulture) +
                                                        " m), real speed " +
                                                        troll.GetComponent<Character>().GetVelocity()
                                                            .magnitude.ToString("F1", CultureInfo.InvariantCulture) +
                                                        " m/s");
        }

        CombatTestHooks.MobTargetsPlayer(CombatTestHooks.LastMob);
        LogSnapshot(troll, "approach");
        return d.magnitude <= metres;
    }

    /// D-175 (run 194722, spot-return: a wild Greyling went for the player, the guard gave the troll that target, and
    /// the troll then stood at 0.0 m/s for 75 s - it never reached the creature, never swung, never went back to work):
    /// the mob keeps going for the player (as an aggressive one does) and the answer says whether the TROLL killed it -
    /// "dead" or "alive". Logs where the troll is relative to the mob every 2 s, so a stalled troll shows. Expected
    /// outcome: "dead" once the mob is dead / gone.
    [TestHook("stt.guardKill")]
    internal static string GuardKill(GameObject mob, GameObject troll)
    {
        Character c = mob != null ? mob.GetComponent<Character>() : null;
        if (c == null || c.IsDead())
        {
            return "dead";
        }

        CombatTestHooks.MobTargetsPlayer(mob);
        if (Time.time >= _nextKillLog && troll != null)
        {
            _nextKillLog = Time.time + LogPause;
            Vector3 d = mob.transform.position - troll.transform.position;
            d.y = 0f;
            MonsterAI ai = troll.GetComponent<MonsterAI>();
            Character t = ai != null ? CombatTestHooks.TargetOf(ai) : null;
            TrollChase chase = troll.GetComponent<TrollChase>();
            ModLog.Info("GuardTestHooks: guard-kill - the " + Utils.GetPrefabName(mob) + " is " +
                        d.magnitude.ToString("F1", CultureInfo.InvariantCulture) +
                        " m from the troll, no-hit zone " + TrollNoHit.InZone(troll.transform.position) + ", swings " +
                        (chase != null ? chase.Swings.ToString() : "-") + ", last blocker '" +
                        (chase != null ? chase.LastBlocker : "") + "', its target '" +
                        (t != null ? Utils.GetPrefabName(t.gameObject) : "") + "', forced " +
                        TrollGuard.HasForced(troll.GetComponent<Character>()) + ", farmer " +
                        (troll.GetComponent<TrollFarmer>() != null) + ", combat " + CombatState(troll) +
                        ", mob health " +
                        c.GetHealth().ToString("F0", CultureInfo.InvariantCulture));
        }

        return "alive";
    }

    /// What combat drives the troll now: rage / slam / chase / none.
    [TestHook("stt.combatState")]
    internal static string CombatState(GameObject troll)
    {
        if (troll.GetComponent<TrollRage>() != null)
        {
            return "rage";
        }

        if (troll.GetComponent<TrollSlam>() != null)
        {
            return "slam";
        }

        if (troll.GetComponent<TrollChase>() != null)
        {
            return "chase";
        }

        return "none";
    }
}
