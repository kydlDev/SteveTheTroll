// HubRegistry.cs - One Troll Hub as the world knows it (read from its ZDO)

using System;
using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Application;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>One Troll Hub as the world knows it (read from its ZDO).</summary>
internal sealed class HubInfo
{
    internal int Number;
    internal long Owner;
    internal string OwnerName;
    internal string Name;
    internal Vector3 Pos;
    internal ZDO Zdo;
}

/// <summary>
///     D-135: the Troll Hubs that exist, found through the game's object list (ZDOs: loaded or not), refreshed every
///     few seconds, and which hub a troll uses (HubRules.Pick). All state lives in the hub's ZDO (owner, number, name,
///     sign style), so every player sees the same. Limit: a client only knows the ZDOs the game has sent it (single
///     player / host: all).
/// </summary>
internal static class HubRegistry
{
    private const int MaxScanSteps = 10000;
    private const float ScanSeconds = 3f;

    internal const string OwnerKey = "stt_hub_owner",
        OwnerNameKey = "stt_hub_ownername",
        NumberKey = "stt_hub_no",
        NameKey = "stt_hub_name",
        StyleKey = "stt_hub_style";

    /// On a troll's ZDO: the hub number the owner sent it to (0 / missing = automatic).
    internal const string AssignKey = "stt_hub_assign";

    private static readonly List<HubInfo> Hubs = new();
    private static readonly List<ZDO> Scratch = new();
    private static float _next = -100f;
    private static int _lastCount = -1;

    private static readonly HubAssignmentPipeline Assignment = new();

    internal static IList<HubInfo> All(bool force = false)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.All", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.All", RuleLog.StatusSeconds, $"HubRegistry.All(force={force})");
        }

        if (force || Time.time >= _next)
        {
            Refresh();
        }

        List<HubInfo> allResult = Hubs;
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.All:56", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.All:56", RuleLog.StatusSeconds, $"HubRegistry.All: returns {allResult}");
        }

        return allResult;
    }

    private static void Refresh()
    {
        _next = Time.time + ScanSeconds;
        Hubs.Clear();
        ZDOMan zm = ZDOMan.instance;
        if (zm == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.Refresh:66", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRegistry.Refresh:66", RuleLog.StatusSeconds,
                    $"HubRegistry.Refresh: returns (tick {Environment.TickCount})");
            }

            return;
        }

        Scratch.Clear();
        int index = 0;
        int guard = 0;
        bool scanDone;
        do
        {
            scanDone = zm.GetAllZDOsWithPrefabIterative(HubData.PrefabName, Scratch, ref index);
        } while (!scanDone && guard++ < MaxScanSteps);

        foreach (ZDO z in Scratch)
        {
            int no = z.GetInt(NumberKey);
            if (no <= 0)
            {
                continue; // not set up yet (the piece numbers it a moment after it is placed)
            }

            Hubs.Add(new HubInfo
            {
                Zdo = z,
                Owner = z.GetLong(OwnerKey),
                OwnerName = z.GetString(OwnerNameKey),
                Number = no,
                Name = NameOf(z, no),
                Pos = z.GetPosition()
            });
        }

        if (Hubs.Count != _lastCount)
        {
            _lastCount = Hubs.Count;
            ModLog.Info("HubRegistry: " + Hubs.Count + " Troll Hub(s) known");
        }
    }

    internal static string NameOf(ZDO z, int number)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.NameOf", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.NameOf", RuleLog.StatusSeconds, $"HubRegistry.NameOf(z={z}, number={number})");
        }

        string n = z != null ? z.GetString(NameKey) : "";
        string nameOf = n.Length > 0 ? n : HubRules.DefaultName(number);
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.NameOf:105", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.NameOf:105", RuleLog.StatusSeconds, $"HubRegistry.NameOf: returns {nameOf}");
        }

        return nameOf;
    }

    internal static List<HubInfo> Own(long owner)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.Own", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.Own", RuleLog.StatusSeconds, $"HubRegistry.Own(owner={owner})");
        }

        var list = new List<HubInfo>();
        foreach (HubInfo h in All())
        {
            if (h.Owner == owner)
            {
                list.Add(h);
            }
        }

        list.Sort((a, b) => a.Number.CompareTo(b.Number));
        List<HubInfo> ownResult = list;
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.Own:121", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.Own:121", RuleLog.StatusSeconds, $"HubRegistry.Own: returns {ownResult}");
        }

        return ownResult;
    }

    internal static HubInfo Find(long owner, int number)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.Find", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.Find", RuleLog.StatusSeconds, $"HubRegistry.Find(owner={owner}, number={number})");
        }

        foreach (HubInfo h in All())
        {
            if (h.Owner == owner && h.Number == number)
            {
                HubInfo find = h;
                if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.Find:131", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("HubRegistry.Find:131", RuleLog.StatusSeconds,
                        $"HubRegistry.Find: returns {find}");
                }

                return find;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.Find:135", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.Find:135", RuleLog.StatusSeconds,
                $"HubRegistry.Find: returns null - inputs (owner={owner}, number={number})");
        }

        return null;
    }

    /// The owner's hub nearest to `pos` (null = none); `distance` = flat metres from that hub's OUTER edge (D-217; 0
    /// inside the building, -1 = none).
    internal static HubInfo Nearest(long owner, Vector3 pos, out float distance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.Nearest", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.Nearest", RuleLog.StatusSeconds, $"HubRegistry.Nearest(owner={owner}, pos={pos})");
        }

        IList<HubInfo> all = All();
        long[] owners = new long[all.Count];
        float[] dists = new float[all.Count];
        for (int i = 0; i < all.Count; i++)
        {
            owners[i] = all[i].Owner;
            dists[i] = HubGeometry.FromEdge(all[i].Pos, pos);
        }

        int at = HubRules.NearestOwned(owner, owners, dists, out distance); // D-160: the choice is the unit-tested rule
        HubInfo nearestResult = at >= 0 ? all[at] : null;
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.Nearest:152", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.Nearest:152", RuleLog.StatusSeconds, $"HubRegistry.Nearest: returns {nearestResult}");
        }

        return nearestResult;
    }

    /// Placement check for a new hub at `pos` by `owner`. Expected outcome: Ok, or why not; `nearest` = flat metres
    /// between the new hub's outer edge and the outer edge of the nearest hub of anyone (D-217: edge to edge; -1 =
    /// none).
    internal static HubRules.Verdict CanBuild(long owner, Vector3 pos, out float nearest)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.CanBuild", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.CanBuild", RuleLog.StatusSeconds, $"HubRegistry.CanBuild(owner={owner}, pos={pos})");
        }

        nearest = -1f;
        foreach (HubInfo h in All(true))
        {
            float d = HubRules.EdgeToEdge(HubGeometry.Flat(h.Pos - pos));
            if (nearest < 0f || d < nearest)
            {
                nearest = d;
            }
        }

        HubRules.Verdict canBuild = HubRules.Check(Own(owner).Count, nearest);
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.CanBuild:170", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.CanBuild:170", RuleLog.StatusSeconds,
                $"HubRegistry.CanBuild: returns {canBuild}");
        }

        return canBuild;
    }

    /// The hub a troll uses, or null (use the bed): `owner`'s hub chosen by hand while it is within reach, else the
    /// nearest when AutoAssign is on.
    internal static HubInfo For(long owner, Vector3 trollPos, int manual)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.For", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.For", RuleLog.StatusSeconds,
                $"HubRegistry.For(owner={owner}, trollPos={trollPos}, manual={manual})");
        }

        // D-173 (Architecture V2, P7): HubAssignmentPipeline decides (hubs on / owner, then HubRules.Pick); this reads
        // the registry
        if (!ModSettings.HubsOn || owner == 0L)
        {
            // cheap exit before the registry scan; the pipeline repeats it for the record
            if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.For:180", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubRegistry.For:180", RuleLog.StatusSeconds,
                    $"HubRegistry.For: returns null - inputs (owner={owner}, trollPos={trollPos}, " +
                    $"manual={manual})");
            }

            return null;
        }

        float nearestDist;
        HubInfo nearest = Nearest(owner, trollPos, out nearestDist);
        HubInfo chosen = manual > 0 ? Find(owner, manual) : null;
        OperationResponse<int> pick = Assignment.Evaluate(new HubAssignmentInput(ModSettings.HubsOn, owner, manual,
            chosen != null ? HubGeometry.FromEdge(chosen.Pos, trollPos) : -1f, nearest != null ? nearest.Number : 0,
            nearestDist, ModSettings.HubAuto));
        HubInfo result = pick.IsSuccess && pick.Value > 0 ? Find(owner, pick.Value) : null;
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.For:189", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.For:189", RuleLog.StatusSeconds, $"HubRegistry.For: returns {result}");
        }

        return result;
    }

    internal static HubInfo For(Character troll)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.For", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.For", RuleLog.StatusSeconds, $"HubRegistry.For(troll={troll})");
        }

        ZDO z = TrollTaming.Zdo(troll);
        HubInfo result = z == null
            ? null
            : For(TrollTaming.Owner(troll), troll.transform.position, z.GetInt(AssignKey));
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.For:196", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.For:196", RuleLog.StatusSeconds, $"HubRegistry.For: returns {result}");
        }

        return result;
    }

    /// D-159: what the messages call the troll's destination: its hub's name, else "your bed" (Loc key
    /// stevethetroll_dest_bed).
    internal static string DestinationName(Character troll)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.DestinationName", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.DestinationName", RuleLog.StatusSeconds, $"HubRegistry.DestinationName(troll={troll})");
        }

        HubInfo h = For(troll);
        string destinationName = h != null ? h.Name : Loc.T("stevethetroll_dest_bed");
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.DestinationName:204", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.DestinationName:204", RuleLog.StatusSeconds,
                $"HubRegistry.DestinationName: returns {destinationName}");
        }

        return destinationName;
    }

    /// Where an own troll goes: its hub, else the bed. Expected outcome: the hub's position (true) or `bed` (false).
    internal static bool Anchor(Character troll, Vector3 bed, out Vector3 at)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.Anchor", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.Anchor", RuleLog.StatusSeconds, $"HubRegistry.Anchor(troll={troll}, bed={bed})");
        }

        HubInfo h = For(troll);
        at = h != null ? h.Pos : bed;
        bool anchor = h != null;
        if (RuleLog.IsOn() && RuleLog.Due("HubRegistry.Anchor:213", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubRegistry.Anchor:213", RuleLog.StatusSeconds, $"HubRegistry.Anchor: returns {anchor}");
        }

        return anchor;
    }
}
