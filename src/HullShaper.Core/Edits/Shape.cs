using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

public enum ShapeKind
{
    Point,
    Line,
    Rectangle,
}

/// <summary>A point, an open polyline, or a rectangle's four corners, drawn on a flat area.</summary>
public sealed class Shape
{
    private Shape(ShapeKind kind, IReadOnlyList<Vec3> points)
    {
        Kind = kind;
        Points = points;
    }

    public ShapeKind Kind { get; }
    public IReadOnlyList<Vec3> Points { get; }

    public static Shape Point(Vec3 p) => new(ShapeKind.Point, [p]);

    public static Shape Line(IReadOnlyList<Vec3> points) =>
        points.Count >= 2 ? new(ShapeKind.Line, points) : throw new ArgumentException("A line needs at least two points.", nameof(points));

    public static Shape Rectangle(Vec3 a, Vec3 b, Vec3 c, Vec3 d) => new(ShapeKind.Rectangle, [a, b, c, d]);

    internal IEnumerable<(Vec3 A, Vec3 B)> Segments => Kind switch
    {
        ShapeKind.Point => [],
        ShapeKind.Rectangle => Points.Select((p, i) => (p, Points[(i + 1) % Points.Count])),
        _ => Points.Zip(Points.Skip(1), (a, b) => (a, b)),
    };

    internal Shape Reflected(Reflection reflection) => new(Kind, [.. Points.Select(reflection.Apply)]);

    internal Shape Mapped(Func<Vec3, Vec3> map) => new(Kind, [.. Points.Select(p => map(p).Rounded())]);

    internal bool SameAs(Shape other)
    {
        return Kind == other.Kind && Points.Count == other.Points.Count && (Matches(other.Points) || Matches(other.Points.Reverse()));

        bool Matches(IEnumerable<Vec3> points) => Points.Zip(points, (p, q) => p.IsAt(q)).All(isSame => isSame);
    }

    internal bool HasSamePointsAs(Shape other) => Points.Count == other.Points.Count && Points.All(p => other.Points.Any(p.IsAt));

    internal bool IsSymmetric(Reflection reflection) => HasSamePointsAs(Reflected(reflection));

    internal bool Crosses(MirrorPlane plane) => Points.Any(p => plane.Side(p) > 0) && Points.Any(p => plane.Side(p) < 0);

    internal bool HasPointAt(IEnumerable<Vec3> positions) => positions.Any(q => Points.Any(p => p.IsAt(q)));

    /// <param name="cuts">Points along the line where it can be cut, in order, with both ends.</param>
    /// <param name="keeps">Whether to keep the piece from the cut at an index to the next.</param>
    internal IEnumerable<Shape> PartsBetween(IReadOnlyList<Vec3> cuts, Func<int, bool> keeps)
    {
        for (int start = 0; start + 1 < cuts.Count; start++)
        {
            if (!keeps(start)) continue;
            int end = start + 1;
            while (end + 1 < cuts.Count && keeps(end)) end++;
            // Cuts that the line doesn't bend at are left out, so a straight line stays a single segment.
            IEnumerable<Vec3> bends = cuts.Skip(start + 1).Take(end - start - 1).Where(p => Points.Any(q => (p - q).Length < Tolerances.Rounding));
            yield return Line([.. bends.Prepend(cuts[start]).Append(cuts[end]).Select(p => p.Rounded())]);
            start = end;
        }
    }
}
