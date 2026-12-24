// TrollDepot.Part2.cs - Part 2 of TrollDepot (split out so the class stays under the size limit)

using System;
using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>Part 2 of TrollDepot (split out so the class stays under the size limit).</summary>
internal static partial class TrollDepot
{
    private const float RetrySeconds = 5f;
    private const double RetryLogSeconds = 10d;
    private const float HigherMetres = 0.1f;

    internal static void Mark(GameObject chest, long owner)
    {
        if (RuleLog.Due("TrollDepot.Mark", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Mark", RuleLog.StatusSeconds, $"TrollDepot.Mark(chest={chest}, owner={owner})");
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
        if (RuleLog.Due("TrollDepot.Apply", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Apply", RuleLog.StatusSeconds, $"TrollDepot.Apply(chest={chest})");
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
            float ringMin = DepotRing.MinFrom(bed);
            float ringMax = DepotRing.MaxFrom(bed);
            foreach (ZNetView bottom in frames)
            {
                placed = placed || (StackCandidate(bottom, bed, ringMin, ringMax, avoidFor) &&
                                    TopOf(frames, bottom, ref at, ref rot));
            }
        }

        if (RuleLog.Due("TrollDepot.OnStack:86", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.OnStack:86", RuleLog.StatusSeconds,
                $"TrollDepot.OnStack: returns {placed} - inputs (bed={bed}, owner={owner}, avoidFor={avoidFor})");
        }

        return placed;
    }

    /// The place on top of that stack. Expected outcome: false when the stack is full.
    private static bool TopOf(List<ZNetView> frames, ZNetView bottom, ref Vector3 at, ref Quaternion rot)
    {
        Transform top = ColumnTop(frames, bottom, out int levels);
        bool room = levels < DepotData.MaxStack;
        if (room)
        {
            at = top.position + Vector3.up * DepotPrefab.Height;
            rot = top.rotation;
            ModLog.Info($"TrollDepot: stacks level {levels + 1} of {DepotData.MaxStack} at {at:F1}");
        }

        return RuleLog.Decision("TrollDepot.TopOf", room);
    }

    // The owner's depot frames near the bed.
    private static List<ZNetView> OwnedFrames(Vector3 bed, long owner)
    {
        var frames = new List<ZNetView>();
        foreach (ZNetView v in DepotFrames.Near(bed, DepotPrefab.Name))
        {
            if (v.GetZDO().GetLong(OwnerKey) == owner)
            {
                frames.Add(v);
            }
        }

        if (RuleLog.Due("TrollDepot.OwnedFrames:106", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.OwnedFrames:106", RuleLog.StatusSeconds,
                $"TrollDepot.OwnedFrames: returns {frames.Count} frame(s) - inputs (bed={bed}, owner={owner})");
        }

        return frames;
    }

    // TEST-043: stacks from before the 15 .. 50 m ring (5 - 7 m from the bed) kept growing next to the house - only
    // stacks inside the ring get more levels (the old ones stay as they are and are still used for unloading). D-225: a
    // hub's ring counts from its outer edge. A stack that somebody is busy with is skipped.
    private static bool StackCandidate(ZNetView bottom, Vector3 bed, float ringMin, float ringMax, Character avoidFor)
    {
        bool ok = DepotRules.InRing(Flat(bottom.transform.position - bed), ringMin, ringMax) &&
                  !(avoidFor != null && Busy(bottom.transform.position, avoidFor));
        if (RuleLog.Due("TrollDepot.StackCandidate:121", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.StackCandidate:121", RuleLog.StatusSeconds,
                $"TrollDepot.StackCandidate: returns {ok} - inputs (bottom={bottom})");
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

        if (RuleLog.Due("TrollDepot.ColumnTop:146", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.ColumnTop:146", RuleLog.StatusSeconds,
                $"TrollDepot.ColumnTop: returns {top} - {levels} level(s) - inputs (bottom={bottom})");
        }

        return top;
    }

    internal static float Flat(Vector3 v)
    {
        if (RuleLog.Due("TrollDepot.Flat", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Flat", RuleLog.StatusSeconds, $"TrollDepot.Flat(v={v})");
        }

        v.y = 0f;
        float flat = v.magnitude;
        if (RuleLog.Due("TrollDepot.Flat:164", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Flat:164", RuleLog.StatusSeconds, $"TrollDepot.Flat: returns {flat}");
        }

        return flat;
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

        if (RuleLog.Due("TrollDepot.RemoveIfEmpty", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.RemoveIfEmpty", RuleLog.StatusSeconds,
                $"TrollDepot.RemoveIfEmpty: checked {check} - inputs (saved={saved})");
        }
    }

    /// The first frame of this owner that holds the saved chest is judged (kept or removed); the others are not looked
    /// at.
    private static void CheckFrames(Container saved, long owner)
    {
        var chestViews = new List<ZNetView>(DepotFrames.Near(saved.transform.position, DepotData.ChestPrefab));
        var frames = new List<ZNetView>(DepotFrames.Near(saved.transform.position, DepotPrefab.Name));
        foreach (ZNetView f in frames)
        {
            if (f.GetZDO().GetLong(OwnerKey) == owner && Judge(saved, f, chestViews, frames))
            {
                break;
            }
        }

        if (RuleLog.Due("TrollDepot.CheckFrames", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.CheckFrames", RuleLog.StatusSeconds,
                $"TrollDepot.CheckFrames: {frames.Count} frame(s), {chestViews.Count} chest(s), owner {owner}");
        }
    }

    /// The frame holds the saved chest: it is kept (still in use / reserved / blocked) or removed. Returns whether it
    /// did.
    private static bool Judge(Container saved, ZNetView f, List<ZNetView> chestViews, List<ZNetView> frames)
    {
        bool hasSaved;
        List<Container> mine = ChestsOf(f, chestViews, saved, out hasSaved);
        if (hasSaved)
        {
            int empty = CountEmpty(mine);
            bool inUse = AnyInUse(mine);
            bool reserved = AnyReserved(mine);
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

        if (RuleLog.Due("TrollDepot.Judge:230", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Judge:230", RuleLog.StatusSeconds,
                $"TrollDepot.Judge: returns {hasSaved} - {mine.Count} chest(s)");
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

        if (RuleLog.Due("TrollDepot.ChestsOf:253", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.ChestsOf:253", RuleLog.StatusSeconds,
                $"TrollDepot.ChestsOf: returns {mine.Count} chest(s) - holds the saved one {hasSaved}");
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

        if (RuleLog.Due("TrollDepot.ChestAt:275", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.ChestAt:275", RuleLog.StatusSeconds,
                $"TrollDepot.ChestAt: returns {found} - at {expected}");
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

        if (RuleLog.Due("TrollDepot.CountEmpty:294", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.CountEmpty:294", RuleLog.StatusSeconds,
                $"TrollDepot.CountEmpty: returns {empty} - of {mine.Count}");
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

        if (RuleLog.Due("TrollDepot.AnyInUse:310", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.AnyInUse:310", RuleLog.StatusSeconds,
                $"TrollDepot.AnyInUse: returns {inUse} - of {mine.Count}");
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

        if (RuleLog.Due("TrollDepot.AnyReserved:330", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.AnyReserved:330", RuleLog.StatusSeconds,
                $"TrollDepot.AnyReserved: returns {reserved} - of {mine.Count}");
        }

        return reserved;
    }

    private static bool FrameAbove(ZNetView f, List<ZNetView> frames)
    {
        bool above = false;
        foreach (ZNetView o in frames)
        {
            if (o != f && Flat(o.transform.position - f.transform.position) <= ColumnMatch &&
                o.transform.position.y > f.transform.position.y + HigherMetres)
            {
                above = true;
            }
        }

        if (RuleLog.Due("TrollDepot.FrameAbove:350", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.FrameAbove:350", RuleLog.StatusSeconds,
                $"TrollDepot.FrameAbove: returns {above} - {frames.Count} frame(s)");
        }

        return above;
    }

    /// Not removable now. D-159: empty but blocked (open / reserved / column) - looked at again by Tick.
    private static void KeepWaiting(Container saved, ZNetView f, int chests, int empty, bool inUse, bool reserved,
        bool above)
    {
        if (DepotRules.Lifecycle(chests, empty, inUse, reserved, above) == DepotRules.Verdict.Wait)
        {
            Retry[saved.GetInstanceID()] = saved;
            if (!WaitingSince.ContainsKey(saved.GetInstanceID()))
            {
                WaitingSince[saved.GetInstanceID()] = new KeyValuePair<Container, float>(saved, Time.time);
            }
        }

        ModLog.Verbose("TrollDepot: structure at " + f.transform.position.ToString("F1", CultureInfo.InvariantCulture)
                                                   + " kept (chests " +
                                                   chests + ", empty " + empty + ", inUse " + inUse + ", reserved " +
                                                   reserved +
                                                   ", frameAbove " + above + ")");
    }

    private static void Dismantle(ZNetView f, List<Container> mine)
    {
        ModLog.Info("TrollDepot: structure at " + f.transform.position.ToString("F1", CultureInfo.InvariantCulture)
                                                + " is empty - removed (" +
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

        float longestWait = worst;
        if (RuleLog.Due("TrollDepot.LongestWait:416", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.LongestWait:416", RuleLog.StatusSeconds,
                $"TrollDepot.LongestWait: returns {longestWait}");
        }

        return longestWait;
    }

    /// D-159: an empty structure that could not be removed yet (window open, troll reservation, another frame above) is
    /// checked again every 5 s until it can go.
    internal static void Tick()
    {
        if (Retry.Count > 0 && ModLog.IsDue("TrollDepot.status", RetryLogSeconds) && RuleLog.IsOn())
        {
            ModLog.Every("TrollDepot.status", RetryLogSeconds, "TrollDepot: " + Retry.Count +
                                                               " empty structure(s) waiting to be removed, next " +
                                                               "check in " +
                                                               Math.Max(0f, _nextRetry - Time.time)
                                                                   .ToString("F1",
                                                                       CultureInfo.InvariantCulture) + " s");
        }

        if (Retry.Count == 0 || Time.time < _nextRetry)
        {
            if (RuleLog.Due("TrollDepot.Tick:440", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollDepot.Tick:440", RuleLog.StatusSeconds,
                    $"TrollDepot.Tick: returns (tick {Environment.TickCount})");
            }

            return;
        }

        _nextRetry = Time.time + RetrySeconds;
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
}
