using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Shape that the points placed so far make, with the result of drawing it.</summary>
internal sealed class DrawnShape
{
    private DrawnShape(IReadOnlyList<Vec3> points, bool isClosed, EditResult? result)
    {
        Points = points;
        IsClosed = isClosed;
        Result = result;
    }

    public IReadOnlyList<Vec3> Points { get; }
    public bool IsClosed { get; }

    /// <summary>Null while the shape needs another point.</summary>
    public EditResult? Result { get; }

    public IEnumerable<(Vec3 A, Vec3 B)> Segments =>
        IsClosed ? Points.Select((p, i) => (p, Points[(i + 1) % Points.Count])) : Points.Zip(Points.Skip(1), (a, b) => (a, b));

    /// <param name="previous">The shape that was shown before. It is returned again if nothing has changed, so that the edit isn't applied again.</param>
    public static DrawnShape Of(DrawTarget target, EditorTool tool, IReadOnlyList<DrawPoint> placed, DrawnShape? previous)
    {
        BodyMesh mesh = target.State.Mesh;
        List<Vec3> points = [.. placed.Select(p => p.At)];
        if (tool == EditorTool.Point)
            return placed[0].Vertex is null ? Applied(points, () => mesh.Sketch(target.Face, Shape.Point(points[0]))) : Refused(Refusal.AlreadyVertex);
        if (points.Count < 2) return new DrawnShape(points, isClosed: false, result: null);
        if (target.IsBent) return Chord(placed[0].Vertex!.Value, placed[1].Vertex!.Value);
        if (tool == EditorTool.Line)
        {
            // A line on one side of a mirror plane keeps its own shape, and its reflection is drawn beside it.
            IReadOnlyList<Vec3> line = SymmetricLine(points[0], points[1], target.SelfPlanes) ?? points;
            return Applied(line, () => mesh.Sketch(target.Face, Shape.Line(line)));
        }
        Vec3[] corners = SymmetricRectangle(points[0], points[1], target);
        return Applied(corners, () => mesh.Draw(target.Face, Shape.Rectangle(corners[0], corners[1], corners[2], corners[3])), isClosed: true);

        DrawnShape Chord(int a, int b) =>
            a == b || Loops.AreAdjacent(mesh.Faces[target.Face].Loop, a, b)
                ? Refused(Refusal.AlreadyEdge)
                : Applied(points, () => mesh.MakeEdges([new Chord(new Edge(a, b), target.Face)]));

        DrawnShape Refused(Refusal refusal) => new(points, isClosed: false, refusal);

        DrawnShape Applied(IReadOnlyList<Vec3> shape, Func<EditResult> apply, bool isClosed = false) =>
            previous is { Result: not null } && previous.IsClosed == isClosed && previous.Points.SequenceEqual(shape) ? previous : new(shape, isClosed, apply());
    }

    /// <summary>
    /// Makes a line symmetric about the first plane that maps its area onto itself. Lines that start or end on the plane
    /// gain their mirror half, making a V. Lines that cross the plane are made to cross it straight.
    /// </summary>
    private static IReadOnlyList<Vec3>? SymmetricLine(Vec3 a, Vec3 b, IReadOnlyList<MirrorPlane> selfPlanes)
    {
        if (selfPlanes.Count == 0) return [a, b];
        MirrorPlane plane = selfPlanes[0];
        return (plane.Side(a), plane.Side(b)) switch
        {
            (0, 0) => [a, b],
            (0, _) => [plane.Reflect(b), a, b],
            (_, 0) => [a, b, plane.Reflect(a)],
            var (sideOfA, sideOfB) when sideOfA != sideOfB => [a, plane.Reflect(a)],
            _ => null, // on one side of the plane
        };
    }

    /// <summary>
    /// Rectangle between two corners. If it touches or crosses a plane that maps its area onto itself, it is widened to be
    /// centred on the plane. On one side of the plane it keeps its own shape, and its reflection is drawn beside it.
    /// </summary>
    private static Vec3[] SymmetricRectangle(Vec3 from, Vec3 to, DrawTarget target)
    {
        foreach (MirrorPlane plane in target.SelfPlanes)
        {
            if (plane.HasOnOneSide(from, to)) continue;
            double half = Math.Max(Math.Abs(plane.SignedDistance(from)), Math.Abs(plane.SignedDistance(to)));
            from = from.With(plane.Axis, plane.Offset - half);
            to = to.With(plane.Axis, plane.Offset + half);
        }
        FacePlane face = target.Plane;
        Vec2 a = face.Project(from), b = face.Project(to);
        return [face.Lift(a), face.Lift(new Vec2(a.X, b.Y)), face.Lift(b), face.Lift(new Vec2(b.X, a.Y))];
    }
}
