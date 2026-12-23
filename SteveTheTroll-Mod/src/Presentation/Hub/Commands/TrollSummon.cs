// TrollSummon.cs - Brings a troll that is far away to its player

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Presentation.Hub.Commands;

/// <summary>Brings a troll that is far away to its player.</summary>
internal static class TrollSummon
{
    private const int MaxScanSteps = 10000;
    private const float BehindMetres = 4f,
        SideMetres = 2f,
        
        LandingRayAbove = 3f,
        LandingRayBelow = 8f;
    private static readonly int LandingMask =
        LayerMask.GetMask("piece", "static_solid", "Default", "Default_small", "terrain");

    /// A troll that is not near: its saved data is put next to the player (follow set, or nothing for a kill); a loaded
    /// one far away is moved as an object. Expected outcome: whether it was moved.
    internal static bool Bring(string id, Player p, string shown, bool follow)
    {
        Vector3 spot = Spot(p);
        Character troll = TrollRegistry.FindLoaded(id);
        bool ok = troll != null
            ? BringLoaded(troll, id, p, shown, follow, spot)
            : BringStored(id, p, shown, follow, spot);
        if (RuleLog.Due("TrollSummon.Bring:207", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSummon.Bring:207", RuleLog.StatusSeconds,
                $"TrollSummon.Bring: returns {ok} - inputs (id={id}, p={p}, shown={shown}, follow={follow})");
        }

        return ok;
    }

    // A troll in the loaded area is moved to the spot (when this game owns it) and told to follow or to die.
    internal static bool BringLoaded(Character troll, string id, Player p, string shown, bool follow, Vector3 spot)
    {
        bool ok;
        ZNetView view = troll.GetComponent<ZNetView>();
        if (view == null || !view.IsOwner())
        {
            ok = TrollCommands.Other(shown);
        }
        else
        {
            Vector3 was = troll.transform.position;
            troll.transform.position = spot;
            Rigidbody body = troll.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = spot;
            }

            view.GetZDO().SetPosition(spot);
            MonsterAI ai = troll.GetComponent<MonsterAI>();
            if (follow && ai != null)
            {
                ai.SetFollowTarget(p.gameObject);
                TrollFollowTimeout.Touch(troll);
            }

            TrollRegistry.MovedTo(id, spot);
            ModLog.Info("TrollSummon: " + shown + " (loaded, outside the player's area) moved from " +
                        was.ToString("F0", CultureInfo.InvariantCulture) + " to "
                            + spot.ToString("F1", CultureInfo.InvariantCulture) + (follow ? ", follows" : ", to die"));
            ok = true;
        }

        if (RuleLog.Due("TrollSummon.BringLoaded:248", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSummon.BringLoaded:248", RuleLog.StatusSeconds,
                $"TrollSummon.BringLoaded: returns {ok} - inputs (id={id}, shown={shown})");
        }

        return ok;
    }

    // A troll that is not loaded: its ZDO gets the new position and the follow or patrol data.
    internal static bool BringStored(string id, Player p, string shown, bool follow, Vector3 spot)
    {
        bool ok = false;
        ZDO z = Find(id);
        if (z == null)
        {
            Notify.Show(Loc.T("stevethetroll_order_unknown"), Notify.Kind.Warn);
            ModLog.Warn("TrollSummon: no troll data with id " + id + " in this world");
        }
        else if (z.HasOwner() && !z.IsOwner())
        {
            ok = TrollCommands.Other(shown);
        }
        else
        {
            Vector3 from = z.GetPosition();
            z.SetPosition(spot);
            z.Set(ZDOVars.s_follow, follow ? p.GetPlayerName() : "");
            z.Set(ZDOVars.s_patrol, !follow);
            if (!follow)
            {
                z.Set(ZDOVars.s_patrolPoint, spot);
            }

            TrollRegistry.MovedTo(id, spot);
            ModLog.Info("TrollSummon: " + shown + " (not loaded) moved from "
                + from.ToString("F0", CultureInfo.InvariantCulture) + " (" +
                        Vector3.Distance(from, p.transform.position).ToString("F0", CultureInfo.InvariantCulture)
                            + " m) to " + spot.ToString("F1", CultureInfo.InvariantCulture)
                        + (follow ? ", follow target '" + p.GetPlayerName() + "'" : ", to die when loaded"));
            ok = true;
        }

        if (RuleLog.Due("TrollSummon.BringStored:288", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSummon.BringStored:288", RuleLog.StatusSeconds,
                $"TrollSummon.BringStored: returns {ok} - inputs (id={id}, shown={shown})");
        }

        return ok;
    }

    /// Next to the player: a few metres behind and to the side, on the ground.
    internal static Vector3 Spot(Player p)
    {
        if (RuleLog.Due("TrollSummon.Spot", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSummon.Spot", RuleLog.StatusSeconds, $"TrollSummon.Spot(p={p})");
        }

        Transform t = p.transform;
        Vector3 s = t.position - t.forward * BehindMetres + t.right * SideMetres;
        float ground = ZoneSystem.instance != null ? ZoneSystem.instance.GetGroundHeight(s) : s.y;
        // user 2026-12-11: a ray from above finds a Troll Hub's top platform (a piece) that the terrain height does not
        // know about
        bool hit = Physics.Raycast(new Vector3(s.x, t.position.y + LandingRayAbove, s.z), Vector3.down,
            out RaycastHit top, LandingRayAbove + LandingRayBelow, LandingMask);
        s.y = LandingRules.StandY(hit, hit ? top.point.y : 0f, ground, t.position.y);
        Vector3 spotResult = s;
        if (RuleLog.Due("TrollSummon.Spot:321", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSummon.Spot:321", RuleLog.StatusSeconds, $"TrollSummon.Spot: returns {spotResult}");
        }

        return spotResult;
    }

    internal static ZDO Find(string id)
    {
        if (RuleLog.Due("TrollSummon.Find", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSummon.Find", RuleLog.StatusSeconds, $"TrollSummon.Find(id={id})");
        }

        ZDO found = null;
        ZDOMan zm = ZDOMan.instance;
        if (zm != null)
        {
            var list = new List<ZDO>();
            int index = 0;
            int guard = 0;
            bool scanDone;
            do
            {
                scanDone = zm.GetAllZDOsWithPrefabIterative(TrollTaming.TrollPrefab, list, ref index);
            } while (!scanDone && guard++ < MaxScanSteps);

            found = list.Find(z => z != null && z.GetString(TrollRegistry.IdKey) == id);
        }

        if (RuleLog.Due("TrollSummon.Find:353", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSummon.Find:353", RuleLog.StatusSeconds,
                $"TrollSummon.Find: returns {found} - inputs (id={id})");
        }

        return found;
    }
}
