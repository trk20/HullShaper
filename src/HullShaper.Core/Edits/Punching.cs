using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Holes made by extruding a flat, convex area into the body until it comes out of the far side. The area's outline is drawn
/// again where it comes out, the faces inside both outlines are removed, and walls join the two. An area against the edge
/// of its face makes a channel open to the face beyond that edge.
/// </summary>
internal static class Punching
{
    public static EditResult? Through(BodyMesh mesh, MirrorMap mirror, IReadOnlyDictionary<int, Vec3> offsets)
    {
        IReadOnlyDictionary<int, FaceTriangulation> triangulations = Triangulation.OfAll(mesh, mirror);
        List<PushedArea> areas = AreasWithSameOffset(mesh, offsets);
        var holes = new List<Hole>();
        var reached = new HashSet<int>();
        foreach (PushedArea area in areas)
        {
            if (area.Faces.All(reached.Contains)) continue;
            if (HoleFrom(mesh, triangulations, areas, area) is not { } hole) return null; // the area doesn't reach through, so this is an ordinary extrusion
            holes.Add(hole);
            reached.UnionWith(hole.Meets);
        }
        MeshDraft draft = mesh.ToDraft();
        if (!holes.All(h => TryCut(draft, h))) return null;
        draft.RemoveUnusedVertices();
        Topology.Weld(draft);
        return Validation.Check(draft.ToMesh());
    }

    private sealed record PushedArea(List<int> Faces, Vec3 Offset);

    /// <param name="Sides">In the order of the area's outline.</param>
    /// <param name="Meets">
    /// The faces of the area that the hole comes out through if that area is extruded towards it, as its mirror image can
    /// be. The hole then serves both. Empty otherwise.
    /// </param>
    private sealed record Hole(IReadOnlyList<int> Faces, IReadOnlyList<HoleSide> Sides, IReadOnlyList<int> Meets);

    /// <summary>Side of a hole, from an edge of the area's outline to where that edge comes out on the far side.</summary>
    /// <param name="RunsAlongFace">
    /// True if the extrusion sweeps the edge across the face beyond it. Instead of getting a wall, that face loses the
    /// strip that the edge sweeps, and the hole opens out through it.
    /// </param>
    private sealed record HoleSide(int From, int To, Vec3 FarFrom, Vec3 FarTo, bool RunsAlongFace);

    private static List<PushedArea> AreasWithSameOffset(BodyMesh mesh, IReadOnlyDictionary<int, Vec3> offsets)
    {
        var areas = new List<PushedArea>();
        var seen = new HashSet<int>();
        foreach (var (start, offset) in offsets)
        {
            if (seen.Contains(start)) continue;
            List<int> faces = Topology.ConnectedFaces(mesh, start, f => offsets.TryGetValue(f, out Vec3 other) && other == offset);
            seen.UnionWith(faces);
            areas.Add(new PushedArea(faces, offset));
        }
        return areas;
    }

    private static Hole? HoleFrom(BodyMesh mesh, IReadOnlyDictionary<int, FaceTriangulation> triangulations, List<PushedArea> areas, PushedArea area)
    {
        FacePlane plane = FacePlane.Of(mesh, area.Faces[0]);
        if (!area.Faces.All(f => plane.SamePlaneAs(FacePlane.Of(mesh, f)))) return null;
        Vec3 direction = area.Offset / area.Offset.Length;
        if (plane.Normal.Dot(direction) > -Tolerances.SameDirection) return null;
        if (Topology.SingleOutline(mesh, area.Faces) is not { } outline || !Polygon2.IsConvex(plane.Outline(mesh, outline))) return null;

        var exits = new List<Exit>();
        foreach (int v in outline)
        {
            if (FirstExit(mesh, triangulations, area.Faces, new Ray(mesh.Vertices[v], direction)) is not { } exit) return null;
            exits.Add(exit);
        }
        int farFace = exits[0].Face;
        List<int> farArea = Topology.FlatAreaAround(mesh, farFace);
        if (!exits.All(e => farArea.Contains(e.Face)) || FacePlane.Of(mesh, farFace).Normal.Dot(direction) < Tolerances.SameDirection) return null;

        double reach = area.Offset.Length;
        PushedArea? met = areas.Find(a => a.Faces.Contains(farFace));
        if (met is not null)
        {
            // An area on the far side that is extruded towards this one closes the distance from its side too.
            double towards = -met.Offset.Dot(direction);
            if (!exits.All(e => met.Faces.Contains(e.Face)) || towards < Tolerances.SamePoint) return null;
            reach += towards;
        }
        if (exits.Any(e => e.Distance > reach + Tolerances.SamePoint)) return null;

        Dictionary<(int From, int To), int> faceByEdge = Topology.FaceByDirectedEdge(mesh);
        List<HoleSide> sides = [.. Loops.DirectedEdges(outline).Select((e, i) =>
            new HoleSide(e.From, e.To, exits[i].At, exits[(i + 1) % exits.Count].At, RunsAlong(faceByEdge[(e.To, e.From)])))];
        return new Hole(area.Faces, sides, met?.Faces ?? []);

        bool RunsAlong(int beyond) => FacePlane.Of(mesh, beyond) is { IsFlat: true } side && Math.Abs(side.Normal.Dot(direction)) < Tolerances.SameDirection;
    }

    private static bool TryCut(MeshDraft draft, Hole hole)
    {
        if (!TryRemoveInside(draft, [.. hole.Sides.Select(s => s.FarFrom)])) return false;
        foreach (HoleSide side in hole.Sides)
            if (side.RunsAlongFace && !TryRemoveInside(draft, [draft.Vertices[side.From], draft.Vertices[side.To], side.FarTo, side.FarFrom])) return false;
        foreach (int face in hole.Faces) draft.RemoveFace(face);
        draft.RemoveUnusedVertices();
        return hole.Sides.All(s => s.RunsAlongFace || TryAddWall(draft, s));
    }

    private static bool TryAddWall(MeshDraft draft, HoleSide side)
    {
        if (Topology.VertexAt(draft, side.FarFrom) is not { } farFrom || Topology.VertexAt(draft, side.FarTo) is not { } farTo) return false;
        // Drawing the outlines added a vertex wherever they cross an edge, and the wall takes those in too.
        draft.AddFace([side.From, side.To, .. Between(side.To, farTo), farTo, .. Between(farTo, farFrom), farFrom, .. Between(farFrom, side.From)]);
        return true;

        List<int> Between(int from, int to) => Topology.VerticesBetween(draft, draft.Vertices.Keys, draft.Vertices[from], draft.Vertices[to]);
    }

    /// <summary>Needs convex corners. Finds the flat area under their centre.</summary>
    private static bool TryRemoveInside(MeshDraft draft, IReadOnlyList<Vec3> corners)
    {
        if (Topology.FlatFaceAt(draft, Vec3.Mean(corners), accepts: _ => true) is not { } under) return false;
        if (Drawing.SplitByConvexOutline(draft, Topology.FlatAreaAround(draft, under), corners) is not null) return false;
        foreach (int face in draft.Faces.Keys.Where(f => Topology.IsWithin(draft, f, corners)).ToList()) draft.RemoveFace(face);
        return true;
    }

    /// <summary>Where a ray comes out of the body.</summary>
    private sealed record Exit(Vec3 At, double Distance, int Face);

    private static Exit? FirstExit(IMesh mesh, IReadOnlyDictionary<int, FaceTriangulation> triangulations, List<int> skipped, Ray ray)
    {
        Exit? first = null;
        foreach (var (face, triangulation) in triangulations)
        {
            if (skipped.Contains(face)) continue;
            foreach (Triangle t in triangulation.Triangles)
                if (Geometry3.HitTriangle(ray, mesh.Vertices[t.A], mesh.Vertices[t.B], mesh.Vertices[t.C], edgeTolerance: Tolerances.Rounding) is { } distance
                    && distance > Tolerances.SamePoint && distance < (first?.Distance ?? double.PositiveInfinity))
                    first = new Exit((ray.Origin + ray.Direction * distance).Rounded(), distance, face);
        }
        return first;
    }
}
