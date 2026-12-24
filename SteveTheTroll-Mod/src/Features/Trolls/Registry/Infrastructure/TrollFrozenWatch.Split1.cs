// TrollFrozenWatch.Split1.cs - Troll Frozen Watch

using System.Collections;
using System.Globalization;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Domain;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

// Size split of TrollFrozenWatch (PROJECT_RULES 7): the members of TrollFrozenWatch.cs that did not fit the 500-line
// limit, unchanged.
internal static partial class TrollFrozenWatch
{
    private const float AboveGround = 0.5f;

    /// Removes the troll's scene object but keeps its ZDO (position, inventory, owner, tame state): the view lets go of
    /// the ZDO, the scene forgets the instance, then only the GameObject is destroyed. Expected outcome: true when
    /// done; false (nothing changed) when the scene's instance table cannot be reached.
    internal static bool DropInstanceKeepZdo(ZNetView view)
    {
        if (RuleLog.Due("Watch.DropInstanceKeepZdo", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Watch.DropInstanceKeepZdo", RuleLog.StatusSeconds,
                $"Watch.DropInstanceKeepZdo(view={view})");
        }

        ZDO zdo = view.GetZDO();
        var instances =
            AccessTools.Field(typeof(ZNetScene), "m_instances")?.GetValue(ZNetScene.instance) as IDictionary;
        if (zdo == null || instances == null)
        {
            if (RuleLog.Due("Watch.DropInstanceKeepZdo:486", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Watch.DropInstanceKeepZdo:486", RuleLog.StatusSeconds,
                    $"Watch.DropInstanceKeepZdo: returns false - inputs (view={view})");
            }

            return false;
        }

        view.ResetZDO();
        instances.Remove(zdo);
        Object.Destroy(view.gameObject);
        if (RuleLog.Due("Watch.DropInstanceKeepZdo:500", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Watch.DropInstanceKeepZdo:500", RuleLog.StatusSeconds,
                $"Watch.DropInstanceKeepZdo: returns true - inputs (view={view})");
        }

        return true;
    }


    internal static void CatchUp(ZDO z, Character c, Watch w, Vector3 pos, long me)
    {
        float d;
        HubInfo hub = HubRegistry.Nearest(me, pos, out d);
        if (hub == null || d <= 0f)
        {
            // no route known: the lower rungs and the player's message have to do
            if (RuleLog.Due("Watch.CatchUp:517", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Watch.CatchUp:517", RuleLog.StatusSeconds,
                    $"Watch.CatchUp: returns - inputs (z={z}, c={c}, w={w}, pos={pos}, me={me})");
            }

            return;
        }

        Vector3 dir = hub.Pos - pos;
        dir.y = 0f;
        Vector3 to = pos + dir.normalized * FrozenRules.CatchUpStep(d);
        if (ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(ZoneSystem.GetZone(to)))
        {
            to.y = ZoneSystem.instance.GetGroundHeight(to) + AboveGround;
        }
        else
        {
            to.y = pos.y;
        }

        if (!z.IsOwner())
        {
            z.SetOwner(ZDOMan.GetSessionID());
        }

        z.SetPosition(to);
        if (c != null)
        {
            c.transform.position = to;
        }

        w.Pos = to; // our own move does not end the freeze: the ladder goes on until the troll moves by itself
        ModLog.Decision("TrollFrozenWatch.catchUp",
            "moved " + FrozenRules.CatchUpStep(d).ToString("F0", CultureInfo.InvariantCulture) + " m toward "
            + hub.Name, "from " +
                        pos.ToString("F0", CultureInfo.InvariantCulture) + " to "
                        + to.ToString("F0", CultureInfo.InvariantCulture) +
                        ", " + d.ToString("F0", CultureInfo.InvariantCulture) + " m from the hub");
    }


    internal static void Tell(Watch w, Vector3 pos, float still)
    {
        if (RuleLog.Due("Watch.Tell", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Watch.Tell", RuleLog.StatusSeconds, $"Watch.Tell(w={w}, pos={pos}, still={still})");
        }

        TrollInfo info = TrollRegistry.Peek().Find(k => k.Id == w.SttId);
        string name = info != null ? info.Shown(k => Loc.T(k)) : GameText.Of("$enemy_troll");
        Notify.Show(
            Loc.T("stevethetroll_troll_stuck", name, pos.x.ToString("0", CultureInfo.InvariantCulture),
                pos.z.ToString("0", CultureInfo.InvariantCulture), still.ToString("0", CultureInfo.InvariantCulture)),
            Notify.Kind.Farm);
    }


    internal sealed class Watch
    {
        internal float NextCatchUp;
        internal Vector3 Pos;
        internal FrozenStage Stage;
        internal float StillSince;
        internal string SttId = "";
    }
}
