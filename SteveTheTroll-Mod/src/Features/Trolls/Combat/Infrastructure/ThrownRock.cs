// ThrownRock.cs - 2026-12-12 (user: "the rock of the troll within a stone should always hit the ...

using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using UnityEngine;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     2026-12-12 (user: "the rock of the troll within a stone should always hit the target"): the stone a troll throws
///     at a flying creature. It looks like the game's troll_throw_projectile (its meshes are copied), flies in an arc
///     from the troll's hand and follows the target's centre, so it always arrives; there it does its damage and the
///     game's hit effects. Not a networked object: only the troll's owner runs it.
/// </summary>
internal sealed class ThrownRock : MonoBehaviour
{
    private const float TumbleDegrees = 360f;

    private const float ArcPerMetre = 0.12f;
    private const double FlightLogSeconds = 0.5d;
    private const float SpinDegrees = 540f;

    private const string PrefabName = "troll_throw_projectile";
    private Vector3 _start;
    private float _startedAt;
    private float _seconds;
    private float _apex;
    private float _damage;
    private Character _target;
    private Character _thrower;

    private void Update()
    {
        float t = (Time.time - _startedAt) / _seconds;
        bool targetGone = _target == null || _target.IsDead();
        if (targetGone || t >= 1f)
        {
            Land(targetGone);
        }
        else
        {
            Vector3 end = _target.GetCenterPoint();
            Vector3 pos = Vector3.Lerp(_start, end, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * _apex);
            transform.position = pos;
            transform.Rotate(SpinDegrees * Time.deltaTime, TumbleDegrees * Time.deltaTime, 0f);

            if (RuleLog.IsOn())
            {
                ModLog.Every("ThrownRock.Update", FlightLogSeconds,
                    $"ThrownRock.Update: stone at {pos:F1}, {(1f - t) * _seconds:F2} s from {_target}");
            }
        }
    }

    /// <summary>
    ///     Throws a stone from `from` at `target`. Expected outcome: the stone, or null when the game's prefab is
    ///     missing.
    /// </summary>
    internal static ThrownRock Throw(Character thrower, Character target, Vector3 from, float damage)
    {
        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(PrefabName) : null;
        ThrownRock rock = null;
        if (prefab != null && target != null)
        {
            var go = new GameObject("STT_ThrownRock");
            go.transform.position = from;
            CopyMeshes(prefab, go.transform);
            rock = go.AddComponent<ThrownRock>();
            rock._thrower = thrower;
            rock._target = target;
            rock._start = from;
            rock._damage = damage;
            float distance = Vector3.Distance(from, target.GetCenterPoint());
            rock._seconds = SkyRules.FlightSeconds(distance);
            rock._apex = 1f + distance * ArcPerMetre;
            rock._startedAt = Time.time;
        }

        ModLog.Info(
            $"ThrownRock.Throw: {thrower} throws at {target} from {from:F1}, damage {damage}, rock {rock != null}" +
            (prefab == null ? ", prefab " + PrefabName + " missing" : ""));
        return rock;
    }

    // Copies the visible meshes of the game's projectile, so the stone looks like the game's. Expected outcome: the
    // number of meshes copied.
    private static int CopyMeshes(GameObject prefab, Transform parent)
    {
        int copied = 0;
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>())
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr != null && mf.sharedMesh != null)
            {
                var part = new GameObject(mf.name);
                part.transform.SetParent(parent, false);
                part.transform.localPosition = prefab.transform.InverseTransformPoint(mf.transform.position);
                part.transform.localRotation = Quaternion.Inverse(prefab.transform.rotation) * mf.transform.rotation;
                part.transform.localScale = mf.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
                copied++;
            }
        }

        ModLog.Info($"ThrownRock.CopyMeshes: copied {copied} mesh(es) of {prefab.name}");
        return copied;
    }

    // Arrives: damage and the game's hit effects at the target. Expected outcome: the stone is gone.
    private void Land(bool targetGone)
    {
        if (!targetGone)
        {
            var hit = new HitData
            {
                m_point = _target.GetCenterPoint(),
                m_dir = (_target.GetCenterPoint() - transform.position).normalized,
                m_attacker = _thrower != null ? _thrower.GetZDOID() : ZDOID.None
            };
            hit.m_damage.m_blunt = _damage;
            _target.Damage(hit);
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(PrefabName) : null;
            Projectile proj = prefab != null ? prefab.GetComponent<Projectile>() : null;
            if (proj != null && proj.m_hitEffects != null)
            {
                proj.m_hitEffects.Create(hit.m_point, Quaternion.identity);
            }
        }

        ModLog.Info(
            $"ThrownRock.Land: {(targetGone ? "target gone" : "hit " + _target)} after {Time.time - _startedAt:F2} " +
            $"s, " +
            $"damage {_damage}");
        Destroy(gameObject);
    }
}
