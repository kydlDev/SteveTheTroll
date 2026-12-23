// CombatTestHooks.Fly.cs - 2026-12-12: hooks for the flying-enemy tests and the research of what a troll can do ...

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     2026-12-12: hooks for the flying-enemy tests and the research of what a troll can do against them.
/// </summary>
internal static partial class CombatTestHooks
{
    private static readonly string[] HandNames = { "hand", "weapon", "rock", "stone", "attach", "item" };

    private const int MostListed = 120;
    private const float DecimetresPerMetre = 10f;

    /// A flying creature (Gjall, FallenValkyrie ...) hovering `height` metres above the ground at (dx, dz) from the
    /// player, AI off so it stays where it is. Expected outcome: the creature.
    [TestHook("stt.spawnFlyer")]
    private static GameObject SpawnFlyer(string prefab, float dx, float dz, float height)
    {
        GameObject mob = SpawnMob(prefab, dx, dz);
        mob.transform.position += new Vector3(0f, height, 0f);
        bool frozen = FreezeMob(mob);
        Character ch = mob.GetComponent<Character>();
        ModLog.Info(
            $"CombatTestHooks.spawnFlyer: {prefab} at {mob.transform.position:F1}, " +
            $"flying {ch != null && ch.IsFlying()}, " +
            $"frozen {frozen}");
        return mob;
    }

    /// Height of the creature above the ground below it, metres x 10. Expected outcome: 0 for a missing creature.
    [TestHook("stt.heightAboveGroundDm")]
    private static int HeightAboveGroundDm(GameObject mob)
    {
        int dm = 0;
        if (mob != null)
        {
            Vector3 p = mob.transform.position;
            dm = Mathf.RoundToInt((p.y - ZoneSystem.instance.GetGroundHeight(p)) * DecimetresPerMetre);
        }

        ModLog.Info($"CombatTestHooks.heightAboveGroundDm: {mob} is {dm} dm above the ground");
        return dm;
    }

    /// Research: logs the prefabs whose name contains the text. Expected outcome: how many.
    [TestHook("stt.dumpPrefabs")]
    private static int DumpPrefabs(string contains)
    {
        var found = new List<string>();
        var named = (Dictionary<int, GameObject>)AccessTools.Field(typeof(ZNetScene), "m_namedPrefabs")
            .GetValue(ZNetScene.instance);
        foreach (KeyValuePair<int, GameObject> kv in named)
        {
            if (kv.Value != null && kv.Value.name.ToLowerInvariant().Contains(contains.ToLowerInvariant()))
            {
                found.Add(kv.Value.name);
            }
        }

        found.Sort();
        ModLog.Info($"CombatTestHooks.dumpPrefabs: {found.Count} prefab(s) with '{contains}': " +
                    string.Join(", ", found.GetRange(0, Mathf.Min(MostListed, found.Count))));
        return found.Count;
    }

    /// Research: logs a troll's items, attack types, animator parameters and the bones of its hands. Expected outcome:
    /// how many bones were listed.
    [TestHook("stt.dumpTroll")]
    private static int DumpTroll(GameObject troll)
    {
        Humanoid h = troll.GetComponent<Humanoid>();
        var sb = new StringBuilder();
        foreach (GameObject d in h.m_defaultItems)
        {
            ItemDrop item = d != null ? d.GetComponent<ItemDrop>() : null;
            if (item != null)
            {
                Attack a = item.m_itemData.m_shared.m_attack;
                sb.Append(
                    $"[default {d.name}: attack {a.m_attackType}, anim '{a.m_attackAnimation}', " +
                    $"range {a.m_attackRange}, " +
                    $"height {a.m_attackHeight}, " +
                    $"projectile {(a.m_attackProjectile != null ? a.m_attackProjectile.name : "none")}] ");
            }
        }

        Animator an = troll.GetComponentInChildren<Animator>();
        var pars = new List<string>();
        foreach (AnimatorControllerParameter p in an.parameters)
        {
            pars.Add(p.name + ":" + p.type);
        }

        var bones = new List<string>();
        foreach (Transform t in troll.GetComponentsInChildren<Transform>())
        {
            string n = t.name.ToLowerInvariant();
            if (Array.Exists(HandNames, n.Contains))
            {
                bones.Add(t.name + "@" + t.position.y.ToString("F1", CultureInfo.InvariantCulture));
            }
        }

        ModLog.Info(
            $"CombatTestHooks.dumpTroll: {troll} items {sb} | animator params {string.Join(", ", pars)} | bones " +
            string.Join(", ", bones));
        return bones.Count;
    }
}
