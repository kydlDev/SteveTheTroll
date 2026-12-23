// GroundPoint.cs - A point, or a direction, on the ground plane (world X and Z). Game-free

using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Farming.Domain;

/// <summary>A point, or a direction, on the ground plane (world X and Z). Game-free.</summary>
internal readonly record struct GroundPoint
{
    internal GroundPoint(float x, float z)
    {
        if (RuleLog.Due("GroundPoint.GroundPoint", RuleLog.StatusSeconds))
        {
            RuleLog.Every("GroundPoint.GroundPoint", RuleLog.StatusSeconds, $"GroundPoint.GroundPoint(x={x}, z={z})");
        }

        X = x;
        Z = z;
    }

    internal float X { get; }
    internal float Z { get; }
}
