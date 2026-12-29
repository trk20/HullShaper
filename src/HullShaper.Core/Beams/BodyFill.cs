using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Works out how much of each cell a body fills, by casting rays along x.</summary>
internal static class BodyFill
{
    private const int RaysPerSide = 4;
    private const double RayShare = 1.0 / (RaysPerSide * RaysPerSide);

    // Rays are shifted a little, so that they don't run exactly through diagonal edges between snapped vertices.
    private const double ShiftY = 1.234567e-4, ShiftZ = 2.345671e-4;

    public static CellFill Of(BodyMesh mesh)
    {
        if (mesh.IsEmpty) return new CellFill(CellBox.Empty, [], mesh.Symmetry);
        var (low, high) = mesh.Bounds();
        var box = new CellBox(FirstCell(low), LastCell(high));
        var fractions = new double[box.Count];
        List<Corners>?[] columns = TrianglesByColumn(mesh, box);
        for (int y = box.Min.Y; y <= box.Max.Y; y++)
            for (int z = box.Min.Z; z <= box.Max.Z; z++)
                if (columns[ColumnAt(box, y, z)] is { } triangles)
                    foreach (var (rayY, rayZ) in RaysThrough(y, z))
                        foreach (var (from, to) in PartsInside(triangles, rayY, rayZ))
                            AddLength(fractions, box, y, z, from, to);
        return new CellFill(box, fractions, mesh.Symmetry);
    }

    private static List<Corners>?[] TrianglesByColumn(BodyMesh mesh, CellBox box)
    {
        var columns = new List<Corners>?[box.StrideAlong(Axis.X)];
        foreach (Triangle t in MeshTriangulation.Of(mesh).Faces.Values.SelectMany(f => f.Triangles))
        {
            var corners = new Corners(mesh.Vertices[t.A], mesh.Vertices[t.B], mesh.Vertices[t.C]);
            Cell first = FirstCell(Vec3.Lowest(corners.A, corners.B, corners.C)), last = LastCell(Vec3.Highest(corners.A, corners.B, corners.C));
            for (int y = Math.Max(box.Min.Y, first.Y); y <= Math.Min(box.Max.Y, last.Y); y++)
                for (int z = Math.Max(box.Min.Z, first.Z); z <= Math.Min(box.Max.Z, last.Z); z++)
                    (columns[ColumnAt(box, y, z)] ??= []).Add(corners);
        }
        return columns;
    }

    private static int ColumnAt(CellBox box, int y, int z) => box.IndexOf(new Cell(box.Min.X, y, z));

    private static IEnumerable<(double Y, double Z)> RaysThrough(int y, int z)
    {
        for (int i = 0; i < RaysPerSide; i++)
            for (int j = 0; j < RaysPerSide; j++)
                yield return (y - 0.5 + (i + 0.5) / RaysPerSide + ShiftY, z - 0.5 + (j + 0.5) / RaysPerSide + ShiftZ);
    }

    private static IEnumerable<(double From, double To)> PartsInside(List<Corners> triangles, double y, double z)
    {
        var crossings = new List<(double X, int Winding)>();
        foreach (Corners t in triangles)
            if (Crossing(t, y, z) is { } crossing) crossings.Add(crossing);
        crossings.Sort((p, q) => p.X.CompareTo(q.X));
        int winding = 0;
        for (int i = 0; i + 1 < crossings.Count; i++)
        {
            winding += crossings[i].Winding;
            if (winding != 0) yield return (crossings[i].X, crossings[i + 1].X);
        }
    }

    private static (double X, int Winding)? Crossing(Corners t, double y, double z)
    {
        Vec3 ab = t.B - t.A, ac = t.C - t.A;
        double normalX = ab.Y * ac.Z - ab.Z * ac.Y;
        if (Math.Abs(normalX) < Tolerances.ZeroProduct) return null;
        double fromAY = y - t.A.Y, fromAZ = z - t.A.Z;
        double alongAb = (fromAY * ac.Z - fromAZ * ac.Y) / normalX, alongAc = (ab.Y * fromAZ - ab.Z * fromAY) / normalX;
        if (alongAb < 0 || alongAc < 0 || alongAb + alongAc > 1) return null;
        // Normals point out of the body, so a normal along +x marks where the ray leaves.
        return (t.A.X + alongAb * ab.X + alongAc * ac.X, normalX > 0 ? -1 : 1);
    }

    private static void AddLength(double[] fractions, CellBox box, int y, int z, double from, double to)
    {
        for (int x = Math.Max(box.Min.X, FirstCell(from)); x <= Math.Min(box.Max.X, LastCell(to)); x++)
        {
            double length = Math.Min(to, x + 0.5) - Math.Max(from, x - 0.5);
            if (length > 0) fractions[box.IndexOf(new Cell(x, y, z))] += length * RayShare;
        }
    }

    private static Cell FirstCell(Vec3 low) => new(FirstCell(low.X), FirstCell(low.Y), FirstCell(low.Z));

    private static Cell LastCell(Vec3 high) => new(LastCell(high.X), LastCell(high.Y), LastCell(high.Z));

    // A shape that ends on a cell's boundary, or past it by a rounding error, isn't in that cell.
    private static int FirstCell(double low) => (int)Math.Floor(low + 0.5 + Tolerances.Rounding);

    private static int LastCell(double high) => (int)Math.Ceiling(high - 0.5 - Tolerances.Rounding);

    private readonly record struct Corners(Vec3 A, Vec3 B, Vec3 C);
}
