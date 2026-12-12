using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>Part 2 of TrollDepot (split out so the class stays under the size limit).</summary>
internal static partial class TrollDepot
{
    internal static void Mark(GameObject chest, long owner)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Mark", 2d))
        {
            ModLog.Every("TrollDepot.Mark", 2d, $"TrollDepot.Mark(chest={chest}, owner={owner})");
        }

        ZDO z = chest.GetComponent<ZNetView>().GetZDO();
        z.Set(FlagKey, true);
        z.Set(OwnerKey, owner);
        z.Set(ZDOVars.s_creator, owner); // the game's "built by" (Piece reads it from the ZDO)
        Apply(chest);
    }

    /// A depot chest needs no support and cannot be removed for its materials.
    internal static void Apply(GameObject chest)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Apply", 2d))
        {
            ModLog.Every("TrollDepot.Apply", 2d, $"TrollDepot.Apply(chest={chest})");
        }

        WearNTear w = chest.GetComponent<WearNTear>();
        if (w != null)
        {
            w.m_noSupportWear = true;
        }

        Piece p = chest.GetComponent<Piece>();
        if (p != null)
        {
            p.m_canBeRemoved = false;
        }
    }

    // The highest depot of the stack nearest the bed, when that stack is under MaxStack high. avoidFor != null (D-107):
    // stacks with another troll at them are left out
    internal static bool OnStack(Vector3 bed, long owner, out Vector3 at, out Quaternion rot, Character avoidFor = null)
    {
        at = bed;
        rot = Quaternion.identity;
        bool placed = false;
        List<ZNetView> frames = OwnedFrames(bed, owner);
        if (frames.Count > 0)
        {
            frames.Sort((a, b) => Flat(a.transform.position - bed).CompareTo(Flat(b.transform.position - bed)));
            float ringMin = MinFrom(bed), ringMax = MaxFrom(bed);
            foreach (ZNetView bottom in frames)
            {
                if (!placed && StackCandidate(bottom, bed, ringMin, ringMax, avoidFor))
                {
                    int levels;
                    Transform top = ColumnTop(frames, bottom, out levels);
                    if (levels < DepotData.MaxStack)
                    {
                        at = top.position + Vector3.up * DepotPrefab.Height;
                        rot = top.rotation;
                        placed = true;
                        ModLog.Info("TrollDepot: stacks level " + (levels + 1) + " of " + DepotData.MaxStack + " at " +
                                    at.ToString("F1"));
                    }
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.OnStack:86", 2d))
        {
            ModLog.Every("TrollDepot.OnStack:0", 2d,
                $"TrollDepot.OnStack: returns {placed} (line 86) - inputs (bed={bed}, owner={owner}, " +
                $"avoidFor={avoidFor})");
        }

        return placed;
    }

    // The owner's depot frames near the bed.
    private static List<ZNetView> OwnedFrames(Vector3 bed, long owner)
    {
        var frames = new List<ZNetView>();
        foreach (ZNetView v in Near(bed, DepotPrefab.Name))
        {
            if (v.GetZDO().GetLong(OwnerKey) == owner)
            {
                frames.Add(v);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.OwnedFrames:106", 2d))
        {
            ModLog.Every("TrollDepot.OwnedFrames:106", 2d, $"TrollDepot.OwnedFrames: returns {frames.Count} frame(s) (line 106) - inputs (bed={bed}, owner={owner})");
        }

        return frames;
    }

    // TEST-043: stacks from before the 15 .. 50 m ring (5 - 7 m from the bed) kept growing next to the house - only
    // stacks inside the ring get more levels (the old ones stay as they are and are still used for unloading). D-225:
    // a hub's ring counts from its outer edge. A stack that somebody is busy with is skipped.
    private static bool StackCandidate(ZNetView bottom, Vector3 bed, float ringMin, float ringMax, Character avoidFor)
    {
        bool ok = DepotRules.InRing(Flat(bottom.transform.position - bed), ringMin, ringMax) &&
                  !(avoidFor != null && Busy(bottom.transform.position, avoidFor));
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.StackCandidate:121", 2d))
        {
            ModLog.Every("TrollDepot.StackCandidate:121", 2d, $"TrollDepot.StackCandidate: returns {ok} (line 121) - inputs (bottom={bottom})");
        }

        return ok;
    }

    // The number of frames in the column over `bottom` and the highest of them.
    private static Transform ColumnTop(List<ZNetView> frames, ZNetView bottom, out int levels)
    {
        levels = 0;
        Transform top = null;
        foreach (ZNetView f in frames)
        {
            if (Flat(f.transform.position - bottom.transform.position) <= ColumnMatch)
            {
                levels++;
                if (top == null || f.transform.position.y > top.position.y)
                {
                    top = f.transform;
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.ColumnTop:146", 2d))
        {
            ModLog.Every("TrollDepot.ColumnTop:146", 2d, $"TrollDepot.ColumnTop: returns {top} (line 146) - {levels} level(s) - inputs (bottom={bottom})");
        }

        return top;
    }

    internal static float Flat(Vector3 v)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Flat", 2d))
        {
            ModLog.Every("TrollDepot.Flat", 2d, $"TrollDepot.Flat(v={v})");
        }

        v.y = 0f;
        {
            float flat = v.magnitude;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Flat:164", 2d))
            {
                ModLog.Every("TrollDepot.Flat:164", 2d, $"TrollDepot.Flat: returns {flat} (line 164)");
            }

            return flat;
        }
    }

    // D-155: a troll-built structure (frame + its 4 flagged chests) is removed as soon as the last item leaves it.
    // Checked whenever a flagged chest saves its contents (a fresh structure is never checked before something changed
    // in it, so it is not removed before the troll fills it).
    internal static void RemoveIfEmpty(Container saved)
    {
        if (!ModSettings.DepotRemoveEmpty.Value || saved == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.RemoveIfEmpty:182", 2d))
                {
                    ModLog.Every("TrollDepot.RemoveIfEmpty:126", 2d,
                        $"TrollDepot.RemoveIfEmpty: returns (line 182) - inputs (saved={saved})");
                }

                return;
            }
        }

        ZNetView sv = saved.GetComponent<ZNetView>();
        if (sv == null || !sv.IsValid() || !sv.GetZDO().GetBool(FlagKey) || !sv.IsOwner())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.RemoveIfEmpty:196", 2d))
                {
                    ModLog.Every("TrollDepot.RemoveIfEmpty:132", 2d,
                        $"TrollDepot.RemoveIfEmpty: returns (line 196) - inputs (saved={saved})");
                }

                return;
            }
        }

        long owner = sv.GetZDO().GetLong(OwnerKey);
        var chestViews = new List<ZNetView>(Near(saved.transform.position, DepotData.ChestPrefab));
        var frames = new List<ZNetView>(Near(saved.transform.position, DepotPrefab.Name));
        foreach (ZNetView f in frames)
        {
            if (f.GetZDO().GetLong(OwnerKey) != owner)
            {
                continue;
            }

            var mine = new List<Container>();
            bool hasSaved = false;
            foreach (DepotData.Part p in DepotData.Chests)
            {
                Vector3 expected = f.transform.position + f.transform.rotation * new Vector3(p.X, p.Y, p.Z);
                foreach (ZNetView cv in chestViews)
                {
                    if ((cv.transform.position - expected).sqrMagnitude > 0.6f * 0.6f || !cv.GetZDO().GetBool(FlagKey))
                    {
                        continue;
                    }

                    Container c = cv.GetComponent<Container>();
                    if (c == null)
                    {
                        continue;
                    }

                    mine.Add(c);
                    if (c == saved)
                    {
                        hasSaved = true;
                    }

                    break;
                }
            }

            if (!hasSaved)
            {
                continue;
            }

            int empty = 0;
            bool inUse = false, reserved = false;
            foreach (Container c in mine)
            {
                if (c.GetInventory().NrOfItems() == 0)
                {
                    empty++;
                }

                if (c.IsInUse())
                {
                    inUse = true;
                }

                KeyValuePair<int, float> r;
                if (Reserved.TryGetValue(c.GetInstanceID(), out r) && Time.time - r.Value < ReserveSeconds)
                {
                    reserved = true;
                }
            }

            bool above = false;
            foreach (ZNetView o in frames)
            {
                if (o != f && Flat(o.transform.position - f.transform.position) <= ColumnMatch &&
                    o.transform.position.y > f.transform.position.y + 0.1f)
                {
                    above = true;
                }
            }

            if (!DepotRules.Dismantle(mine.Count, empty, inUse, reserved, above))
            {
                if (DepotRules.Lifecycle(mine.Count, empty, inUse, reserved, above) == DepotRules.Verdict.Wait)
                {
                    Retry[saved.GetInstanceID()] = saved;
                    if (!WaitingSince.ContainsKey(saved.GetInstanceID()))
                    {
                        WaitingSince[saved.GetInstanceID()] = new KeyValuePair<Container, float>(saved, Time.time);
                    }
                } // D-159: empty but blocked (open / reserved / column) - looked at again by Tick

                ModLog.Verbose("TrollDepot: structure at " + f.transform.position.ToString("F1") + " kept (chests " +
                               mine.Count + ", empty " + empty + ", inUse " + inUse + ", reserved " + reserved +
                               ", frameAbove " + above + ")");
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.RemoveIfEmpty:295", 2d))
                    {
                        ModLog.Every("TrollDepot.RemoveIfEmpty:223", 2d,
                            $"TrollDepot.RemoveIfEmpty: returns (line 295) - inputs (saved={saved})");
                    }

                    return;
                }
            }

            ModLog.Info("TrollDepot: structure at " + f.transform.position.ToString("F1") + " is empty - removed (" +
                        mine.Count + " chests + frame)");
            foreach (Container c in mine)
            {
                Remove(c.gameObject);
            }

            Remove(f.gameObject);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.RemoveIfEmpty:314", 2d))
                {
                    ModLog.Every("TrollDepot.RemoveIfEmpty:234", 2d,
                        $"TrollDepot.RemoveIfEmpty: returns (line 314) - inputs (saved={saved})");
                }

                return;
            }
        }
    }

    /// D-160 (RuntimeHealth): how long the longest-waiting empty structure has been blocked (0 = none).
    internal static float LongestWait()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollDepot.LongestWait: entered (tick {Environment.TickCount})");
        }

        float worst = 0f;
        var gone = new List<int>();
        foreach (KeyValuePair<int, KeyValuePair<Container, float>> kv in WaitingSince)
        {
            if (kv.Value.Key == null)
            {
                gone.Add(kv.Key);
                continue;
            }

            worst = Mathf.Max(worst, Time.time - kv.Value.Value);
        }

        foreach (int k in gone)
        {
            WaitingSince.Remove(k);
        }

        {
            float longestWait = worst;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.LongestWait:353", 2d))
            {
                ModLog.Every("TrollDepot.LongestWait:260", 2d,
                    $"TrollDepot.LongestWait: returns {longestWait} (line 353)");
            }

            return longestWait;
        }
    }

    /// D-159: an empty structure that could not be removed yet (window open, troll reservation, another frame above) is
    /// checked again every 5 s until it can go.
    internal static void Tick()
    {
        if (Retry.Count > 0 && ModLog.IsDue("TrollDepot.retry", 10d))
        {
            ModLog.Every("TrollDepot.retry", 10d, "TrollDepot: " + Retry.Count +
                                                  " empty structure(s) waiting to be removed, next check in " +
                                                  Math.Max(0f, _nextRetry - Time.time).ToString("F1") + " s");
        }

        if (Retry.Count == 0 || Time.time < _nextRetry)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Tick:377", 2d))
                {
                    ModLog.Every("TrollDepot.Tick:274", 2d,
                        $"TrollDepot.Tick: returns (line 377) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        _nextRetry = Time.time + 5f;
        var list = new List<Container>(Retry.Values);
        Retry.Clear();
        foreach (Container c in list)
        {
            if (c == null)
            {
                continue;
            }

            try
            {
                RemoveIfEmpty(c);
            } // puts itself back into Retry when still blocked
            catch (Exception e)
            {
                ModLog.Warn("TrollDepot: retry failed: " + e.GetType().Name + ": " + e.Message);
            }

            if (!Retry.ContainsKey(c.GetInstanceID()))
            {
                WaitingSince.Remove(c.GetInstanceID());
            }
        }
    }

    private static void Remove(GameObject go)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Remove", 2d))
        {
            ModLog.Every("TrollDepot.Remove", 2d, $"TrollDepot.Remove(go={go})");
        }

        ZNetView v = go.GetComponent<ZNetView>();
        if (v == null || !v.IsValid())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Remove:424", 2d))
                {
                    ModLog.Every("TrollDepot.Remove:309", 2d,
                        $"TrollDepot.Remove: returns (line 424) - inputs (go={go})");
                }

                return;
            }
        }

        v.ClaimOwnership();
        ZNetScene.instance.Destroy(go);
    }

    // Harmony hook: src/Integrations/Harmony/TrollsBackpackPatches.cs, TrollDepot_EmptyCheck (MIGRATION_DECISIONS A5)
    internal static class EmptyCheck
    {
        internal static void Postfix(Container __instance)
        {
            try
            {
                RemoveIfEmpty(__instance);
            }
            catch (Exception e)
            {
                ModLog.Warn("TrollDepot: empty check failed: " + e.GetType().Name + ": " + e.Message);
            }
        }
    }

    // D-159: Save runs while the chest window is still open (IsInUse), so the check is repeated when the window closes
    // Harmony hook: src/Integrations/Harmony/TrollsBackpackPatches.cs, TrollDepot_CloseCheck (MIGRATION_DECISIONS A5)
    internal static class CloseCheck
    {
        internal static void Postfix(Container __instance, bool inUse)
        {
            if (inUse)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("CloseCheck.Postfix:464", 2d))
                    {
                        ModLog.Every("CloseCheck.Postfix:340", 2d,
                            $"CloseCheck.Postfix: returns (line 464) - inputs (__instance={__instance}, " +
                            $"inUse={inUse})");
                    }

                    return;
                }
            }

            try
            {
                RemoveIfEmpty(__instance);
            }
            catch (Exception e)
            {
                ModLog.Warn("TrollDepot: close check failed: " + e.GetType().Name + ": " + e.Message);
            }
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsBackpackPatches.cs, TrollDepot_ChestFlags (MIGRATION_DECISIONS A5)
    internal static class ChestFlags
    {
        internal static void Postfix(WearNTear __instance)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("ChestFlags.Postfix", 2d))
            {
                ModLog.Every("ChestFlags.Postfix", 2d, $"ChestFlags.Postfix(__instance={__instance})");
            }

            ZNetView v = __instance.GetComponent<ZNetView>();
            if (v == null || !v.IsValid() || !v.GetZDO().GetBool(FlagKey))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("ChestFlags.Postfix:499", 2d))
                    {
                        ModLog.Every("ChestFlags.Postfix:363", 2d,
                            $"ChestFlags.Postfix: returns (line 499) - inputs (__instance={__instance})");
                    }

                    return;
                }
            }

            Apply(__instance.gameObject);
        }
    }
}
