// HubKeepOut.cs - User 2026-12-11: trolls cannot walk into the hub's stone, they take the stairs. A ...

using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     User 2026-12-11: trolls cannot walk into the hub's stone, they take the stairs. A troll that is inside it anyway
///     (teleported, dropped by a zone load, pushed) is put on the hub's top platform. Once a second, own loaded trolls
///     only: a ray down from 3 m above the feet that hits a hub surface 0.5 .. 2.5 m over them
///     (LandingRules.NeedsLift); a troll on a floor or stair has the surface at its feet.
/// </summary>
internal static class HubKeepOut
{
    private const float TickSeconds = 1f;
    private const float RayAbove = 3f;
    private const float RayBelow = 1f;
    private static readonly int PieceMask = LayerMask.GetMask("piece", "static_solid", "Default");
    private static float _next;

    /// Trolls lifted since the game started (the lab test reads it).
    internal static int Lifts { get; private set; }

    /// <summary>Expected outcome: the number of trolls lifted out of a hub this tick.</summary>
    internal static int Tick()
    {
        // Called every frame from Plugin.Update: the not-due path logs only through the 2 s throttle (rule 38).
        if (Time.time < _next)
        {
            if (RuleLog.IsOn() && RuleLog.Due("HubKeepOut.Tick:wait", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubKeepOut.Tick:wait", RuleLog.StatusSeconds,
                    $"HubKeepOut.Tick: returns 0 - next check in {_next - Time.time} s (time {Time.time})");
            }

            return 0;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HubKeepOut.Tick: entered (time {Time.time}, next {_next})");
        }

        _next = Time.time + TickSeconds;
        Player me = Player.m_localPlayer;
        if (me == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"HubKeepOut.Tick: returns 0 - no local player ({me})");
            }

            return 0;
        }

        int lifted = 0;
        long owner = me.GetPlayerID();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c != null && c.IsTamed() && !c.IsDead() && TrollTaming.IsTroll(c) && TrollTaming.Owner(c) == owner &&
                Lift(c))
            {
                lifted++;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HubKeepOut.Tick: returns {lifted}");
        }

        return lifted;
    }

    private static bool Lift(Character troll)
    {
        ZNetView view = troll.GetComponent<ZNetView>();
        if (view == null || !view.IsValid() || !view.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"HubKeepOut.Lift: returns false - {troll} is not owned here");
            }

            return false;
        }

        Vector3 feet = troll.transform.position;
        // a hub surface (a stone floor / stair top) 0.5 .. 2.5 m ABOVE the feet: the troll is under or in the platform
        // (the space under the floors is hollow, so a probe of the stone itself finds nothing)
        bool hit = Physics.Raycast(feet + Vector3.up * RayAbove, Vector3.down, out RaycastHit top, RayAbove + RayBelow,
                       PieceMask) &&
                   top.collider.GetComponentInParent<TrollHubPiece>() != null;
        float surface = hit ? top.point.y : 0f;
        if (!LandingRules.NeedsLift(hit, surface, feet.y))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"HubKeepOut.Lift: returns false - {troll} is not under a hub platform (hit {hit}, " +
                    $"surface {surface}, feet {feet.y})");
            }

            return false;
        }

        var to = new Vector3(feet.x, LandingRules.PlatformY(true, surface, 0f), feet.z);
        troll.transform.position = to;
        Rigidbody body = troll.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.position = to;
            body.linearVelocity = Vector3.zero;
        }

        view.GetZDO().SetPosition(to);
        Lifts++;
        ModLog.Info("HubKeepOut: " + TrollTaming.Tag(troll) + " was inside a Troll Hub at " + feet.ToString("F1", CultureInfo.InvariantCulture) +
                    " - put on its platform at " + to.ToString("F1", CultureInfo.InvariantCulture));
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HubKeepOut.Lift: returns true - {troll} moved to {to}");
        }

        return true;
    }
}
