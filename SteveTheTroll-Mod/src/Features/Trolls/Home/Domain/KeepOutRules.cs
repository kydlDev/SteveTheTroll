// KeepOutRules.cs - 2026-12-12 (user): no troll walks into the circle around the player; it stops at the ...

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Home.Domain;

/// <summary>
///     2026-12-12 (user): no troll walks into the circle around the player; it stops at the edge or walks around it.
///     Game-free rule: where a troll walking to a goal should really walk to. Flat metres (x / z).
/// </summary>
internal static class KeepOutRules
{
    private const float Touching = 0.01f;

    private const float Margin = 1f;
    private const float NearEdge = 1.5f;
    private const float MaxArcDegrees = 50f;

    /// <summary>
    ///     The point the troll walks to on its way to the goal while the circle of `radius` around the player stays
    ///     free: the goal itself when the straight way is free; the nearest point of the circle's edge when the goal
    ///     lies inside it; a point on the way round the edge when the straight way crosses the circle. A troll already
    ///     inside the circle (the player walked up to it, or it was jostled in) backs out to the edge when the goal is
    ///     deeper inside, otherwise it walks on. `spread` (radians) turns the edge point a goal inside the circle is
    ///     given along the circle, so several trolls that want the player do not all stand on the same spot. Expected
    ///     outcome: true when the walk target was changed.
    /// </summary>
    internal static bool Detour(Flat troll, Flat player, Flat goal, float radius, float spread, out Flat walk)
    {
        walk = goal;
        bool changed = false;
        if (radius > 0f)
        {
            float edge = radius + Margin;
            changed = Dist(troll, player) < radius
                ? Inside(troll, player, goal, edge, out walk)
                : Outside(troll, player, goal, radius, spread, out walk);
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Detour", RuleLog.StatusSeconds,
                $"KeepOutRules.Detour: returns {changed} - troll {troll}, player {player}, goal {goal}, radius " +
                $"{radius}, walk to {walk}");
        }

        return changed;
    }

    // The troll is inside the circle: it backs out when the goal is deeper. Expected outcome: true when it backs out.
    private static bool Inside(Flat troll, Flat player, Flat goal, float edge, out Flat walk)
    {
        float dTroll = Dist(troll, player);
        bool deeper = Dist(goal, player) < dTroll;
        float len = dTroll > 0.05f ? dTroll : 1f;
        float ax = dTroll > 0.05f ? troll.X - player.X : 1f;
        float az = dTroll > 0.05f ? troll.Z - player.Z : 0f;
        walk = deeper ? new Flat(player.X + ax / len * edge, player.Z + az / len * edge) : goal;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Inside", RuleLog.StatusSeconds,
                $"KeepOutRules.Inside: returns {deeper} - dTroll {dTroll}, walk to {walk}");
        }

        return deeper;
    }

    // The troll is outside the circle. Expected outcome: true when the walk target differs from the goal.
    private static bool Outside(Flat troll, Flat player, Flat goal, float radius, float spread, out Flat walk)
    {
        float edge = radius + Margin;
        float dTroll = Dist(troll, player);
        float dGoal = Dist(goal, player);
        Flat target = goal;
        bool changed = false;
        if (dGoal < radius)
        {
            // the goal is inside: stop at the edge, on the side the goal lies (the player himself: on the troll's side)
            Flat from = dGoal > 0.05f ? goal : troll;
            float ax = from.X - player.X;
            float az = from.Z - player.Z;
            float angle = (float)Math.Atan2(az, ax) + spread;
            target = new Flat(player.X + (float)Math.Cos(angle) * edge, player.Z + (float)Math.Sin(angle) * edge);
            changed = true;
        }

        walk = target;
        if (Crosses(troll.X, troll.Z, target.X, target.Z, player.X, player.Z, radius) && dTroll > Touching)
        {
            walk = Round(troll, player, target, edge, dTroll);
            changed = true;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Outside", RuleLog.StatusSeconds,
                $"KeepOutRules.Outside: returns {changed} - troll {troll}, goal {goal}, dTroll {dTroll}, dGoal " +
                $"{dGoal}, walk to {walk}");
        }

        return changed;
    }

    // A point on the way round the circle towards the goal's side. Expected outcome: a point at least `edge` from the
    // player.
    private static Flat Round(Flat troll, Flat player, Flat target, float edge, float dTroll)
    {
        float a = (float)Math.Atan2(troll.Z - player.Z, troll.X - player.X);
        float b = (float)Math.Atan2(target.Z - player.Z, target.X - player.X);
        float turn = Wrap(b - a);
        float sign = turn >= 0f ? 1f : -1f;
        float step = dTroll > edge + NearEdge
            ? (float)Math.Acos(edge / dTroll)
            : Math.Min(Math.Abs(turn), MaxArcDegrees * (float)Math.PI / 180f);
        float at = a + sign * step;
        float rad = dTroll > edge + NearEdge ? edge : Math.Max(edge, dTroll);
        var point = new Flat(player.X + (float)Math.Cos(at) * rad, player.Z + (float)Math.Sin(at) * rad);
        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Round", RuleLog.StatusSeconds,
                $"KeepOutRules.Round: returns {point} - step {step}, radius {rad}");
        }

        return point;
    }

    // Does the straight way (t to g) come closer than `radius` to the player? Expected outcome: false when it stays
    // clear.
    private static bool Crosses(float tx, float tz, float gx, float gz, float px, float pz, float radius)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Crosses", RuleLog.StatusSeconds,
                $"KeepOutRules.Crosses(troll=({tx}, {tz}), goal=({gx}, {gz}), player=({px}, {pz}), radius={radius})");
        }

        float dx = gx - tx;
        float dz = gz - tz;
        float len2 = dx * dx + dz * dz;
        float u = len2 < 0.0001f ? 0f : ((px - tx) * dx + (pz - tz) * dz) / len2;
        u = Math.Max(0f, Math.Min(1f, u));
        bool crosses = Dist(tx + dx * u, tz + dz * u, px, pz) < radius - 0.05f;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Crosses:ret", RuleLog.StatusSeconds,
                $"KeepOutRules.Crosses: returns {crosses} - u {u}");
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
            RuleLog.Every("KeepOutRules.Wrap", RuleLog.StatusSeconds,
                $"KeepOutRules.Wrap: returns {a} - input {input}");
        }

        return a;
    }

    private static float Dist(Flat a, Flat b)
    {
        float d = Dist(a.X, a.Z, b.X, b.Z);
        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Dist2", RuleLog.StatusSeconds,
                $"KeepOutRules.Dist: returns {d} - from {a} to {b}");
        }

        return d;
    }

    private static float Dist(float ax, float az, float bx, float bz)
    {
        float dx = ax - bx;
        float dz = az - bz;
        float d = (float)Math.Sqrt(dx * dx + dz * dz);
        if (RuleLog.IsOn())
        {
            RuleLog.Every("KeepOutRules.Dist", RuleLog.StatusSeconds,
                $"KeepOutRules.Dist: returns {d} - from ({ax}, {az}) to ({bx}, {bz})");
        }

        return d;
    }

    /// <summary>A point on the ground: flat metres (x / z).</summary>
    internal readonly record struct Flat
    {
        internal Flat(float x, float z)
        {
            X = x;
            Z = z;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("KeepOutRules.Flat", RuleLog.StatusSeconds, $"KeepOutRules.Flat: made at x {x}, z {z}");
            }
        }

        internal float X { get; }

        internal float Z { get; }

        public override string ToString()
        {
            string text = $"({X}, {Z})";
            if (RuleLog.IsOn())
            {
                RuleLog.Every("KeepOutRules.ToString", RuleLog.StatusSeconds,
                    $"KeepOutRules.ToString: returns {text} - x {X}, z {Z}");
            }

            return text;
        }
    }
}
