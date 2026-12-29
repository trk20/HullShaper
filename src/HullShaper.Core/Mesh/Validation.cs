using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Checks that every edit's result must pass before it is applied.</summary>
internal static class Validation
{
    // Bodies can overlap and touch each other, so each is checked on its own.
    public static EditResult Check(BodyMesh mesh) =>
        Bodies.Split(mesh).Select(BodyRefusal).FirstOrDefault(r => r is not null) is { } refusal ? refusal : EditResult.Applied(mesh);

    private static Refusal? BodyRefusal(BodyMesh body)
    {
        if (ClosedRefusal(body) is { } refusal) return refusal;
        MirrorMap mirror = MirrorMap.Of(body);
        if (!mirror.IsComplete(body)) return Refusal.BreaksSymmetry;
        IReadOnlyDictionary<int, FaceTriangulation> triangulations = Triangulation.OfAll(body, mirror);
        if (FoldedBack(triangulations).Any()) return Refusal.FoldsFaceBack;
        if (SharingArea(body, triangulations, facing: -1)) return Refusal.LeavesNoThickness;
        if (CrossingThemselves(body) || SharingArea(body, triangulations, facing: 1)) return Refusal.PassesThroughBody;
        return PassingThrough(body, triangulations).Any() ? Refusal.PassesThroughBody : null;
    }

    public static Refusal? ClosedRefusal(IMesh mesh)
    {
        if (mesh.Faces.Count < 4) return Refusal.CollapsesBody;
        var directed = new Dictionary<(int, int), int>();
        var vertexSets = new HashSet<string>();
        foreach (Face face in mesh.Faces.Values)
        {
            if (face.Loop.Count < 3 || face.Loop.Distinct().Count() != face.Loop.Count) return Refusal.CollapsesFace;
            if (!vertexSets.Add(MirrorMap.VertexSetKey(face.Loop))) return Refusal.CollapsesBody;
            foreach (var e in Loops.DirectedEdges(face.Loop)) directed[e] = directed.TryGetValue(e, out int count) ? count + 1 : 1;
        }
        foreach (var ((a, b), count) in directed)
            if (count != 1 || !directed.TryGetValue((b, a), out int opposite) || opposite != 1) return Refusal.OpensBody;
        return null;
    }

    public static bool FoldsBack(IMesh mesh, MirrorMap mirror) => FoldedBack(Triangulation.OfAll(mesh, mirror)).Any();

    public static List<(int, int)> Clashes(IMesh mesh, MirrorMap mirror)
    {
        IReadOnlyDictionary<int, FaceTriangulation> triangulations = Triangulation.OfAll(mesh, mirror);
        return [.. FoldedBack(triangulations), .. PassingThrough(mesh, triangulations)];
    }

    private static IEnumerable<(int, int)> FoldedBack(IReadOnlyDictionary<int, FaceTriangulation> triangulations)
    {
        var shownBy = new Dictionary<(int, int, int), int>();
        foreach (var (face, triangulation) in triangulations)
            foreach (Triangle t in triangulation.Triangles)
                // Two faces that show the same triangle have folded together into a fin without thickness.
                if (!shownBy.TryAdd(t.UnorderedKey(), face)) yield return (shownBy[t.UnorderedKey()], face);
    }

    private static bool CrossingThemselves(IMesh mesh) =>
        mesh.Faces.Keys.Any(f => FacePlane.Of(mesh, f) is { IsFlat: true } plane && Polygon2.CrossesItself(plane.Outline(mesh, f)));

    /// <param name="facing">1 for faces that face the same way, or -1 for faces that face opposite ways.</param>
    private static bool SharingArea(IMesh mesh, IReadOnlyDictionary<int, FaceTriangulation> triangulations, int facing)
    {
        List<(int Face, FacePlane Plane)> flat = [.. mesh.Faces.Keys.Select(f => (f, FacePlane.Of(mesh, f))).Where(f => f.Item2.IsFlat)];
        for (int i = 0; i < flat.Count; i++)
            for (int j = i + 1; j < flat.Count; j++)
            {
                FacePlane plane = flat[i].Plane, other = flat[j].Plane;
                if (plane.Facing(other) != facing || !plane.Contains(other.Centroid)) continue;
                foreach (Triangle s in triangulations[flat[i].Face].Triangles)
                    foreach (Triangle t in triangulations[flat[j].Face].Triangles)
                        if (TrianglesOverlap(Projected(mesh, plane, s), Projected(mesh, plane, t))) return true;
            }
        return false;
    }

    private readonly struct PlacedTriangle
    {
        public PlacedTriangle(IMesh mesh, int face, Triangle triangle)
        {
            Face = face;
            Triangle = triangle;
            Vec3 a = mesh.Vertices[triangle.A], b = mesh.Vertices[triangle.B], c = mesh.Vertices[triangle.C];
            Corners = [a, b, c];
            Low = new Vec3(Math.Min(a.X, Math.Min(b.X, c.X)), Math.Min(a.Y, Math.Min(b.Y, c.Y)), Math.Min(a.Z, Math.Min(b.Z, c.Z)));
            High = new Vec3(Math.Max(a.X, Math.Max(b.X, c.X)), Math.Max(a.Y, Math.Max(b.Y, c.Y)), Math.Max(a.Z, Math.Max(b.Z, c.Z)));
        }

        public int Face { get; }
        public Triangle Triangle { get; }
        public Vec3[] Corners { get; }
        private Vec3 Low { get; }
        private Vec3 High { get; }

        public bool SharesCornerWith(PlacedTriangle other) => other.Triangle.Contains(Triangle.A) || other.Triangle.Contains(Triangle.B) || other.Triangle.Contains(Triangle.C);

        public bool IsApartFrom(PlacedTriangle other) =>
            Low.X > other.High.X || Low.Y > other.High.Y || Low.Z > other.High.Z || other.Low.X > High.X || other.Low.Y > High.Y || other.Low.Z > High.Z;
    }

    private static IEnumerable<(int, int)> PassingThrough(IMesh mesh, IReadOnlyDictionary<int, FaceTriangulation> triangulations)
    {
        List<PlacedTriangle> triangles = [.. triangulations.SelectMany(f => f.Value.Triangles.Select(t => new PlacedTriangle(mesh, f.Key, t)))];
        for (int i = 0; i < triangles.Count; i++)
            for (int j = i + 1; j < triangles.Count; j++)
            {
                PlacedTriangle s = triangles[i], t = triangles[j];
                // Triangles that share a corner are neighbours, which meet there without passing through each other.
                if (s.Face == t.Face || s.SharesCornerWith(t) || s.IsApartFrom(t)) continue;
                if (AnEdgePierces(s.Corners, t.Corners) || AnEdgePierces(t.Corners, s.Corners)) yield return (s.Face, t.Face);
            }
    }

    internal static bool AnEdgePierces(IReadOnlyList<Vec3> edges, IReadOnlyList<Vec3> triangle)
    {
        const double Tolerance = 1e-7;
        Vec3 normal = (triangle[1] - triangle[0]).Cross(triangle[2] - triangle[0]);
        if (normal.Length < Tolerances.ZeroProduct) return false;
        normal /= normal.Length;
        for (int i = 0; i < 3; i++)
        {
            Vec3 from = edges[i], to = edges[(i + 1) % 3];
            double fromSide = normal.Dot(from - triangle[0]), toSide = normal.Dot(to - triangle[0]);
            if (!(fromSide > Tolerance && toSide < -Tolerance) && !(fromSide < -Tolerance && toSide > Tolerance)) continue;
            if (IsInside(from + (to - from) * (fromSide / (fromSide - toSide)))) return true;
        }
        return false;

        bool IsInside(Vec3 p)
        {
            for (int k = 0; k < 3; k++)
            {
                Vec3 corner = triangle[k], side = triangle[(k + 1) % 3] - corner;
                // The outline doesn't count, because an edge can touch a ridge there from outside.
                if (side.Cross(p - corner).Dot(normal) <= Tolerance * side.Length) return false;
            }
            return true;
        }
    }

    private static Vec2[] Projected(IMesh mesh, FacePlane plane, Triangle t) => [plane.Project(mesh, t.A), plane.Project(mesh, t.B), plane.Project(mesh, t.C)];

    private static bool TrianglesOverlap(Vec2[] a, Vec2[] b)
    {
        foreach (Vec2[] triangle in new[] { a, b })
            for (int i = 0; i < 3; i++)
            {
                Vec2 edge = triangle[(i + 1) % 3] - triangle[i];
                var axis = new Vec2(-edge.Y, edge.X);
                var (minA, maxA) = Extent(a, axis);
                var (minB, maxB) = Extent(b, axis);
                double tolerance = 1e-7 * axis.Length;
                // Triangles that only touch along an edge or at a corner don't overlap.
                if (maxA <= minB + tolerance || maxB <= minA + tolerance) return false;
            }
        return true;

        static (double Min, double Max) Extent(Vec2[] triangle, Vec2 axis)
        {
            double[] along = [.. triangle.Select(p => p.Dot(axis))];
            return (along.Min(), along.Max());
        }
    }
}
