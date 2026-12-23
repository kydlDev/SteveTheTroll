// CostumeBodyPatch.cs - D-077 (TEST-032: the player's body showed through the suit - calves, ribs): while a ...

using System.Runtime.CompilerServices;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: Harmony patches live in Integrations/Harmony (moved here from
// Features/Costume/Infrastructure/CostumeItems.cs).

/// <summary>
///     D-077 (TEST-032: the player's body showed through the suit - calves, ribs): while a character wears ALL three
///     costume pieces (head, suit, trousers) its own body mesh is hidden - the suit, mitts and plush feet / slippers
///     cover everything. Any piece off -> shown. Works for every character with the mod (VisEquipment's current item
///     hashes are synced by the game).
/// </summary>
[HarmonyPatch(typeof(VisEquipment), "UpdateEquipmentVisuals")]
internal static class CostumeBodyPatch
{
    private static readonly AccessTools.FieldRef<VisEquipment, int> Helmet =
        AccessTools.FieldRefAccess<VisEquipment, int>("m_currentHelmetItemHash");

    private static readonly AccessTools.FieldRef<VisEquipment, int> Chest =
        AccessTools.FieldRefAccess<VisEquipment, int>("m_currentChestItemHash");

    private static readonly AccessTools.FieldRef<VisEquipment, int> Legs =
        AccessTools.FieldRefAccess<VisEquipment, int>("m_currentLegItemHash");

    private static readonly ConditionalWeakTable<VisEquipment, object> Hidden = new();

    private static readonly int H = CostumeItems.HelmetName.GetStableHashCode(),
        C = CostumeItems.ChestName.GetStableHashCode(),
        L = CostumeItems.LegsName.GetStableHashCode();

    internal static void Postfix(VisEquipment __instance)
    {
        SkinnedMeshRenderer body = __instance.m_bodyModel;
        if (body != null)
        {
            bool full = ModSettings.On && Helmet(__instance) == H && Chest(__instance) == C && Legs(__instance) == L;
            object o;
            bool was = Hidden.TryGetValue(__instance, out o);
            // D-079 (TEST-033: the player froze in place with the suit on): a disabled body renderer let the Animator
            // cull itself (no root motion = no walking). The body stays enabled and only stops drawing
            // (forceRenderingOff), and the Animator always animates while the costume is on (its culling mode is put
            // back after).
            Animator anim = __instance.GetComponentInChildren<Animator>();
            if (full)
            {
                HideBody(__instance, body, anim, was);
            }
            else if (was)
            {
                ShowBody(__instance, body, anim, o);
            }
            else
            {
                // nothing else to do for this case
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("CostumeBodyPatch.Postfix:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBodyPatch.Postfix:0", RuleLog.StatusSeconds,
                $"CostumeBodyPatch.Postfix: done - body {body} - inputs (__instance={__instance})");
        }
    }

    // The whole costume is on: the own body stops drawing (it stays enabled) and the animator always animates.
    private static void HideBody(VisEquipment inst, SkinnedMeshRenderer body, Animator anim, bool was)
    {
        if (!body.forceRenderingOff)
        {
            body.forceRenderingOff = true;
        }

        if (!body.enabled)
        {
            body.enabled = true;
        }

        if (inst.GetComponent<CostumeBareFeet>() == null)
        {
            inst.gameObject.AddComponent<CostumeBareFeet>(); // D-089: own feet in the slippers
        }

        if (!was)
        {
            Hidden.Add(inst, anim != null ? anim.cullingMode : new object());
            if (anim != null)
            {
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            ModLog.Verbose("CostumeBodyPatch: " + inst.name + " wears the whole costume - own body hidden, animator " +
                           (anim != null ? "always animates" : "not found"));
        }

        if (RuleLog.IsOn() && RuleLog.Due("CostumeBodyPatch.HideBody:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBodyPatch.HideBody:0", RuleLog.StatusSeconds,
                $"CostumeBodyPatch.HideBody: done - was {was} - inputs (inst={inst})");
        }
    }

    // The costume is incomplete again: the own body draws and the animator gets its culling mode back.
    private static void ShowBody(VisEquipment inst, SkinnedMeshRenderer body, Animator anim, object saved)
    {
        Hidden.Remove(inst);
        body.forceRenderingOff = false;
        if (anim != null && saved is AnimatorCullingMode)
        {
            anim.cullingMode = (AnimatorCullingMode)saved;
        }

        ModLog.Verbose("CostumeBodyPatch: " + inst.name +
                       " costume incomplete - own body shown again, animator culling " +
                       (anim != null ? anim.cullingMode.ToString() : "-"));
        if (RuleLog.IsOn() && RuleLog.Due("CostumeBodyPatch.ShowBody:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBodyPatch.ShowBody:0", RuleLog.StatusSeconds,
                $"CostumeBodyPatch.ShowBody: done - inputs (inst={inst}, saved={saved})");
        }
    }
}
