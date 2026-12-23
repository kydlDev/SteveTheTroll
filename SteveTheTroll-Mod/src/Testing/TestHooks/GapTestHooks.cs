// GapTestHooks.cs - D-177 (fix10 review, user: "add tests first"): hooks for the features that had no ...

using System.Linq;
using SteveTheTroll.Core;
using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     D-177 (fix10 review, user: "add tests first"): hooks for the features that had no in-game test - a newly tamed
///     troll walks to its tamer (D-043), the spawn boost cap around the bed (D-042 / D-085), half / 1.5x speed by hub
///     distance (D-135), one troll per tree and the friend detour (D-151), the 15 m ring in water and no ship damage
///     (D-131), the Troll Club breaking special trees (D-120). Every hook calls the mod's real code on real game
///     objects; none decides an outcome itself.
/// </summary>
internal static partial class GapTestHooks
{
    private const float BeyondKeepOut = 2f;

    private const float NothingNearCm = 1000f;
    private const float NearMetres = 6f;
    private const float LittleAboveGround = 0.2f;

    // ---- one troll per tree, friend detour (D-151)
    // ------------------------------------------------------------------------------------------------------

    // ---- the player out of the trolls' way (D-178)
    // ------------------------------------------------------------------------------------------------------

    /// D-178: tamed trolls that came within 4 m of the player since stt.reset (TestProximityWatch).
    [TestHook("stt.trollContacts")]
    private static int TrollContacts()
    {
        return TestProximityWatch.Contacts;
    }

    /// D-178: the player steps `back` m backwards (still facing +z, the scene in view) once the test has placed
    /// everything - trolls that farm, unload or go to the bed (which stt.reset put on the player's spot) no longer walk
    /// into the player. Call it AFTER every player-relative step. Expected outcome: the new position.
    [TestHook("stt.observe")]
    private static string Observe(float back = 15f)
    {
        Player p = Player.m_localPlayer;
        Vector3 to = p.transform.position + new Vector3(0f, 0f, -back);
        to.y = ZoneSystem.instance.GetGroundHeight(to) + LittleAboveGround;
        ArenaTestHooks.Place(p, to, Quaternion.identity);

        ModLog.Info("GapTestHooks: the player watches from " + to.ToString("F0", CultureInfo.InvariantCulture) + " ("
            + back.ToString("F0", CultureInfo.InvariantCulture) +
                    " m back, out of the trolls' way)");
        return to.ToString("F0", CultureInfo.InvariantCulture);
    }

    /// D-179: bad spots remembered now (TrollPath).
    [TestHook("stt.badSpots")]
    private static int BadSpots()
    {
        return TrollPath.BadSpotCount;
    }

    // ---- taming / arrival (D-043)
    // -----------------------------------------------------------------------------------------------------------------

    /// The game's taming countdown of a wild troll is set to its last `seconds` - the mod's own TrollTamingPatch
    /// finishes the taming (owner, name, arrival). Expected outcome: the time left.
    [TestHook("stt.tameSoon")]
    private static float TameSoon(GameObject troll, float seconds = 0.5f)
    {
        ZNetView v = troll.GetComponent<ZNetView>();
        v.ClaimOwnership();
        v.GetZDO().Set(ZDOVars.s_tameTimeLeft, seconds);
        return v.GetZDO().GetFloat(ZDOVars.s_tameTimeLeft);
    }

    /// D-043: "walking" while TrollArrival runs, "arrived" once it is gone with the troll within 6 m (7 m with the 5 m
    /// keep-out circle) of the player and no follow order, else what is wrong.
    [TestHook("stt.arrival")]
    private static string Arrival(GameObject troll)
    {
        if (troll.GetComponent<TrollArrival>() != null)
        {
            return "walking";
        }

        MonsterAI ai = troll.GetComponent<MonsterAI>();
        float d = Vector3.Distance(troll.transform.position, Player.m_localPlayer.transform.position);
        bool follows = ai != null && ai.GetFollowTarget() != null;
        return d <= Math.Max(NearMetres, ModSettings.PlayerKeepOutRange.Value + BeyondKeepOut) && !follows
            ? "arrived"
            : "not arrived (" + d.ToString("F1", CultureInfo.InvariantCulture) + " m, follows " + follows + ")";
    }

    // ---- spawn boost cap (D-042 / D-085)
    // ----------------------------------------------------------------------------------------------------------------

    // ---- hub speed (D-135)
    // -----------------------------------------------------------------------------------------------------------------

    /// The owner's set bonus (SE_STT_SteveTheTroll) is active.
    [TestHook("stt.setActive")]
    private static bool SetActive()
    {
        Player p = Player.m_localPlayer;
        return CostumeItems.SetEffectHash != 0 && p.GetSEMan().HaveStatusEffect(CostumeItems.SetEffectHash);
    }

    /// The speed factor HubSpeed gives this troll now, in per mille (1250 = the usual tamed x1.25). Expected outcome:
    /// 625 with no hub within 2250 m, 1500 in a hub circle.
    [TestHook("stt.hubSpeedPermille")]
    private static int HubSpeedPermille(GameObject troll)
    {
        return Mathf.RoundToInt(HubSpeed.Factor(troll.GetComponent<Character>(), ModSettings.TamedSpeedFactor.Value) *
                                NothingNearCm);
    }

    /// The troll's APPLIED run speed against the prefab's, in per mille (what TamedTrollSpeed set on the instance).
    [TestHook("stt.runSpeedPermille")]
    private static int RunSpeedPermille(GameObject troll)
    {
        Character c = troll.GetComponent<Character>();
        Character prefab = ZNetScene.instance.GetPrefab(TrollTaming.TrollPrefab).GetComponent<Character>();
        int v = Mathf.RoundToInt(c.m_runSpeed / prefab.m_runSpeed * 1000f);
        ModLog.Info("GapTestHooks: run speed " + c.m_runSpeed.ToString("F2", CultureInfo.InvariantCulture)
            + " m/s (prefab " +
                    prefab.m_runSpeed.ToString("F2", CultureInfo.InvariantCulture) + ") = " + v + " per mille");
        return v;
    }

}
