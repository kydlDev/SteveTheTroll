// CombatTestHooks.cs - D-171: TestLab hooks for combat, orders and unarmed trolls (suite tests defend-*, ...

using System.Globalization;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     D-171: TestLab hooks for combat, orders and unarmed trolls (suite tests defend-*, counter-*, guard-*, nohit-*,
///     walls-*, attack-key-*, unarmed-*). Hits go through the game's own Character.Damage, so the mod's real patches
///     (TrollDefend, TamedTrollStats -> TrollCounter) react exactly as in play.
/// </summary>
internal static partial class CombatTestHooks
{
    private const int MostPresses = 5;
    private const float HealthTolerance = 0.01f;
    private const float AboveGround = 0.3f;

    private const float ArenaClearMetres = 150f;

    internal static readonly AccessTools.FieldRef<MonsterAI, Character> TargetOf =
        AccessTools.FieldRefAccess<MonsterAI, Character>("m_targetCreature");

    private static readonly Action<MonsterAI, Character> SetTarget =
        AccessTools.MethodDelegate<Action<MonsterAI, Character>>(AccessTools.Method(typeof(MonsterAI), "SetTarget"));

    internal static GameObject LastMob { get; set; }

    internal static float NextNearLog { get; set; }

    private static HitData Hit(Character attacker, float damage)
    {
        var h = new HitData();
        h.m_damage.m_blunt = damage;
        h.m_point = attacker != null ? attacker.transform.position : Vector3.zero;
        h.SetAttacker(attacker);
        return h;
    }

    /// A wild creature `dx`,`dz` metres from the player AS IT STANDS NOW (the lab's own spawn step is relative to the
    /// test's start; after stt.arenaFurther that was 100 m back).
    [TestHook("stt.spawnMob")]
    private static GameObject SpawnMob(string prefab, float dx, float dz)
    {
        GameObject pf = ZNetScene.instance.GetPrefab(prefab);
        if (pf == null)
        {
            throw new InvalidOperationException(prefab + " is missing in the game");
        }

        Vector3 at = Player.m_localPlayer.transform.position + new Vector3(dx, 0f, dz);
        at.y = ZoneSystem.instance.GetGroundHeight(at) + AboveGround;
        ModLog.Info("CombatTestHooks: " + prefab + " spawned at " + at.ToString("F0", CultureInfo.InvariantCulture));
        // D-175 (run 192749, guard-mob: the Greydwarf stood with its back to the player - Quaternion.identity - could
        // not see it, and its own AI dropped the target the hook had just set, so no guard scan ever saw a hunter): a
        // wild creature the test sets on the player looks at the player, as an aggressive one would
        Vector3 toPlayer = Player.m_localPlayer.transform.position - at;
        toPlayer.y = 0f;
        Quaternion face = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity;
        GameObject spawned = Object.Instantiate(pf, at, face);
        LastMob = spawned;
        return spawned;
    }

    /// D-176 (review of attack-key-creature: a hostile Greydwarf went for the player and TrollGuard gave the troll the
    /// target BEFORE the key was pressed, so the test passed without the key doing anything): the creature keeps its
    /// body and colliders (the key ray and the troll can still hit it) but its AI is off and it has no target, so
    /// nothing but the key can give the troll one. Expected outcome: true when frozen.
    [TestHook("stt.freezeMob")]
    private static bool FreezeMob(GameObject mob)
    {
        MonsterAI ai = mob != null ? mob.GetComponent<MonsterAI>() : null;
        if (ai == null)
        {
            return false;
        }

        TargetOf(ai) = null;
        ai.enabled = false;
        Character ch = mob.GetComponent<Character>();
        if (ch != null)
        {
            // 2026-11-07 (agent24-part1, frozen-troll-detected: "the standing troll" drifted 14 m in 25 s with its AI
            // off): switching the AI off leaves the character's LAST move direction in place and the game's character
            // update keeps applying it - HoldStill only runs inside UpdateAI, which no longer runs. The creature really
            // stands still now.
            ch.SetMoveDir(Vector3.zero);
            ch.SetRun(false);
            // 2026-11-05: ai.enabled = false did not stop a TAMED troll (its farming steers in an UpdateAI postfix) -
            // HoldStill zeroes the move every frame
            Frozen.Add(ch);
        }

        return !ai.enabled;
    }

    /// The creature `attacker` hits the local player for `damage` (blunt). Expected outcome: the player's health
    /// afterwards.
    [TestHook("stt.hitPlayer")]
    private static float HitPlayer(GameObject attacker, float damage)
    {
        Player p = Player.m_localPlayer;
        Character a = attacker != null ? attacker.GetComponent<Character>() : null;
        p.Damage(Hit(a, damage));
        ModLog.Info("CombatTestHooks: " + (a != null ? a.name : "?") + " hit the player for " + damage + " - health " +
                    p.GetHealth().ToString("F0", CultureInfo.InvariantCulture));
        return p.GetHealth();
    }

    /// The creature `attacker` hits the troll for `damage` (blunt). Expected outcome: the troll's health afterwards.
    [TestHook("stt.hitTroll")]
    private static float HitTroll(GameObject troll, GameObject attacker, float damage)
    {
        Character t = troll.GetComponent<Character>();
        Character a = attacker != null ? attacker.GetComponent<Character>() : null;
        t.Damage(Hit(a, damage));
        ModLog.Info("CombatTestHooks: " + (a != null ? a.name : "?") + " hit " + TrollTaming.Tag(t) + " for " + damage +
                    " - health " + t.GetHealth().ToString("F0", CultureInfo.InvariantCulture));
        return t.GetHealth();
    }

    /// The creature's AI goes for the local player (as an aggressive mob would). Expected outcome: whether its target
    /// is the player now.
    [TestHook("stt.mobTargetsPlayer")]
    internal static bool MobTargetsPlayer(GameObject mob)
    {
        MonsterAI ai = mob.GetComponent<MonsterAI>();
        if (ai == null)
        {
            return ai != null;
        }

        SetTarget(ai, Player.m_localPlayer);
        if (TargetOf(ai) != Player.m_localPlayer)
        {
            TargetOf(ai) =
                // the game's SetTarget may refuse (alerted state / sight); the field is what TrollGuard reads
                Player.m_localPlayer;
        }

        ai.Alert();
        return TargetOf(ai) == Player.m_localPlayer;
    }

    /// The attack key's ray goes from the camera towards this object's collider centre instead of along the camera's
    /// forward axis (TrollOrders.AimOverride, one press). The lab's `face` turns the player but not the 3rd-person
    /// camera's pitch, so the ray missed small targets. Expected outcome: whether an aim was set.
    [TestHook("stt.aimAt")]
    private static bool AimAt(GameObject target)
    {
        TrollOrders.AimOverride = target;
        return TrollOrders.AimOverride != null;
    }

    /// The name of the creature TrollGuard holds as the troll's forced target ("" = none). Only a hunter of the owner
    /// or an order sets one, so it shows the attack key's own effect. Expected outcome: the name.
    [TestHook("stt.forcedTargetOf")]
    private static string ForcedTargetOf(GameObject troll)
    {
        return TrollGuard.ForcedName(troll != null ? troll.GetComponent<Character>() : null);
    }

    /// The prefab name of the creature the troll's AI targets ("" = none).
    [TestHook("stt.targetOf")]
    internal static string Target(GameObject troll)
    {
        MonsterAI ai = troll.GetComponent<MonsterAI>();
        Character t = ai != null ? TargetOf(ai) : null;
        return t != null ? Utils.GetPrefabName(t.gameObject) : "";
    }

    /// The creature stt.spawnMob made last has lost health, or is dead / gone (a kill destroys it, so it cannot be
    /// named as a hook parameter). Expected outcome: true once it was hurt. D-176 (addendum to fix9: "lastMobHurt
    /// returns only a boolean - poll diagnostics during the combat wait"): with `troll` given, the combat snapshot is
    /// logged every 2 s while it is polled.
    [TestHook("stt.lastMobHurt")]
    private static bool LastMobHurt(GameObject troll = null)
    {
        Character c = LastMob != null ? LastMob.GetComponent<Character>() : null;
        if (c == null || c.IsDead())
        {
            return true;
        }

        MobTargetsPlayer(LastMob); // it keeps going for the player at every poll, as in guardKill
        if (troll != null)
        {
            GuardTestHooks.LogSnapshot(troll, "waiting for the first hit");
        }

        return c.GetHealth() < c.GetMaxHealth() - HealthTolerance;
    }

    /// D-214: the hub no-hit circles on (1) or off (0) for this test (stt.reset switches them off). Expected outcome:
    /// reads back the state.
    [TestHook("stt.hubRing")]
    private static string HubRing(int on)
    {
        TrollNoHit.HubRingsOffForTests = on == 0;
        return $"hub rings {(on != 0 ? "on" : "off")}";
    }

    /// One swing attempt of the troll right now (the game's StartAttack through the mod's no-hit patch). Expected
    /// outcome: whether the game started an attack.
    [TestHook("stt.trySwing")]
    private static bool TrySwing(GameObject troll)
    {
        Humanoid h = troll.GetComponent<Humanoid>();
        ItemDrop.ItemData w = TrollWeapons.Pick(h, Attack.AttackType.Horizontal, false) ??
                              TrollWeapons.Pick(h, Attack.AttackType.Vertical, false);
        if (w != null && !h.IsItemEquiped(w))
        {
            h.EquipItem(w, false);
        }

        return h.StartAttack(null, false);
    }

    /// The troll's star level (1 = no star, 3 = 2 stars). Expected outcome: the level set.
    [TestHook("stt.setLevel")]
    private static int SetLevel(GameObject troll, int level)
    {
        Character c = troll.GetComponent<Character>();
        c.SetLevel(level);
        return c.GetLevel();
    }

    /// The troll may break fortress walls (D-124).
    [TestHook("stt.wallBreaker")]
    private static bool WallBreaker(GameObject troll)
    {
        return TrollWalls.Breaks(troll.GetComponent<Character>());
    }

    /// Queues `count` presses of the attack key (read by TrollOrders like a real press). Expected outcome: the presses
    /// queued.
    [TestHook("stt.attackKeyPress")]
    private static int AttackKeyPress(int count)
    {
        TrollOrders.FakePresses = Mathf.Clamp(count, 0, MostPresses);
        return TrollOrders.FakePresses;
    }
}
