using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <param name="Vertex">The vertex that the point is attached to.</param>
internal readonly record struct DrawPoint(Vec3 At, int? Vertex = null);

/// <summary>Face that drawing started on, with the flat area that it is part of.</summary>
internal sealed class DrawTarget
{
    private const double CornerRadius = 12, PointRadius = 10, LineRadius = 8;

    private readonly List<(Vec3 At, int Vertex)> _corners;
    private readonly List<(Vec3 At, DrawPoint Point)> _sketchPoints, _middles;
    private readonly List<(Vec3 A, Vec3 B, (Vec3 A, Vec3 B) Line)> _lines;

    public DrawTarget(MeshState state, int face)
    {
        State = state;
        Face = face;
        Area = Topology.FlatAreaAround(state.Mesh, face);
        Plane = FacePlane.Of(state.Mesh, face);
        SelfPlanes =
        [
            .. state.Mirror.Reflections
                .Where(r => r.OnlyPlane is not null && state.Mirror.TryGetFacePartner(r, face, out int image) && Area.Contains(image))
                .Select(r => state.Mesh.Symmetry.Planes[r.OnlyPlane!.Value]),
        ];
        IReadOnlyDictionary<int, Vec3> vertices = state.Mesh.Vertices;
        List<Face> faces = [.. Area.Select(f => state.Mesh.Faces[f])];
        List<Shape> sketches = [.. faces.SelectMany(f => f.Sketch)];
        _corners = [.. faces.SelectMany(f => f.Loop).Distinct().Select(v => (vertices[v], v))];
        _sketchPoints = [.. sketches.SelectMany(s => s.Points).Select(p => (p, new DrawPoint(p)))];
        List<(Vec3 A, Vec3 B)> lines =
        [
            .. faces.SelectMany(f => Loops.Edges(f.Loop)).Distinct().Select(e => (vertices[e.Low], vertices[e.High])),
            .. sketches.SelectMany(s => s.Segments),
        ];
        _lines = [.. lines.Select(line => (line.A, line.B, line))];
        _middles = [.. lines.Select(line => Geometry3.Lerp(line.A, line.B, 0.5)).Select(p => (p, new DrawPoint(p)))];
    }

    public MeshState State { get; }
    public int Face { get; }

    public IReadOnlyList<int> Area { get; }

    public FacePlane Plane { get; }

    /// <summary>The mirror planes that map the flat area onto itself.</summary>
    public IReadOnlyList<MirrorPlane> SelfPlanes { get; }

    public bool IsBent => !Plane.IsFlat;

    public DrawPoint? CornerAt(IView view, ScreenPoint pointer) => NearCorner(view, pointer, CornerRadius);

    /// <summary>Prefers a vertex, sketched point, midpoint or line near the pointer, in that order. Elsewhere the point is on the grid.</summary>
    public DrawPoint PointAt(IView view, ScreenPoint pointer, Vec3 onPlane, SnapStep snapping) =>
        NearCorner(view, pointer, PointRadius)
        ?? NearestPoint(view, pointer, _sketchPoints)
        ?? NearestPoint(view, pointer, _middles)
        ?? AlongLine(view, pointer, snapping)
        ?? new DrawPoint(OnGrid(onPlane, snapping));

    private DrawPoint? NearCorner(IView view, ScreenPoint pointer, double radius) =>
        State.Picker.NearestPoint(view, pointer, radius, _corners) is var (vertex, at) ? new DrawPoint(at, vertex) : null;

    private DrawPoint? NearestPoint(IView view, ScreenPoint pointer, IEnumerable<(Vec3 At, DrawPoint Point)> points) =>
        State.Picker.NearestPoint(view, pointer, PointRadius, points)?.Item;

    private DrawPoint? AlongLine(IView view, ScreenPoint pointer, SnapStep snapping) =>
        State.Picker.NearestLine(view, pointer, LineRadius, _lines) is var ((a, b), along) ? new DrawPoint(OnGridAlong(a, b, along, snapping)) : null;

    private Vec3 OnGrid(Vec3 p, SnapStep snapping)
    {
        if (snapping == SnapStep.Off) return p;
        Vec2 q = Plane.Project(p);
        return Plane.Lift(new Vec2(snapping.ToGrid(q.X, Plane.HorizontalAxis, State.Mesh.Symmetry), snapping.ToGrid(q.Y, Plane.VerticalAxis, State.Mesh.Symmetry)));
    }

    /// <summary>Point on the line that is on the grid along the axis that the line runs along most.</summary>
    private Vec3 OnGridAlong(Vec3 a, Vec3 b, double along, SnapStep snapping)
    {
        if (snapping == SnapStep.Off) return Geometry3.Lerp(a, b, along);
        Vec3 line = b - a;
        Axis longest = Axes.All.OrderByDescending(axis => Math.Abs(line[axis])).First();
        double snapped = snapping.ToGrid(a[longest] + line[longest] * along, longest, State.Mesh.Symmetry);
        return Geometry3.Lerp(a, b, Math.Clamp((snapped - a[longest]) / line[longest], 0, 1));
    }
}
