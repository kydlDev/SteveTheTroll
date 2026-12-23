// TrollKeepOut.cs - 2026-12-12 (user: "trolls get far too close to the player ... pathfind around the ...

using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Home.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>
///     2026-12-12 (user: "trolls get far too close to the player ... pathfind around the player, not into the player"):
///     every walk of a tamed troll (BaseAI.MoveTo - follow, farming, home, orders) keeps out of the circle of
///     PlayerKeepOutRange (5 m) around the local player (KeepOutRules): it stops at the edge or walks around it. The
///     player may walk into the circle. A troll with a creature to fight is not held back.
/// </summary>
internal static class TrollKeepOut
{
    private const float LogPause = 5f;

    private static float _nextLog;

    /// <summary>
    ///     Harmony prefix of BaseAI.MoveTo: changes the walk target. Expected outcome: always true (the walk goes on,
    ///     to the new target).
    /// </summary>
    internal static bool Prefix(BaseAI ai, Character body, ref Vector3 point)
    {
        if (RuleLog.Due("TrollKeepOut.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollKeepOut.Prefix", RuleLog.StatusSeconds,
                $"TrollKeepOut.Prefix(ai={ai}, body={body}, point={point})");
        }

        float radius = ModSettings.PlayerKeepOutRange.Value;
        Player player = Player.m_localPlayer;
        bool applies = radius > 0f && player != null && TrollIs.Tamed(body) && !FightsCreature(ai);
        if (applies)
        {
            Vector3 me = body.transform.position;
            Vector3 p = player.transform.position;
            if (KeepOutRules.Detour(new KeepOutRules.Flat(me.x, me.z), new KeepOutRules.Flat(p.x, p.z),
                    new KeepOutRules.Flat(point.x, point.z), radius, Spread(body), out KeepOutRules.Flat walk))
            {
                float wx = walk.X;
                float wz = walk.Z;
                if (Time.time >= _nextLog)
                {
                    _nextLog = Time.time + LogPause;
                    ModLog.Verbose("TrollKeepOut: " + TrollTaming.Tag(body) + " keeps out of "
                        + radius.ToString("F1", CultureInfo.InvariantCulture) +
                                   " m around " + player.GetPlayerName() + " - walks to ("
                                       + wx.ToString("F1", CultureInfo.InvariantCulture) + ", " +
                                   wz.ToString("F1", CultureInfo.InvariantCulture) + ") instead of ("
                                       + point.x.ToString("F1", CultureInfo.InvariantCulture) + ", " +
                                   point.z.ToString("F1", CultureInfo.InvariantCulture) + ")");
                }

                point = new Vector3(wx, point.y, wz);
            }
        }

        if (RuleLog.Due("TrollKeepOut.Prefix:ret", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollKeepOut.Prefix:ret", RuleLog.StatusSeconds,
                $"TrollKeepOut.Prefix: returns true - applies {applies}, point {point}");
        }

        return true;
    }

    // Every troll gets its own place on the circle: -40 .. +40 degrees from the straight line to the player, by id.
    // Expected outcome: the turn in radians.
    private static float Spread(Character body)
    {
        float turn = (Math.Abs(body.GetInstanceID()) % 5 - 2) * 0.35f;
        if (RuleLog.Due("TrollKeepOut.Spread", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollKeepOut.Spread", RuleLog.StatusSeconds,
                $"TrollKeepOut.Spread: returns {turn} - body {body}");
        }

        return turn;
    }

    // A troll with a creature to fight walks to it wherever it is. Expected outcome: false for any other AI.
    private static bool FightsCreature(BaseAI ai)
    {
        var monster = ai as MonsterAI;
        bool fights = monster != null && monster.GetTargetCreature() != null;
        if (RuleLog.Due("TrollKeepOut.FightsCreature", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollKeepOut.FightsCreature", RuleLog.StatusSeconds,
                $"TrollKeepOut.FightsCreature: returns {fights} - ai {ai}");
        }

        return fights;
    }
}
