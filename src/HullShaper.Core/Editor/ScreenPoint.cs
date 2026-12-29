using System;

namespace HullShaper.Core;

/// <summary>Position on the screen, in pixels from the bottom left, with y running up.</summary>
public readonly struct ScreenPoint(double x, double y)
{
    public double X { get; } = x;
    public double Y { get; } = y;

    public double DistanceTo(ScreenPoint other) => Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y));

    internal (double Along, double Distance) ToSegment(ScreenPoint a, ScreenPoint b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, lengthSquared = dx * dx + dy * dy;
        double along = lengthSquared == 0 ? 0 : Math.Clamp(((X - a.X) * dx + (Y - a.Y) * dy) / lengthSquared, 0, 1);
        return (along, DistanceTo(new ScreenPoint(a.X + along * dx, a.Y + along * dy)));
    }

    public override string ToString() => $"({X:0.#}, {Y:0.#})";
}
