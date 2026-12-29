using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Finds the visible parts of bodies under the pointer.</summary>
internal sealed class BodyPicker
{
    private const double PointRadius = 9, LineRadius = 6;

    private readonly BodyMesh _mesh;
    private readonly List<(Vec3 A, Vec3 B, Vec3 C, int Face)> _triangles;
    private readonly List<(Vec3 At, Pick Pick)> _points;
    private readonly List<(Vec3 A, Vec3 B, Pick Pick)> _lines;

    public BodyPicker(BodyMesh mesh, MeshTriangulation triangulation, IReadOnlyCollection<Edge> edges, IReadOnlyCollection<Shape> sketches)
    {
        _mesh = mesh;
        _triangles = [.. triangulation.Faces.SelectMany(f => f.Value.Triangles, (f, t) => (mesh.Vertices[t.A], mesh.Vertices[t.B], mesh.Vertices[t.C], f.Key))];
        // Sketches come first, so they win ties with the vertices and edges that they lie on.
        _points =
        [
            .. sketches.SelectMany(s => s.Points).Select(p => (p, (Pick)new SketchPointPick(p))),
            .. mesh.Vertices.Select(v => (v.Value, (Pick)new VertexPick(v.Key))),
        ];
        _lines =
        [
            .. sketches.SelectMany(s => s.Segments).Select(s => (s.A, s.B, (Pick)new SketchLinePick(s.A, s.B))),
            .. edges.Select(e => (mesh.Vertices[e.Low], mesh.Vertices[e.High], (Pick)new EdgePick(e))),
            .. triangulation.Faces.SelectMany(f => f.Value.Folds, (f, fold) => (mesh.Vertices[fold.Low], mesh.Vertices[fold.High], (Pick)new FoldPick(fold, f.Key))),
        ];
    }

    public Pick? PickAt(IView view, ScreenPoint pointer)
    {
        // Points come before lines, and lines before faces, so that small parts can be hit.
        if (NearestPoint(view, pointer, PointRadius, _points) is var (point, _)) return point;
        if (NearestLine(view, pointer, LineRadius, _lines) is var (line, _)) return line;
        return FaceUnder(view, pointer) is var (face, _) ? new FacePick(face) : null;
    }

    /// <summary>Includes hidden parts.</summary>
    public IReadOnlyList<Pick> PicksIn(IView view, SelectionBox box)
    {
        List<Pick> points = [.. _points.Where(p => view.ToScreen(p.At) is { } s && box.Contains(s)).Select(p => p.Pick)];
        var vertices = new HashSet<int>(points.OfType<VertexPick>().Select(v => v.Vertex));
        return
        [
            .. points,
            .. _mesh.Faces.Where(f => box.Crossing ? f.Value.Loop.Any(vertices.Contains) : f.Value.Loop.All(vertices.Contains)).Select(f => new FacePick(f.Key)),
        ];
    }

    public (T Item, Vec3 At)? NearestPoint<T>(IView view, ScreenPoint pointer, double radius, IEnumerable<(Vec3 At, T Item)> points)
    {
        (T, Vec3)? best = null;
        double bestDistance = radius;
        foreach (var (at, item) in points)
        {
            if (view.ToScreen(at) is not { } onScreen) continue;
            double distance = onScreen.DistanceTo(pointer);
            if (distance >= bestDistance || !IsVisible(view, at)) continue;
            best = (item, at);
            bestDistance = distance;
        }
        return best;
    }

    /// <returns>The line, and how far along it (0 to 1) its nearest point to the pointer is.</returns>
    public (T Item, double Along)? NearestLine<T>(IView view, ScreenPoint pointer, double radius, IEnumerable<(Vec3 A, Vec3 B, T Item)> lines)
    {
        (T, double)? best = null;
        double bestDistance = radius;
        foreach (var (a, b, item) in lines)
        {
            if (view.ToScreen(a) is not { } from || view.ToScreen(b) is not { } to) continue;
            var (along, distance) = pointer.ToSegment(from, to);
            if (distance >= bestDistance || !IsVisible(view, Geometry3.Lerp(a, b, along))) continue;
            best = (item, along);
            bestDistance = distance;
        }
        return best;
    }

    public (int Face, Vec3 Point)? FaceUnder(IView view, ScreenPoint pointer)
    {
        foreach (var hit in FacesUnder(view, pointer)) return hit;
        return null;
    }

    /// <summary>Nearest first.</summary>
    public IEnumerable<(int Face, Vec3 Point)> FacesUnder(IView view, ScreenPoint pointer)
    {
        Ray ray = view.RayThrough(pointer);
        var hits = new List<(int Face, double Distance)>();
        foreach (var (a, b, c, face) in _triangles)
            if (Geometry3.HitTriangle(ray, a, b, c) is { } distance) hits.Add((face, distance));
        return hits.OrderBy(h => h.Distance).Select(h => (h.Face, ray.At(h.Distance)));
    }

    private bool IsVisible(IView view, Vec3 p)
    {
        Vec3 toCamera = view.CameraPosition - p;
        double distance = toCamera.Length;
        if (distance == 0) return true;
        Vec3 direction = toCamera / distance;
        // Starting a little off the surface keeps the faces that the point is on from hiding it.
        double clearance = view.PixelSize(p) * 2;
        var ray = new Ray(p + direction * clearance, direction);
        foreach (var (a, b, c, _) in _triangles)
            if (Geometry3.HitTriangle(ray, a, b, c) is { } hit && hit < distance - clearance)
                return false;
        return true;
    }
}
