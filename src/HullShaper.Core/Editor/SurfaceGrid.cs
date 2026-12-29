using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Straight piece of a block boundary's outline on a body's surface.</summary>
/// <param name="Normal">Unit normal of the surface there, pointing out of the body.</param>
/// <param name="ToNext">Offset along the surface to the next block boundary.</param>
public readonly record struct GridLine(Vec3 A, Vec3 B, Vec3 Normal, Vec3 ToNext, bool IsMajor)
{
    /// <summary>Pixels to the next line of the same kind, major or minor. Zero on surfaces that face away from the camera.</summary>
    public double SpacingPixels(IView view)
    {
        Vec3 middle = (A + B) / 2, toCamera = view.CameraPosition - middle;
        if (toCamera.Dot(Normal) <= 0) return 0;
        Vec3 across = (B - A).Cross(toCamera);
        if (across.Length == 0) return 0;
        double metres = Math.Abs(ToNext.Dot(across)) / across.Length * (IsMajor ? SurfaceGrid.MajorEvery : 1);
        return metres / view.PixelSize(middle);
    }
}

/// <summary>Lines where block boundaries cross the surface of a body.</summary>
public static class SurfaceGrid
{
    internal const int MajorEvery = 5;

    // Lines are split into pieces about this long, so that the spacing on the screen can be worked out along them.
    private const double PieceLength = 5;

    public static IReadOnlyList<GridLine> Of(BodyMesh mesh, MeshTriangulation triangulation)
    {
        var lines = new List<GridLine>();
        foreach (Triangle t in triangulation.Faces.Values.SelectMany(f => f.Triangles))
        {
            Vec3[] corners = [mesh.Vertices[t.A], mesh.Vertices[t.B], mesh.Vertices[t.C]];
            Vec3 normal = (corners[1] - corners[0]).Cross(corners[2] - corners[0]);
            if (normal.Length == 0) continue;
            normal /= normal.Length;
            foreach (Axis axis in Axes.All) AddCrossings(lines, corners, normal, axis, mesh.Symmetry);
        }
        return lines;
    }

    private static void AddCrossings(List<GridLine> lines, Vec3[] corners, Vec3 normal, Axis axis, Symmetry symmetry)
    {
        Vec3 uphill = Geometry3.Unit(axis) - normal * normal[axis];
        if (uphill.Length < 1e-6) return;
        Vec3 toNext = uphill / uphill.Dot(uphill);
        double lowest = corners.Min(p => p[axis]), highest = corners.Max(p => p[axis]);
        // A boundary along an edge between two triangles belongs to the triangle above it, so it is drawn once.
        for (double boundary = Math.Ceiling(lowest - 0.5) + 0.5; boundary < highest; boundary++)
        {
            Vec3[] ends = [.. Crossings(corners, axis, boundary)];
            Vec3 along = ends[1] - ends[0];
            bool isMajor = IsMajor(boundary, axis, symmetry);
            int pieces = (int)Math.Ceiling(along.Length / PieceLength);
            for (int i = 0; i < pieces; i++)
                lines.Add(new GridLine(ends[0] + along * ((double)i / pieces), ends[0] + along * ((i + 1.0) / pieces), normal, toNext, isMajor));
        }
    }

    private static IEnumerable<Vec3> Crossings(Vec3[] corners, Axis axis, double boundary)
    {
        for (int i = 0; i < 3; i++)
        {
            Vec3 a = corners[i], b = corners[(i + 1) % 3];
            if (a[axis] > boundary == b[axis] > boundary) continue;
            yield return Geometry3.Lerp(a, b, (boundary - a[axis]) / (b[axis] - a[axis])).With(axis, boundary);
        }
    }

    private static bool IsMajor(double boundary, Axis axis, Symmetry symmetry)
    {
        // Counted from the mirror plane, so that the major boundaries are symmetric about it.
        double centre = symmetry.Planes.Where(p => p.Axis == axis).Select(p => p.Offset).DefaultIfEmpty(-0.5).First();
        double distance = Math.Abs(boundary - centre);
        // A plane through the middle of blocks has boundaries 0.5 m, 1.5 m, 2.5 m and so on from it.
        double firstMajor = distance % 1 == 0 ? 0 : MajorEvery / 2.0;
        return (distance - firstMajor) % MajorEvery == 0;
    }
}
