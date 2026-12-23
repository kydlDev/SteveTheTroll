// FarmExplorer.cs - A farmed-out troll walks on, step by step around its hub, until a source is in range (D-189)

using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     D-189 (user 2026-11-06): nothing within the near and long range - the troll walks on (150 m at a time along its
///     heading, turning at the 1950 m leash round its hub), the zones load around it (TrollZones keeps them), and the
///     near search on the way takes over as soon as a source is in range. One per farmer.
/// </summary>
internal sealed class FarmExplorer
{
    private const float NothingLogPause = 60f;
    private readonly TrollFarmer _f;
    private float _heading = float.NaN; // the direction the troll walks on in (NaN = not exploring)
    private float _nextNothingLog;
    private bool _saidNothing;
    private int _steps;

    internal FarmExplorer(TrollFarmer farmer)
    {
        _f = farmer;
        ModLog.Verbose($"FarmExplorer: made for {TrollTaming.Tag(farmer)}");
    }

    /// Steps of all trolls since the last reset (the lab reads it).
    internal static int StepsTotal { get; set; }

    /// A source is in range: the walk is over.
    internal void Found()
    {
        if (!float.IsNaN(_heading))
        {
            ModLog.Info($"TrollFarmer: {TrollTaming.Tag(_f)} found a source after exploring {_steps} step(s)");
        }

        if (RuleLog.Due("FarmExplorer.Found", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmExplorer.Found", RuleLog.StatusSeconds,
                $"FarmExplorer.Found: a source is in range after {_steps} step(s), heading was {_heading}");
        }

        _heading = float.NaN;
        _steps = 0;
        _saidNothing = false;
    }

    /// Where the troll walks to next. Expected outcome: null without a hub, for a troll of another client, with the
    /// slippers off (the trolls walk back to the bed then) and when every direction is spent.
    internal Vector3? Next(HubInfo hub)
    {
        if (hub == null || !_f.IsMine() || !TrollHome.OwnerWears(_f.GetComponent<Character>()))
        {
            return RuleLog.Decision("FarmExplorer.Next.NotNow", (Vector3?)null);
        }

        Vector3 at = _f.transform.position;
        if (float.IsNaN(_heading))
        {
            Vector3 forward = _f.transform.forward;
            _heading = ExploreRules.StartHeading(at.x, at.z, hub.Pos.x, hub.Pos.z,
                Mathf.Atan2(forward.z, forward.x) * Mathf.Rad2Deg);
            _steps = 0;
        }

        if (!ExploreRules.Next(new ExploreStart(at.x, at.z, _heading),
                new ExploreHub(hub.Pos.x, hub.Pos.z, HubRules.RadiusFromMiddle(HubRules.FarmLeash)),
                (x, z) => _f.Spots.IsBad(new Vector3(x, at.y, z)), out float toX, out float toZ, out float used))
        {
            LogSpent();
            return RuleLog.Decision("FarmExplorer.Next.Spent", (Vector3?)null);
        }

        _heading = used;
        _steps++;
        StepsTotal++;
        var to = new Vector3(toX, at.y, toZ);
        if (ZoneSystem.instance != null)
        {
            to.y = ZoneSystem.instance.GetGroundHeight(to);
        }

        TrollZones.KeepAround(to);
        ModLog.Info($"TrollFarmer: {TrollTaming.Tag(_f)} finds nothing to farm - explores on (step {_steps}, heading " +
                    $"{used:F0} deg) to {to:F0}, {HubGeometry.Flat(to - hub.Pos):F0} m from the hub");
        return RuleLog.Decision("FarmExplorer.Next", (Vector3?)to);
    }

    private void LogSpent()
    {
        if (Time.time >= _nextNothingLog)
        {
            ModLog.Info($"TrollFarmer: {TrollTaming.Tag(_f)} explored {_steps} step(s) and every direction up to " +
                        $"{HubRules.FarmLeash:0} m from the hub is spent");
        }
    }

    /// Nothing to farm anywhere. D-149 (user: "when no suitable resource exists, wait and search again" - not home, and
    /// not to the depot): the troll stays where it is. The owner reads it once per farmed-out period, for ordered and
    /// automatic trolls alike (D-189).
    internal void NothingHere(HubInfo hub, float waitSeconds)
    {
        if (Time.time >= _nextNothingLog)
        {
            _nextNothingLog = Time.time + NothingLogPause;
            ModLog.Info($"TrollFarmer: {TrollTaming.Tag(_f)} finds nothing to farm within " +
                        $"{ModSettings.FarmMaxRange.Value} m - waits here and searches again in {waitSeconds:0} s");
        }

        if (_f.IsMine() && !_saidNothing)
        {
            _saidNothing = true;
            float reach = hub != null
                ? HubRules.FarmLeash
                : Mathf.Max(ModSettings.FarmMaxRange.Value, ModSettings.FarmLongRange.Value);
            Notify.Show(
                Loc.T("stevethetroll_farm_nothing", _f.Shown(), reach.ToString("0", CultureInfo.InvariantCulture)),
                Notify.Kind.Farm);
        }
    }
}
