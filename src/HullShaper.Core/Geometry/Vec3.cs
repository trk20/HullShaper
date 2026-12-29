using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Point or direction in construct space, in metres (a block is 1 m). +z is forward, +y is up.</summary>
public readonly struct Vec3 : IEquatable<Vec3>
{
    public Vec3(double x, double y, double z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    public double X { get; }
    public double Y { get; }
    public double Z { get; }

    public static Vec3 Zero => default;

    public double this[Axis axis] => axis switch
    {
        Axis.X => X,
        Axis.Y => Y,
        _ => Z,
    };

    public Vec3 With(Axis axis, double value) => axis switch
    {
        Axis.X => new Vec3(value, Y, Z),
        Axis.Y => new Vec3(X, value, Z),
        _ => new Vec3(X, Y, value),
    };

    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator -(Vec3 a) => new(-a.X, -a.Y, -a.Z);
    public static Vec3 operator *(Vec3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator /(Vec3 a, double s) => new(a.X / s, a.Y / s, a.Z / s);

    public double Dot(Vec3 b) => X * b.X + Y * b.Y + Z * b.Z;
    public Vec3 Cross(Vec3 b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
    public double Length => Math.Sqrt(Dot(this));

    internal bool IsAt(Vec3 other) => (this - other).Length < Tolerances.SamePoint;

    internal static Vec3 Mean(IReadOnlyCollection<Vec3> points) => points.Aggregate(Zero, (sum, p) => sum + p) / points.Count;

    internal static Vec3 Lowest(Vec3 a, Vec3 b, Vec3 c) => Lower(a, Lower(b, c));

    internal static Vec3 Highest(Vec3 a, Vec3 b, Vec3 c) => Higher(a, Higher(b, c));

    internal static Vec3 Lower(Vec3 a, Vec3 b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));

    internal static Vec3 Higher(Vec3 a, Vec3 b) => new(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));

    /// <summary>Rounds each coordinate to 1e-9 m, so edits that should land on the same point store identical values.</summary>
    internal Vec3 Rounded() => new(Round(X), Round(Y), Round(Z));

    // Adding 0.0 turns -0 into 0.
    private static double Round(double v) => Math.Round(v * 1e9) / 1e9 + 0.0;

    public bool Equals(Vec3 other) => X == other.X && Y == other.Y && Z == other.Z;
    public override bool Equals(object? obj) => obj is Vec3 other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(X, Y, Z);
    public static bool operator ==(Vec3 a, Vec3 b) => a.Equals(b);
    public static bool operator !=(Vec3 a, Vec3 b) => !a.Equals(b);

    public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###}, {2:0.###})", X, Y, Z);
}
