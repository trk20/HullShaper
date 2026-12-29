using System.Globalization;
using Shouldly;

namespace HullShaper.Core.Tests;

internal static class Meshes
{
    public static readonly Vec3 Up = new(0, 1, 0), Down = -Up, Starboard = new(1, 0, 0), Port = -Starboard, Forward = new(0, 0, 1), Aft = -Forward;

    public static readonly Symmetry Centreline = Symmetry.Of(new MirrorPlane(Axis.X, 0));

    /// <summary>Box 4 wide, 4 high and 5 long, symmetric about x = 0.</summary>
    public static BodyMesh Box(Symmetry? symmetry = null) => Box(new Vec3(-2, 0, 0), new Vec3(2, 4, 5), symmetry);

    public static BodyMesh Box(Vec3 min, Vec3 max, Symmetry? symmetry = null) => Applied(BodyMesh.Box(symmetry ?? Centreline, min, max));

    public static BodyMesh Applied(EditResult result)
    {
        result.Refusal.ShouldBeNull();
        return result.Mesh!;
    }

    public static Vec3 Mirrored(Vec3 p) => p.With(Axis.X, -p.X);

    public static int VertexAt(BodyMesh mesh, Vec3 p) => mesh.Vertices.Single(v => (v.Value - p).Length < 1e-9).Key;

    public static Edge EdgeBetween(BodyMesh mesh, Vec3 a, Vec3 b) => new(VertexAt(mesh, a), VertexAt(mesh, b));

    public static Vec3 Normal(BodyMesh mesh, int face) => FacePlane.Of(mesh, face).Normal;

    public static IEnumerable<Vec3> Corners(BodyMesh mesh, int face) => mesh.Faces[face].Loop.Select(v => mesh.Vertices[v]);

    public static IEnumerable<int> FacesFacing(BodyMesh mesh, Vec3 outward) => mesh.Faces.Keys.Where(f => Normal(mesh, f).Dot(outward) > 0.999);

    public static int Facing(BodyMesh mesh, Vec3 outward) => FacesFacing(mesh, outward).Single();

    public static int Facing(BodyMesh mesh, Vec3 outward, Func<Vec3, bool> holdsAtEachCorner) =>
        FacesFacing(mesh, outward).Single(f => Corners(mesh, f).All(holdsAtEachCorner));

    public static int FaceWithCorners(BodyMesh mesh, params Vec3[] corners) =>
        mesh.Faces.Keys.Single(f => mesh.Faces[f].Loop.Count == corners.Length && corners.All(c => Corners(mesh, f).Any(p => (p - c).Length < 1e-9)));

    /// <summary>Corners of the rectangle that lies along the axes between two opposite corners.</summary>
    public static Vec3[] RectangleCorners(Vec3 corner, Vec3 opposite)
    {
        Axis across = Axes.All.Single(a => corner[a] == opposite[a]);
        Axis[] sides = [.. Axes.All.Where(a => a != across)];
        return [corner, corner.With(sides[0], opposite[sides[0]]), opposite, corner.With(sides[1], opposite[sides[1]])];
    }

    /// <summary>The mesh with a rectangle drawn on a face, and the face inside the rectangle.</summary>
    public static (BodyMesh Drawn, int Rectangle) WithRectangle(BodyMesh mesh, int face, Vec3 corner, Vec3 opposite)
    {
        Vec3[] corners = RectangleCorners(corner, opposite);
        BodyMesh drawn = Applied(mesh.Draw(face, Shape.Rectangle(corners[0], corners[1], corners[2], corners[3])));
        return (drawn, FaceWithCorners(drawn, corners));
    }

    /// <summary>Area of the triangles that face up, so areas that overlap count twice.</summary>
    public static double DeckArea(BodyMesh mesh) => MeshTriangulation.Of(mesh).Faces.Values.SelectMany(f => f.Triangles)
        .Select(t => (mesh.Vertices[t.B] - mesh.Vertices[t.A]).Cross(mesh.Vertices[t.C] - mesh.Vertices[t.A]) / 2)
        .Sum(n => Math.Max(0, n.Y));

    public static Vec3 Size(BodyMesh mesh)
    {
        var (min, max) = mesh.Bounds();
        return max - min;
    }

    /// <summary>
    /// The surface without ids: each face with its vertex positions, starting from the smallest so that the same loop
    /// has the same text, sorted so two meshes with the same surface are equal.
    /// </summary>
    public static string[] Surface(BodyMesh mesh) =>
    [
        .. mesh.Faces.Keys.Select(f =>
        {
            string[] corners = [.. Corners(mesh, f).Select(Position)];
            int start = Array.IndexOf(corners, corners.Order(StringComparer.Ordinal).First());
            return string.Join(" ", corners.Skip(start).Concat(corners.Take(start)));
        }).Order(StringComparer.Ordinal),
    ];

    /// <summary>Loading a mesh file validates it, so a round trip checks the whole mesh.</summary>
    public static void ShouldBeSound(BodyMesh mesh) => Surface(Applied(MeshFile.Read(MeshFile.Write(mesh)))).ShouldBe(Surface(mesh));

    private static string Position(Vec3 p) => string.Create(CultureInfo.InvariantCulture, $"({p.X:0.####},{p.Y:0.####},{p.Z:0.####})");
}
