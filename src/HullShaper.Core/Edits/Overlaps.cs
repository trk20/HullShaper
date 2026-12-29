using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Faces that a move stretches over the faces beside them in the same plane, such as a deck section with a notch that
/// is pushed back past the line to the next section.
/// </summary>
internal static class Overlaps
{
    /// <summary>
    /// Cut the faces that overlap back to the outline that they share, so that a notch in a face goes on into the faces
    /// behind it.
    /// </summary>
    /// <param name="before">Gives each area's plane, because a face that is stretched over others can end up inside out.</param>
    public static void CutBack(BodyMesh before, MeshDraft moved)
    {
        foreach (var (plane, faces) in ChangedAreas(before, moved).ToList())
        {
            foreach (List<int> overlapping in OverlappingGroups(moved, plane, faces)) CutBackToOutline(moved, plane, overlapping);
            SplitWhereTouching(moved, faces.Where(moved.Faces.ContainsKey));
        }
    }

    private static IEnumerable<(FacePlane Plane, List<int> Faces)> ChangedAreas(IMesh before, IMesh moved)
    {
        var seen = new HashSet<int>();
        foreach (int face in before.Faces.Keys)
        {
            if (seen.Contains(face) || FacePlane.Of(before, face) is not { IsFlat: true, Area: > Tolerances.SmallestArea } plane || !IsChanged(face)) continue;
            List<int> area = Topology.FlatAreaAround(before, face);
            seen.UnionWith(area);
            List<int> staying = [.. area.Where(f => moved.Faces.TryGetValue(f, out Face? now) && now.Loop.All(v => plane.Contains(moved.Vertices[v])))];
            if (staying.Count > 0) yield return (plane, staying);
        }

        bool IsChanged(int face) => moved.Faces.TryGetValue(face, out Face? now) && !Corners(moved, now).SequenceEqual(Corners(before, before.Faces[face]));

        static IEnumerable<Vec3> Corners(IMesh mesh, Face face) => face.Loop.Select(v => mesh.Vertices[v]);
    }

    private static List<List<int>> OverlappingGroups(IMesh mesh, FacePlane plane, List<int> faces)
    {
        Dictionary<int, List<Vec2>> outlines = faces.ToDictionary(f => f, f => plane.Outline(mesh, f));
        var groups = new DisjointSets(faces);
        for (int i = 0; i < faces.Count; i++)
            for (int j = i + 1; j < faces.Count; j++)
                if (GoesInside(outlines[faces[i]], outlines[faces[j]]) || GoesInside(outlines[faces[j]], outlines[faces[i]])) groups.Join(faces[i], faces[j]);
        return [.. groups.Sets().Where(g => g.Count > 1)];
    }

    private static bool GoesInside(List<Vec2> outline, List<Vec2> other)
    {
        List<Vec2> cut = Polygon2.CutAtCrossings([.. outline, outline[0]], [other]);
        return cut.Zip(cut.Skip(1), Vec2.Midpoint).Any(middle => Polygon2.InsideOrOn(other, middle) && !Polygon2.OnOutline(other, middle));
    }

    private static void CutBackToOutline(MeshDraft draft, FacePlane plane, List<int> faces)
    {
        if (Topology.SingleOutline(draft, faces) is not { } outline) return;
        List<Vec2> projected = plane.Outline(draft, outline);
        List<(int From, int To)> edges = [.. faces.SelectMany(f => Loops.DirectedEdges(draft.Faces[f].Loop))];
        List<Shape> between = [.. edges.Where(e => e.From < e.To && edges.Contains((e.To, e.From))).Select(e => Shape.Line([draft.Vertices[e.From], draft.Vertices[e.To]]))];
        if (Polygon2.CrossesItself(projected) || Polygon2.SignedArea(projected) <= 0 || AnyCross(plane, between)) return;

        foreach (int face in faces) draft.RemoveFace(face);
        List<int> parts = SplitWhereTouching(draft, [draft.AddFace(outline)]);
        // The body is sound without the lines, so if they can't be put back it is left without them.
        _ = SketchSplitting.SplitAlongShapes(draft, MirrorMap.Of(draft), parts, between);
        draft.RemoveUnusedVertices();
    }

    private static bool AnyCross(FacePlane plane, List<Shape> lines)
    {
        List<(Vec2 A, Vec2 B)> projected = [.. lines.Select(l => (plane.Project(l.Points[0]), plane.Project(l.Points[1])))];
        return projected.Where((p, i) => projected.Skip(i + 1).Any(q => Polygon2.ProperCross(p.A, p.B, q.A, q.B))).Any();
    }

    /// <returns>The faces that are left of them.</returns>
    private static List<int> SplitWhereTouching(MeshDraft draft, IEnumerable<int> faces)
    {
        List<int> split = [.. faces];
        HashSet<int> others = [.. draft.Faces.Keys.Except(split)];
        Topology.SplitEdgesTouchedByTheirFace(draft, split);
        Topology.Weld(draft);
        return [.. draft.Faces.Keys.Where(f => !others.Contains(f))];
    }
}
