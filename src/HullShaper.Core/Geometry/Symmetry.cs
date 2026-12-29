using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Mirror plane perpendicular to an axis, at an offset along it. FtD places mirror planes in half-block steps, so an
/// integer offset passes through block centres and a half-integer offset lies on block boundaries.
/// </summary>
public readonly struct MirrorPlane(Axis axis, double offset) : IEquatable<MirrorPlane>
{
    public Axis Axis { get; } = axis;
    public double Offset { get; } = offset;

    public double SignedDistance(Vec3 p) => p[Axis] - Offset;
    public Vec3 Reflect(Vec3 p) => p.With(Axis, 2 * Offset - p[Axis]);
    public Vec3 Project(Vec3 p) => p.With(Axis, Offset);

    internal bool Contains(Vec3 p) => Side(p) == 0;

    internal int Side(Vec3 p) => SignedDistance(p) is var distance && Math.Abs(distance) < Tolerances.SamePoint ? 0 : Math.Sign(distance);

    internal bool HasOnOneSide(Vec3 a, Vec3 b) => Side(a) * Side(b) > 0;

    /// <summary>The sum of a cell's and its mirror image's coordinates along the axis, or null if the plane doesn't map cells onto cells.</summary>
    internal int? CellSum => Offset * 2 is var twice && Math.Abs(twice - Math.Round(twice)) < Tolerances.Rounding ? (int)Math.Round(twice) : null;

    public bool Equals(MirrorPlane other) => Axis == other.Axis && Offset == other.Offset;
    public override bool Equals(object? obj) => obj is MirrorPlane other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Axis, Offset);
}

/// <summary>Mirror planes that a body is symmetric about.</summary>
public sealed class Symmetry : IEquatable<Symmetry>
{
    private Symmetry(IReadOnlyList<MirrorPlane> planes)
    {
        Planes = planes;
        var reflections = new List<Reflection>();
        for (int mask = 1; mask < 1 << planes.Count; mask++) reflections.Add(new Reflection(planes, mask));
        Reflections = reflections;
    }

    public static Symmetry None { get; } = new([]);

    public IReadOnlyList<MirrorPlane> Planes { get; }

    /// <summary>With two planes: each plane on its own, then both together.</summary>
    internal IReadOnlyList<Reflection> Reflections { get; }

    public static Symmetry Of(params MirrorPlane[] planes)
    {
        if (planes.Select(p => p.Axis).Distinct().Count() != planes.Length)
            throw new ArgumentException("Mirror planes must be perpendicular to different axes.", nameof(planes));
        return planes.Length == 0 ? None : new Symmetry(planes);
    }

    public bool Equals(Symmetry? other) => other is not null && Planes.SequenceEqual(other.Planes);
    public override bool Equals(object? obj) => Equals(obj as Symmetry);
    public override int GetHashCode() => Planes.Aggregate(0, HashCode.Combine);

    internal bool IsOnPlane(int plane, Vec3 p) => Planes[plane].Contains(p);
}

/// <summary>
/// Reflection through a combination of a symmetry's planes. The order doesn't matter, because the planes are
/// perpendicular to different axes.
/// </summary>
internal readonly struct Reflection(IReadOnlyList<MirrorPlane> planes, int mask)
{
    public int Mask { get; } = mask;

    public int? OnlyPlane
    {
        get
        {
            for (int i = 0; i < planes.Count; i++)
                if (Mask == 1 << i) return i;
            return null;
        }
    }

    public bool Includes(int plane) => (Mask & (1 << plane)) != 0;

    public bool ReversesOrientation
    {
        get
        {
            int count = 0;
            for (int m = Mask; m != 0; m >>= 1) count += m & 1;
            return count % 2 == 1;
        }
    }

    public Vec3 Apply(Vec3 p)
    {
        for (int i = 0; i < planes.Count; i++)
            if (Includes(i)) p = planes[i].Reflect(p);
        return p;
    }
}
