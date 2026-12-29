using System;

namespace HullShaper.Core;

/// <summary>Point in a face's plane, projected onto two of the axes.</summary>
internal readonly struct Vec2(double x, double y)
{
    public double X { get; } = x;
    public double Y { get; } = y;

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);

    public double Dot(Vec2 b) => X * b.X + Y * b.Y;

    /// <summary>Area of the parallelogram that the vectors span, positive when b is counter-clockwise from this.</summary>
    public double Cross(Vec2 b) => X * b.Y - Y * b.X;

    public double Length => Math.Sqrt(Dot(this));

    public static Vec2 Midpoint(Vec2 a, Vec2 b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2);
    public static double DistanceSquared(Vec2 a, Vec2 b) => (a - b).Dot(a - b);

    public bool IsAt(Vec2 other) => DistanceSquared(this, other) < Tolerances.OnFace * Tolerances.OnFace;
}
