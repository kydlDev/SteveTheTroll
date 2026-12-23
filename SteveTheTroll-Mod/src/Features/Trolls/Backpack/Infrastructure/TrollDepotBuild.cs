// TrollDepotBuild.cs - Building and finding the depot chest frame (split out of TrollDepot, release gate G04)

using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>Building and finding the depot chest frame (split out of TrollDepot, release gate G04).</summary>
internal static class TrollDepotBuild
{
    private const float SamePlaceMetres = 2.5f;
    private const int MaxScanSteps = 10000;

    // A new depot: on the latest stack while it is under MaxStack high, else at a new spot. Expected outcome: true +
    // its position.
    internal static bool Build(Character troll, Vector3 bed, long owner, out Vector3 at, bool avoidBusy = false)
    {
        at = bed;
        Quaternion rot;
        bool level = false;
        bool built = false;
        if (!TrollDepot.OnStack(bed, owner, out at, out rot, avoidBusy ? troll : null) &&
            !DepotSpots.FindSpot(troll, bed, out at, out rot, out level))
        {
            ModLog.Warn("TrollDepot: no spot for a troll depot near the bed at " + bed.ToString("F0", CultureInfo.InvariantCulture));
        }
        else
        {
            if (level)
            {
                DepotGround.Flatten(at, rot); // D-095: uneven spot -> the ground is levelled first
            }

            WarnDuplicate(troll, at, owner);
            built = Place(at, rot, owner) != null;
            if (built)
            {
                ModLog.Info("TrollDepot: depot built at " + at.ToString("F1", CultureInfo.InvariantCulture) + " (" + DepotData.Chests.Length +
                            " chests) for " + TrollTaming.Tag(troll));
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepotBuild.Build:50", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepotBuild.Build:50", RuleLog.StatusSeconds,
                $"TrollDepotBuild.Build: returns {built} - inputs (troll={troll}, bed={bed}, " +
                $"owner={owner}, " +
                $"avoidBusy={avoidBusy})");
        }

        return built;
    }

    // 2026-11-06 (lab runs 144859 / 152341: "depot built" twice at the same spot 10-14 s apart, 8 chest ZDOs on 4
    // places): the first depot's chests were no longer scene objects (the zone round the player unloads them),
    // TrollDepot.Room() found none, so a second frame went on top. Logged here so the log says it was a duplicate and
    // how many chests already stand there as ZDOs. Expected outcome: a warning when chests of this owner already stand
    // at `at`.
    private static void WarnDuplicate(Character troll, Vector3 at, long owner)
    {
        int unseen = 0;
        var known = new List<ZDO>();
        int zi = 0;
        int zg = 0;
        bool scanDone;
        do
        {
            scanDone = ZDOMan.instance.GetAllZDOsWithPrefabIterative(DepotData.ChestPrefab, known, ref zi);
        } while (!scanDone && zg++ < MaxScanSteps);

        foreach (ZDO z in known)
        {
            if (z.GetBool(TrollDepot.FlagKey) && z.GetLong(TrollDepot.OwnerKey) == owner &&
                TrollDepot.Flat(z.GetPosition() - at) < SamePlaceMetres && ZNetScene.instance.FindInstance(z) == null)
            {
                unseen++;
            }
        }

        if (unseen > 0)
        {
            ModLog.Warn("TrollDepot: " + TrollTaming.Tag(troll) + " builds a depot at " + at.ToString("F1", CultureInfo.InvariantCulture) +
                        " although " + unseen +
                        " depot chest(s) of this owner already exist there as saved objects that are not loaded (the " +
                        "player is too far) - a DUPLICATE, the old chests keep their items");
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepotBuild.WarnDuplicate:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepotBuild.WarnDuplicate:0", RuleLog.StatusSeconds,
                $"TrollDepotBuild.WarnDuplicate: unseen {unseen} - inputs (troll={troll}, at={at}, owner={owner})");
        }
    }

    /// D-160: instantiates the frame and its 4 flagged chests at the spot (the real build code; the test hooks use it
    /// too). Expected outcome: the frame, or null when a prefab is missing.
    internal static GameObject Place(Vector3 at, Quaternion rot, long owner)
    {
        GameObject framePrefab = ZNetScene.instance.GetPrefab(DepotPrefab.Name);
        GameObject chestPrefab = ZNetScene.instance.GetPrefab(DepotData.ChestPrefab);
        if (framePrefab == null || chestPrefab == null)
        {
            ModLog.Warn("TrollDepot: prefab missing (frame " + (framePrefab != null) + ", chest " +
                        (chestPrefab != null) + ")");
            if (RuleLog.IsOn() && RuleLog.Due("TrollDepotBuild.Place:111", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollDepotBuild.Place:111", RuleLog.StatusSeconds,
                    $"TrollDepotBuild.Place: returns null - inputs (at={at}, rot={rot}, owner={owner})");
            }

            return null;
        }

        GameObject frame = Object.Instantiate(framePrefab, at, rot);
        ZDO fz = frame.GetComponent<ZNetView>().GetZDO();
        fz.Set(TrollDepot.OwnerKey, owner);
        foreach (DepotData.Part p in DepotData.Chests)
        {
            GameObject chest = Object.Instantiate(chestPrefab, at + rot * new Vector3(p.X, p.Y, p.Z),
                rot * Quaternion.Euler(0f, p.Yaw, 0f));
            TrollDepot.Mark(chest, owner);
        }

        GameObject place = frame;
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepotBuild.Place:133", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepotBuild.Place:133", RuleLog.StatusSeconds,
                $"TrollDepotBuild.Place: returns {place}");
        }

        return place;
    }

    /// D-160: the 4 flagged chests of a frame (test hooks).
    internal static List<Container> ChestsOf(GameObject frame)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepotBuild.ChestsOf", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepotBuild.ChestsOf", RuleLog.StatusSeconds, $"TrollDepotBuild.ChestsOf(frame={frame})");
        }

        var list = new List<Container>();
        if (frame != null)
        {
            foreach (DepotData.Part p in DepotData.Chests)
            {
                Vector3 expected = frame.transform.position + frame.transform.rotation * new Vector3(p.X, p.Y, p.Z);
                Container c = FirstNew(frame, expected, list);
                if (c != null)
                {
                    list.Add(c);
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepotBuild.ChestsOf:164", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepotBuild.ChestsOf:164", RuleLog.StatusSeconds, $"TrollDepotBuild.ChestsOf: returns {list}");
        }

        return list;
    }

    // The first flagged chest within 0.6 m of the expected spot that is not in the list yet (null when none).
    private static Container FirstNew(GameObject frame, Vector3 expected, List<Container> list)
    {
        Container found = null;
        foreach (ZNetView v in TrollDepot.Near(frame.transform.position, DepotData.ChestPrefab))
        {
            bool near = (v.transform.position - expected).sqrMagnitude <= 0.6f * 0.6f &&
                        v.GetZDO().GetBool(TrollDepot.FlagKey);
            Container c = near ? v.GetComponent<Container>() : null;
            if (c != null && !list.Contains(c))
            {
                found = c;
                break;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDepotBuild.FirstNew:188", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepotBuild.FirstNew:188", RuleLog.StatusSeconds, $"TrollDepotBuild.FirstNew: returns {found}");
        }

        return found;
    }
}
