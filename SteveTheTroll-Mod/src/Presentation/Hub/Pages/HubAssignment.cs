// HubAssignment.cs - Reads and writes which Troll Hub a troll is assigned to

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Presentation.Hub.Pages;

/// <summary>Reads and writes which Troll Hub a troll is assigned to.</summary>
internal static class HubAssignment
{
    internal static ZDO ZdoOf(TrollInfo t)
    {
        if (RuleLog.Due("HubAssignment.ZdoOf", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubAssignment.ZdoOf", RuleLog.StatusSeconds, $"HubAssignment.ZdoOf(t={t})");
        }

        string[] parts = (t.Id ?? "").Split(':');
        long user;
        uint id;
        if (parts.Length != 2 || !long.TryParse(parts[0], out user) || !uint.TryParse(parts[1], out id) ||
            ZDOMan.instance == null)
        {
            if (RuleLog.Due("HubAssignment.ZdoOf:214", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubAssignment.ZdoOf:214", RuleLog.StatusSeconds,
                    $"HubAssignment.ZdoOf: returns null - inputs (t={t})");
            }

            return null;
        }

        ZDO zDO = ZDOMan.instance.GetZDO(new ZDOID(user, id));
        if (RuleLog.Due("HubAssignment.ZdoOf:225", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubAssignment.ZdoOf:225", RuleLog.StatusSeconds, $"HubAssignment.ZdoOf: returns {zDO}");
        }

        return zDO;
    }

    internal static int Assigned(TrollInfo t)
    {
        if (RuleLog.Due("HubAssignment.Assigned", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubAssignment.Assigned", RuleLog.StatusSeconds, $"HubAssignment.Assigned(t={t})");
        }

        ZDO z = ZdoOf(t);
        int assigned = z != null ? z.GetInt(HubRegistry.AssignKey) : 0;
        if (RuleLog.Due("HubAssignment.Assigned:244", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubAssignment.Assigned:244", RuleLog.StatusSeconds,
                $"HubAssignment.Assigned: returns {assigned}");
        }

        return assigned;
    }

    internal static void Assign(TrollInfo t, int number)
    {
        ZDO z = ZdoOf(t);
        if (z == null)
        {
            ModLog.Warn("HubAssignment: troll " + t.Id + " is not known to the world - cannot assign");
            return;
        }

        ZNetView nv = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(z) : null;
        if (nv != null)
        {
            nv.ClaimOwnership();
        }
        else
        {
            z.SetOwner(ZDOMan.GetSessionID());
        }

        z.Set(HubRegistry.AssignKey, number);
        ModLog.Info("HubAssignment: " + t.Shown(null) + " now uses "
            + (number == 0 ? "the nearest hub" : "HUB " + number));
        if (HubTab.Tab != null)
        {
            HubTab.Tab.Refresh();
        }
    }
}
