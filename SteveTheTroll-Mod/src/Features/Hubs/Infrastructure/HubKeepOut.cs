using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     User 2026-12-11: trolls cannot walk into the hub's stone, they take the stairs. A troll that is inside it anyway (teleported, dropped by a zone
///     load, pushed) is put on the hub's top platform. Once a second, own loaded trolls only: a small sphere just above the feet that overlaps a piece of a
///     hub means the feet are in stone (a troll that stands on a floor or stair clears it by a few centimetres).
/// </summary>
internal static class HubKeepOut
{
    private const float TickSeconds = 1f, ProbeLift = 0.3f, ProbeRadius = 0.25f, RayAbove = 5f, RayLength = 8f;
    private static readonly Collider[] Buffer = new Collider[16];
    private static readonly int PieceMask = LayerMask.GetMask("piece", "static_solid", "Default");
    private static float _next;

    /// <summary>Expected outcome: the number of trolls lifted out of a hub this tick.</summary>
    internal static int Tick()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"HubKeepOut.Tick: entered (time {Time.time}, next {_next})");
        if (Time.time < _next)
        {
            if (RuleLog.IsOn()) ModLog.Verbose($"HubKeepOut.Tick: returns 0 - next check in {_next - Time.time} s");
            return 0;
        }

        _next = Time.time + TickSeconds;
        Player me = Player.m_localPlayer;
        if (me == null)
        {
            if (RuleLog.IsOn()) ModLog.Verbose($"HubKeepOut.Tick: returns 0 - no local player ({me})");
            return 0;
        }

        int lifted = 0;
        long owner = me.GetPlayerID();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c != null && c.IsTamed() && !c.IsDead() && TrollTaming.IsTroll(c) && TrollTaming.Owner(c) == owner && Lift(c))
            {
                lifted++;
            }
        }

        if (RuleLog.IsOn()) ModLog.Verbose($"HubKeepOut.Tick: returns {lifted}");
        return lifted;
    }

    private static bool Lift(Character troll)
    {
        ZNetView view = troll.GetComponent<ZNetView>();
        if (view == null || !view.IsValid() || !view.IsOwner())
        {
            if (RuleLog.IsOn()) ModLog.Verbose($"HubKeepOut.Lift: returns false - {troll} is not owned here");
            return false;
        }

        Vector3 feet = troll.transform.position;
        int n = Physics.OverlapSphereNonAlloc(feet + Vector3.up * ProbeLift, ProbeRadius, Buffer, PieceMask);
        TrollHubPiece hub = null;
        for (int i = 0; i < n && hub == null; i++)
        {
            hub = Buffer[i].GetComponentInParent<TrollHubPiece>();
        }

        if (hub == null)
        {
            if (RuleLog.IsOn()) ModLog.Verbose($"HubKeepOut.Lift: returns false - {troll} is not in a hub ({n} collider(s) at its feet)");
            return false;
        }

        float hubY = hub.transform.position.y;
        bool hit = Physics.Raycast(new Vector3(feet.x, hubY + RayAbove, feet.z), Vector3.down, out RaycastHit top, RayLength, PieceMask) &&
                   top.collider.GetComponentInParent<TrollHubPiece>() != null;
        var to = new Vector3(feet.x, LandingRules.PlatformY(hit, hit ? top.point.y : 0f, hubY), feet.z);
        troll.transform.position = to;
        Rigidbody body = troll.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.position = to;
            body.linearVelocity = Vector3.zero;
        }

        view.GetZDO().SetPosition(to);
        ModLog.Info("HubKeepOut: " + TrollTaming.Tag(troll) + " was inside a Troll Hub at " + feet.ToString("F1") + " - put on its platform at " + to.ToString("F1"));
        { if (RuleLog.IsOn()) ModLog.Verbose($"HubKeepOut.Lift: returns true - {troll} moved to {to}"); return true; }
    }
}
