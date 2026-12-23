// BackpackChest.cs - T-008c (D-062): one chest of the backpack on the troll - hover "Steve 1's backpack - ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>
///     T-008c (D-062): one chest of the backpack on the troll - hover "Steve 1's backpack - chest 2 / [E] Open", E
///     opens that chest (BackpackStore.Open). Sits on the chest's visual copy with its own box collider (layer
///     piece_nonsolid: nothing walks into it) and a kinematic rigidbody (so it is not part of the troll's body
///     collider).
/// </summary>
internal sealed class BackpackChest : MonoBehaviour, Hoverable, Interactable
{
    private const int BoxCorners = 8;
    private const float FallbackMetres = 3f;

    internal int Index;
    internal Character Troll;

    public string GetHoverName()
    {
        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.GetHoverName", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.GetHoverName", RuleLog.StatusSeconds,
                $"BackpackChest.GetHoverName: entered (tick {Environment.TickCount})");
        }

        Tameable t = Troll != null ? Troll.GetComponent<Tameable>() : null;
        string n = t != null ? t.GetHoverName() : "Troll";
        string getHoverName = Loc.T("stevethetroll_backpack_hover", n);
        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.GetHoverName:38", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.GetHoverName:38", RuleLog.StatusSeconds,
                $"BackpackChest.GetHoverName: returns {getHoverName}");
        }

        return getHoverName;
    }

    public string GetHoverText()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"BackpackChest.GetHoverText: entered (tick {Environment.TickCount})");
        }

        return GetHoverName() +
               Localization.instance.Localize("\n[<color=yellow><b>$KEY_Use</b></color>] $piece_container_open");
    }

    /// The backpack sits high on the troll: the player may hover it from a bit further away than usual.
    public float GetHoverOffset()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"BackpackChest.GetHoverOffset: entered (tick {Environment.TickCount})");
        }

        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.GetHoverOffset:68", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.GetHoverOffset:68", RuleLog.StatusSeconds,
                $"BackpackChest.GetHoverOffset: returns 3f (tick {Environment.TickCount})");
        }

        return FallbackMetres;
    }

    public bool Interact(Humanoid user, bool hold, bool alt)
    {
        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.Interact", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.Interact", RuleLog.StatusSeconds, $"BackpackChest.Interact(user={user}, hold={hold}, alt={alt})");
        }

        if (hold)
        {
            if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.Interact:89", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BackpackChest.Interact:89", RuleLog.StatusSeconds,
                    $"BackpackChest.Interact: returns false - inputs (user={user}, hold={hold}, " +
                    $"alt={alt})");
            }

            return false;
        }

        bool open = BackpackStore.Open(Troll, user);
        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.Interact:101", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.Interact:101", RuleLog.StatusSeconds,
                $"BackpackChest.Interact: returns {open}");
        }

        return open;
    }

    public bool UseItem(Humanoid user, ItemDrop.ItemData item)
    {
        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.UseItem", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.UseItem", RuleLog.StatusSeconds, $"BackpackChest.UseItem(user={user}, item={item})");
        }

        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.UseItem:119", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.UseItem:119", RuleLog.StatusSeconds,
                $"BackpackChest.UseItem: returns false - inputs (user={user}, item={item})");
        }

        return false;
    }

    /// Adds the collider + chest component to a chest's visual copy. Expected outcome: the BackpackChest.
    internal static BackpackChest Make(GameObject copy, Character troll, int index)
    {
        Bounds b = MeshBounds(copy);
        BoxCollider box = copy.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = b.size;
        int layer = LayerMask.NameToLayer("piece_nonsolid");
        if (layer >= 0)
        {
            copy.layer = layer;
        }

        Rigidbody rb = copy.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        int ignored = IgnoreTroll(box, troll); // never push its own troll
        BackpackChest c = copy.AddComponent<BackpackChest>();
        c.Index = index;
        c.Troll = troll;
        ModLog.Verbose("BackpackChest: " + TrollTaming.Tag(troll) + " chest " + (index + 1) + " collider " +
                       b.size.ToString("F2", CultureInfo.InvariantCulture) + " m (local), layer " + layer + ", ignores " + ignored +
                       " troll collider(s)");
        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.Make:151", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.Make:151", RuleLog.StatusSeconds,
                $"BackpackChest.Make: returns {c} - inputs (copy={copy}, troll={troll}, index={index})");
        }

        return c;
    }

    // The bounds of all the meshes of the copy (in its space); a default chest box when it has no mesh.
    private static Bounds MeshBounds(GameObject copy)
    {
        var points = new List<Vector3>();
        foreach (MeshFilter mf in copy.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh != null)
            {
                AddCorners(copy, mf, points);
            }
        }

        Bounds b = points.Count > 0
            ? Around(points)
            : new Bounds(new Vector3(0f, 0.4f, 0f), new Vector3(1.6f, 0.8f, 0.9f));
        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.MeshBounds:174", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.MeshBounds:174", RuleLog.StatusSeconds,
                $"BackpackChest.MeshBounds: returns {b} - inputs (copy={copy})");
        }

        return b;
    }

    // The 8 corners of the mesh's box in the space of the copy.
    private static void AddCorners(GameObject copy, MeshFilter mf, List<Vector3> points)
    {
        Bounds mb = mf.sharedMesh.bounds;
        for (int k = 0; k < BoxCorners; k++)
        {
            Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
            points.Add(copy.transform.InverseTransformPoint(mf.transform.TransformPoint(corner)));
        }

        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.AddCorners:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.AddCorners:0", RuleLog.StatusSeconds,
                $"BackpackChest.AddCorners: done - {points.Count} point(s) - inputs (mf={mf})");
        }
    }

    // The smallest box around the points (at least one).
    private static Bounds Around(List<Vector3> points)
    {
        var b = new Bounds(points[0], Vector3.zero);
        for (int i = 1; i < points.Count; i++)
        {
            b.Encapsulate(points[i]);
        }

        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.Around:208", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.Around:208", RuleLog.StatusSeconds,
                $"BackpackChest.Around: returns {b} - {points.Count} point(s)");
        }

        return b;
    }

    // The chest's box ignores the troll's own colliders. Expected outcome: how many it ignores.
    private static int IgnoreTroll(BoxCollider box, Character troll)
    {
        int ignored = 0;
        foreach (Collider col in troll.GetComponentsInChildren<Collider>(true))
        {
            if (col != box && col.GetComponentInParent<BackpackChest>() == null)
            {
                Physics.IgnoreCollision(box, col);
                ignored++;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("BackpackChest.IgnoreTroll:229", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackChest.IgnoreTroll:229", RuleLog.StatusSeconds,
                $"BackpackChest.IgnoreTroll: returns {ignored} - inputs (troll={troll})");
        }

        return ignored;
    }
}
