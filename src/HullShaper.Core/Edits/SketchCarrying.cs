using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

internal enum UnheldSketches
{
    Drop,

    /// <summary>Resolve them into edges before the edit is applied again.</summary>
    Resolve,

    /// <summary>
    /// Trim those that the edit leaves in place to the faces that are still under them, and resolve the rest. This
    /// suits an edit that cuts back the faces that it doesn't move.
    /// </summary>
    TrimOrResolve,
}

/// <summary>Takes sketches along when an edit changes the faces that they are on.</summary>
internal static class SketchCarrying
{
    /// <summary>Maps a sketch on a face from where it is before an edit to where it is after. Null leaves it where it is.</summary>
    public delegate Func<Vec3, Vec3>? Follow(IMesh before, IMesh after, int face);

    public static readonly Follow StayPut = (_, _, _) => null;

    /// <summary>
    /// The affine map that takes the face's vertices to where they are after the edit. A face that bends or stretches
    /// unevenly has none.
    /// </summary>
    public static Func<Vec3, Vec3>? FollowVertices(IMesh before, IMesh after, int face)
    {
        IReadOnlyList<int> loop = before.Faces[face].Loop;
        FacePlane plane = FacePlane.Of(before, face);
        if (!after.Faces.ContainsKey(face) || !loop.All(after.Vertices.ContainsKey) || !plane.IsFlat) return null;
        // The three vertices that span the largest triangle give the most accurate map.
        if (LargestTriangle(plane.Outline(before, face)) is not var (i, j, k)) return null;
        Vec2 corner = plane.Project(before, loop[i]), first = plane.Project(before, loop[j]) - corner, second = plane.Project(before, loop[k]) - corner;
        Vec3 cornerAfter = after.Vertices[loop[i]], firstAfter = after.Vertices[loop[j]] - cornerAfter, secondAfter = after.Vertices[loop[k]] - cornerAfter;
        double determinant = first.Cross(second);
        return loop.All(v => Map(before.Vertices[v]).IsAt(after.Vertices[v])) ? Map : null;

        Vec3 Map(Vec3 p)
        {
            Vec2 fromCorner = plane.Project(p) - corner;
            return cornerAfter + firstAfter * (fromCorner.Cross(second) / determinant) + secondAfter * (first.Cross(fromCorner) / determinant);
        }
    }

    private static (int, int, int)? LargestTriangle(List<Vec2> points)
    {
        (int, int, int)? largest = null;
        double largestArea = Tolerances.SmallestArea;
        for (int i = 0; i < points.Count; i++)
            for (int j = i + 1; j < points.Count; j++)
                for (int k = j + 1; k < points.Count; k++)
                {
                    double area = Math.Abs(Polygon2.SignedArea([points[i], points[j], points[k]]));
                    if (area <= largestArea) continue;
                    largest = (i, j, k);
                    largestArea = area;
                }
        return largest;
    }

    /// <summary>
    /// Apply an edit to the mesh without its sketches, then put each sketch back where <paramref name="follow"/> takes it, on
    /// whichever flat face holds it.
    /// </summary>
    public static EditResult Across(BodyMesh mesh, Func<BodyMesh, EditResult> edit, Follow follow, UnheldSketches unheld)
    {
        List<(int Face, Shape Shape)> sketched = [.. mesh.Faces.SelectMany(f => f.Value.Sketch.Select(s => (f.Key, s)))];
        if (sketched.Count == 0) return edit(mesh);
        MeshDraft withoutSketches = mesh.ToDraft();
        Sketches.Detach(withoutSketches);
        BodyMesh bare = withoutSketches.ToMesh();
        EditResult result = edit(bare);
        if (!result.IsApplied) return result;
        if (ReferenceEquals(result.Mesh, bare)) return EditResult.Applied(mesh);

        MeshDraft after = result.Mesh.ToDraft();
        var toResolve = new List<int>();
        foreach (var (face, shape) in sketched)
        {
            if (Carried(mesh, after, face, shape, follow) is not var (carried, moved)) toResolve.Add(face);
            else if (Sketches.TryPut(after, after.Faces.Keys.OrderBy(f => f != face), carried)) continue;
            else if (!moved && unheld == UnheldSketches.TrimOrResolve) Sketches.Attach(after, [.. Trimmed(mesh, after, face, shape)]);
            else toResolve.Add(face);
        }
        if (toResolve.Count == 0 || unheld == UnheldSketches.Drop) return EditResult.Applied(after.ToMesh(), result.Reached);
        MeshDraft resolved = mesh.ToDraft();
        if (Sketches.Resolve(resolved, toResolve) is { } refusal) return refusal;
        return Across(resolved.ToMesh(), edit, follow, UnheldSketches.Drop);
    }

    private static (Shape Shape, bool Moved)? Carried(IMesh before, IMesh after, int face, Shape shape, Follow follow)
    {
        if (Sketches.FacesUnder(before, face, shape) is not { } under) return null;
        List<Func<Vec3, Vec3>?> maps = [.. under.Select(f => follow(before, after, f))];
        if (maps.All(m => m is null)) return (shape, false);
        List<Shape> moved = [.. maps.OfType<Func<Vec3, Vec3>>().Select(shape.Mapped)];
         // A sketch across faces that move differently can't follow them all.
        return moved.Count == maps.Count && moved.All(moved[0].SameAs) ? (moved[0], true) : null;
    }

    private static IEnumerable<Shape> Trimmed(IMesh before, IMesh after, int face, Shape shape)
    {
        FacePlane plane = FacePlane.Of(before, face);
        List<List<Vec2>> outlines = [.. after.Faces.Keys.Where(f => plane.SamePlaneAs(FacePlane.Of(after, f))).Select(f => plane.Outline(after, f))];
        List<Vec2> points = [.. shape.Points.Select(plane.Project)];
        if (shape.Kind == ShapeKind.Point) return IsOnFaces(points[0]) ? [shape] : [];
        List<Vec2> cut = Polygon2.CutAtCrossings(points, outlines);
        return shape.PartsBetween([.. cut.Select(plane.Lift)], i => IsOnFaces(Vec2.Midpoint(cut[i], cut[i + 1])));

        bool IsOnFaces(Vec2 q) => outlines.Any(o => Polygon2.InsideOrOn(o, q));
    }
}
