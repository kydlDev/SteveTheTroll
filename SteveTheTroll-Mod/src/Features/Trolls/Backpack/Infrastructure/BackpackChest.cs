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
    internal int Index;
    internal Character Troll;

    public string GetHoverName()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackChest.GetHoverName", 2d))
        {
            ModLog.Every("BackpackChest.GetHoverName", 2d,
                $"BackpackChest.GetHoverName: entered (tick {Environment.TickCount})");
        }

        Tameable t = Troll != null ? Troll.GetComponent<Tameable>() : null;
        string n = t != null ? t.GetHoverName() : "Troll";
        {
            string getHoverName = Loc.T("stevethetroll_backpack_hover", n);
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackChest.GetHoverName:38", 2d))
            {
                ModLog.Every("BackpackChest.GetHoverName:25", 2d,
                    $"BackpackChest.GetHoverName: returns {getHoverName} (line 38)");
            }

            return getHoverName;
        }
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

        {
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackChest.GetHoverOffset:68", 2d))
            {
                ModLog.Every("BackpackChest.GetHoverOffset:39", 2d,
                    $"BackpackChest.GetHoverOffset: returns 3f (line 68) (tick {Environment.TickCount})");
            }

            return 3f;
        }
    }

    public bool Interact(Humanoid user, bool hold, bool alt)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackChest.Interact", 2d))
        {
            ModLog.Every("BackpackChest.Interact", 2d, $"BackpackChest.Interact(user={user}, hold={hold}, alt={alt})");
        }

        if (hold)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackChest.Interact:89", 2d))
                {
                    ModLog.Every("BackpackChest.Interact:47", 2d,
                        $"BackpackChest.Interact: returns false (line 89) - inputs (user={user}, hold={hold}, " +
                        $"alt={alt})");
                }

                return false;
            }
        }

        {
            bool open = BackpackStore.Open(Troll, user);
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackChest.Interact:101", 2d))
            {
                ModLog.Every("BackpackChest.Interact:50", 2d,
                    $"BackpackChest.Interact: returns {open} (line 101)");
            }

            return open;
        }
    }

    public bool UseItem(Humanoid user, ItemDrop.ItemData item)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackChest.UseItem", 2d))
        {
            ModLog.Every("BackpackChest.UseItem", 2d, $"BackpackChest.UseItem(user={user}, item={item})");
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackChest.UseItem:119", 2d))
            {
                ModLog.Every("BackpackChest.UseItem:56", 2d,
                    $"BackpackChest.UseItem: returns false (line 119) - inputs (user={user}, item={item})");
            }

            return false;
        }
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
                       b.size.ToString("F2") + " m (local), layer " + layer + ", ignores " + ignored +
                       " troll collider(s)");
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackChest.Make:151", 2d))
        {
            ModLog.Every("BackpackChest.Make:151", 2d, $"BackpackChest.Make: returns {c} (line 151) - inputs (copy={copy}, troll={troll}, index={index})");
        }

        return c;
    }

    // The bounds of all the meshes of the copy (in its space); a default chest box when it has no mesh.
    private static Bounds MeshBounds(GameObject copy)
    {
        var b = new Bounds();
        bool any = false;
        foreach (MeshFilter mf in copy.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh != null)
            {
                Bounds mb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    Vector3 p = copy.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any)
                    {
                        b = new Bounds(p, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        b.Encapsulate(p);
                    }
                }
            }
        }

        if (!any)
        {
            b = new Bounds(new Vector3(0f, 0.4f, 0f), new Vector3(1.6f, 0.8f, 0.9f));
        }

        if (RuleLog.IsOn() && ModLog.IsDue("BackpackChest.MeshBounds:192", 2d))
        {
            ModLog.Every("BackpackChest.MeshBounds:192", 2d, $"BackpackChest.MeshBounds: returns {b} (line 192) - inputs (copy={copy})");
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

        if (RuleLog.IsOn() && ModLog.IsDue("BackpackChest.IgnoreTroll:213", 2d))
        {
            ModLog.Every("BackpackChest.IgnoreTroll:213", 2d, $"BackpackChest.IgnoreTroll: returns {ignored} (line 213) - inputs (troll={troll})");
        }

        return ignored;
    }
}
