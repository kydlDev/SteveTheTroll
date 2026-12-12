using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Home.Domain;

/// <summary>
///     2026-12-12 (user): no troll walks into the circle around the player; it stops at the edge or walks around it.
///     Game-free rule: where a troll walking to a goal should really walk to. Flat metres (x / z).
/// </summary>
internal static class KeepOutRules
{
    private const float Margin = 1f, NearEdge = 1.5f, MaxArcDegrees = 50f;

    /// <summary>
    ///     The point the troll at (tx, tz) walks to on its way to the goal (gx, gz) while the circle of `radius` around
    ///     the player (px, pz) stays free: the goal itself when the straight way is free; the nearest point of the
    ///     circle's edge when the goal lies inside it; a point on the way round the edge when the straight way crosses
    ///     the circle. A troll already inside the circle (the player walked up to it) stays where it is when the goal
    ///     is deeper inside, otherwise it walks on. Expected outcome: true when the walk target was changed.
    /// </summary>
    internal static bool Detour(float tx, float tz, float px, float pz, float gx, float gz, float radius,
        out float wx, out float wz)
    {
        wx = gx;
        wz = gz;
        bool changed = false;
        if (radius > 0f)
        {
            float edge = radius + Margin;
            float dTroll = Dist(tx, tz, px, pz);
            float dGoal = Dist(gx, gz, px, pz);
            if (dTroll < radius)
            {
                changed = dGoal < dTroll;
                if (changed)
                {
                    // 2026-12-12 (follow-spacing: a follower jostled into the circle stayed there for good): it backs
                    // out to the edge, straight away from the player
                    float len = dTroll > 0.05f ? dTroll : 1f;
                    float ax = dTroll > 0.05f ? tx - px : 1f, az = dTroll > 0.05f ? tz - pz : 0f;
                    wx = px + ax / len * edge;
                    wz = pz + az / len * edge;
                }
            }
            else
            {
                changed = Outside(tx, tz, px, pz, ref wx, ref wz, radius, edge, dTroll, dGoal);
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Detour", 2d,
                $"KeepOutRules.Detour: returns {changed} - troll ({tx}, {tz}), player ({px}, {pz}), goal " +
                    $"({gx}, {gz}), " +
                $"radius {radius}, walk to ({wx}, {wz})");
        }

        return changed;
    }

    // The troll is outside the circle. Expected outcome: true when (wx, wz) differs from the goal.
    private static bool Outside(float tx, float tz, float px, float pz, ref float wx, ref float wz, float radius,
        float edge, float dTroll, float dGoal)
    {
        float gx = wx, gz = wz;
        bool changed = false;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Outside", 2d,
                $"KeepOutRules.Outside(troll=({tx}, {tz}), goal=({gx}, {gz}), dTroll={dTroll}, dGoal={dGoal})");
        }

        if (dGoal < radius)
        {
            // the goal is inside: stop at the edge, on the side the goal lies (the player himself: on the troll's side)
            float ax = dGoal > 0.05f ? gx - px : tx - px, az = dGoal > 0.05f ? gz - pz : tz - pz;
            float len = (float)Math.Sqrt(ax * ax + az * az);
            wx = px + ax / len * edge;
            wz = pz + az / len * edge;
            gx = wx;
            gz = wz;
            changed = true;
        }

        if (Crosses(tx, tz, gx, gz, px, pz, radius) && dTroll > 0.01f)
        {
            float a = (float)Math.Atan2(tz - pz, tx - px);
            float b = (float)Math.Atan2(gz - pz, gx - px);
            float turn = Wrap(b - a);
            float sign = turn >= 0f ? 1f : -1f;
            float step = dTroll > edge + NearEdge
                ? (float)Math.Acos(edge / dTroll)
                : Math.Min(Math.Abs(turn), MaxArcDegrees * (float)Math.PI / 180f);
            float at = a + sign * step;
            float rad = dTroll > edge + NearEdge ? edge : Math.Max(edge, dTroll);
            wx = px + (float)Math.Cos(at) * rad;
            wz = pz + (float)Math.Sin(at) * rad;
            changed = true;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Outside:ret", 2d,
                $"KeepOutRules.Outside: returns {changed} - walk to ({wx}, {wz})");
        }

        return changed;
    }

    // Does the straight way (t to g) come closer than `radius` to the player? Expected outcome: false when it stays
    // clear.
    private static bool Crosses(float tx, float tz, float gx, float gz, float px, float pz, float radius)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Crosses", 2d,
                $"KeepOutRules.Crosses(troll=({tx}, {tz}), goal=({gx}, {gz}), player=({px}, {pz}), radius={radius})");
        }

        float dx = gx - tx, dz = gz - tz;
        float len2 = dx * dx + dz * dz;
        float u = len2 < 0.0001f ? 0f : ((px - tx) * dx + (pz - tz) * dz) / len2;
        u = Math.Max(0f, Math.Min(1f, u));
        bool crosses = Dist(tx + dx * u, tz + dz * u, px, pz) < radius - 0.05f;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Crosses:ret", 2d, $"KeepOutRules.Crosses: returns {crosses} - u {u}");
        }

        return crosses;
    }

    private static float Wrap(float a)
    {
        const float twoPi = 6.2831855f;
        float input = a;
        while (a > Math.PI)
        {
            a -= twoPi;
        }

        while (a < -Math.PI)
        {
            a += twoPi;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Wrap", 2d, $"KeepOutRules.Wrap: returns {a} - input {input}");
        }

        return a;
    }

    private static float Dist(float ax, float az, float bx, float bz)
    {
        float dx = ax - bx, dz = az - bz;
        float d = (float)Math.Sqrt(dx * dx + dz * dz);
        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Dist", 2d,
                $"KeepOutRules.Dist: returns {d} - from ({ax}, {az}) to ({bx}, {bz})");
        }

        return d;
    }
}
