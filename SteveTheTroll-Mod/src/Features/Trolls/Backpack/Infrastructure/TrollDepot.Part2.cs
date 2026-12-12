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
        ZNetView sv = ModSettings.DepotRemoveEmpty.Value && saved != null ? saved.GetComponent<ZNetView>() : null;
        bool check = sv != null && sv.IsValid() && sv.GetZDO().GetBool(FlagKey) && sv.IsOwner();
        if (check)
        {
            CheckFrames(saved, sv.GetZDO().GetLong(OwnerKey));
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.RemoveIfEmpty", 2d))
        {
            ModLog.Every("TrollDepot.RemoveIfEmpty", 2d, $"TrollDepot.RemoveIfEmpty: checked {check} - inputs (saved={saved})");
        }
    }

    /// The first frame of this owner that holds the saved chest is judged (kept or removed); the others are not looked at.
    private static void CheckFrames(Container saved, long owner)
    {
        var chestViews = new List<ZNetView>(Near(saved.transform.position, DepotData.ChestPrefab));
        var frames = new List<ZNetView>(Near(saved.transform.position, DepotPrefab.Name));
        foreach (ZNetView f in frames)
        {
            if (f.GetZDO().GetLong(OwnerKey) == owner && Judge(saved, f, chestViews, frames))
            {
                break;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.CheckFrames", 2d))
        {
            ModLog.Every("TrollDepot.CheckFrames", 2d, $"TrollDepot.CheckFrames: {frames.Count} frame(s), {chestViews.Count} chest(s), owner {owner}");
        }
    }

    /// The frame holds the saved chest: it is kept (still in use / reserved / blocked) or removed. Returns whether it did.
    private static bool Judge(Container saved, ZNetView f, List<ZNetView> chestViews, List<ZNetView> frames)
    {
        bool hasSaved;
        List<Container> mine = ChestsOf(f, chestViews, saved, out hasSaved);
        if (hasSaved)
        {
            int empty = CountEmpty(mine);
            bool inUse = AnyInUse(mine), reserved = AnyReserved(mine);
            bool above = FrameAbove(f, frames);
            if (DepotRules.Dismantle(mine.Count, empty, inUse, reserved, above))
            {
                Dismantle(f, mine);
            }
            else
            {
                KeepWaiting(saved, f, mine.Count, empty, inUse, reserved, above);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Judge:230", 2d))
        {
            ModLog.Every("TrollDepot.Judge:230", 2d, $"TrollDepot.Judge: returns {hasSaved} (line 230) - {mine.Count} chest(s)");
        }

        return hasSaved;
    }

    /// The 4 flagged chests that belong to the frame; `hasSaved` = the saved chest is one of them.
    private static List<Container> ChestsOf(ZNetView f, List<ZNetView> chestViews, Container saved, out bool hasSaved)
    {
        var mine = new List<Container>();
        hasSaved = false;
        foreach (DepotData.Part p in DepotData.Chests)
        {
            Container c = ChestAt(f.transform.position + f.transform.rotation * new Vector3(p.X, p.Y, p.Z), chestViews);
            if (c != null)
            {
                mine.Add(c);
                hasSaved |= c == saved;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.ChestsOf:253", 2d))
        {
            ModLog.Every("TrollDepot.ChestsOf:253", 2d, $"TrollDepot.ChestsOf: returns {mine.Count} chest(s) (line 253) - holds the saved one {hasSaved}");
        }

        return mine;
    }

    private static Container ChestAt(Vector3 expected, List<ZNetView> chestViews)
    {
        Container found = null;
        foreach (ZNetView cv in chestViews)
        {
            bool match = (cv.transform.position - expected).sqrMagnitude <= 0.6f * 0.6f && cv.GetZDO().GetBool(FlagKey);
            Container c = match ? cv.GetComponent<Container>() : null;
            if (c != null)
            {
                found = c;
                break;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.ChestAt:275", 2d))
        {
            ModLog.Every("TrollDepot.ChestAt:275", 2d, $"TrollDepot.ChestAt: returns {found} (line 275) - at {expected}");
        }

        return found;
    }

    private static int CountEmpty(List<Container> mine)
    {
        int empty = 0;
        foreach (Container c in mine)
        {
            if (c.GetInventory().NrOfItems() == 0)
            {
                empty++;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.CountEmpty:294", 2d))
        {
            ModLog.Every("TrollDepot.CountEmpty:294", 2d, $"TrollDepot.CountEmpty: returns {empty} (line 294) - of {mine.Count}");
        }

        return empty;
    }

    private static bool AnyInUse(List<Container> mine)
    {
        bool inUse = false;
        foreach (Container c in mine)
        {
            inUse |= c.IsInUse();
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.AnyInUse:310", 2d))
        {
            ModLog.Every("TrollDepot.AnyInUse:310", 2d, $"TrollDepot.AnyInUse: returns {inUse} (line 310) - of {mine.Count}");
        }

        return inUse;
    }

    private static bool AnyReserved(List<Container> mine)
    {
        bool reserved = false;
        foreach (Container c in mine)
        {
            KeyValuePair<int, float> r;
            if (Reserved.TryGetValue(c.GetInstanceID(), out r) && Time.time - r.Value < ReserveSeconds)
            {
                reserved = true;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.AnyReserved:330", 2d))
        {
            ModLog.Every("TrollDepot.AnyReserved:330", 2d, $"TrollDepot.AnyReserved: returns {reserved} (line 330) - of {mine.Count}");
        }

        return reserved;
    }

    private static bool FrameAbove(ZNetView f, List<ZNetView> frames)
    {
        bool above = false;
        foreach (ZNetView o in frames)
        {
            if (o != f && Flat(o.transform.position - f.transform.position) <= ColumnMatch &&
                o.transform.position.y > f.transform.position.y + 0.1f)
            {
                above = true;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.FrameAbove:350", 2d))
        {
            ModLog.Every("TrollDepot.FrameAbove:350", 2d, $"TrollDepot.FrameAbove: returns {above} (line 350) - {frames.Count} frame(s)");
        }

        return above;
    }

    /// Not removable now. D-159: empty but blocked (open / reserved / column) - looked at again by Tick.
    private static void KeepWaiting(Container saved, ZNetView f, int chests, int empty, bool inUse, bool reserved, bool above)
    {
        if (DepotRules.Lifecycle(chests, empty, inUse, reserved, above) == DepotRules.Verdict.Wait)
        {
            Retry[saved.GetInstanceID()] = saved;
            if (!WaitingSince.ContainsKey(saved.GetInstanceID()))
            {
                WaitingSince[saved.GetInstanceID()] = new KeyValuePair<Container, float>(saved, Time.time);
            }
        }

        ModLog.Verbose("TrollDepot: structure at " + f.transform.position.ToString("F1") + " kept (chests " +
                       chests + ", empty " + empty + ", inUse " + inUse + ", reserved " + reserved +
                       ", frameAbove " + above + ")");
    }

    private static void Dismantle(ZNetView f, List<Container> mine)
    {
        ModLog.Info("TrollDepot: structure at " + f.transform.position.ToString("F1") + " is empty - removed (" +
                    mine.Count + " chests + frame)");
        foreach (Container c in mine)
        {
            Remove(c.gameObject);
        }

        Remove(f.gameObject);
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
            if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.LongestWait:416", 2d))
            {
                ModLog.Every("TrollDepot.LongestWait:260", 2d,
                    $"TrollDepot.LongestWait: returns {longestWait} (line 416)");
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
                if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Tick:440", 2d))
                {
                    ModLog.Every("TrollDepot.Tick:274", 2d,
                        $"TrollDepot.Tick: returns (line 440) (tick {Environment.TickCount})");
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
                if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Remove:487", 2d))
                {
                    ModLog.Every("TrollDepot.Remove:309", 2d,
                        $"TrollDepot.Remove: returns (line 487) - inputs (go={go})");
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
                    if (RuleLog.IsOn() && ModLog.IsDue("CloseCheck.Postfix:527", 2d))
                    {
                        ModLog.Every("CloseCheck.Postfix:340", 2d,
                            $"CloseCheck.Postfix: returns (line 527) - inputs (__instance={__instance}, " +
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
                    if (RuleLog.IsOn() && ModLog.IsDue("ChestFlags.Postfix:562", 2d))
                    {
                        ModLog.Every("ChestFlags.Postfix:363", 2d,
                            $"ChestFlags.Postfix: returns (line 562) - inputs (__instance={__instance})");
                    }

                    return;
                }
            }

            Apply(__instance.gameObject);
        }
    }
}
