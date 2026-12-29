using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Extrudes faces and their mirror images by moving copies of them, with side walls that join each copy to the original
/// outline.
/// </summary>
internal static class Extruding
{
    /// <param name="offset">Takes no vertex across a mirror plane.</param>
    public static EditResult Extrude(BodyMesh mesh, IEnumerable<int> faces, Vec3 offset)
    {
        List<ExtrudedArea> areas = AreasOf(mesh, [.. faces.Where(mesh.Faces.ContainsKey).Distinct()], offset);
        return SketchCarrying.Across(
            mesh,
            edited => ExtrudeAreas(edited, areas, offset),
            (before, _, face) => areas.FirstOrDefault(a => a.Covers(before, face)) is { } area ? p => p + area.Offset : null,
            UnheldSketches.TrimOrResolve);
    }

    public static IReadOnlyDictionary<int, Vec3> Targets(BodyMesh mesh, IEnumerable<int> faces, Vec3 offset) =>
        Moving.Targets(mesh, faces.Where(mesh.Faces.ContainsKey).SelectMany(f => mesh.Faces[f].Loop), offset);

    /// <param name="Offset">Reflected for the mirror images of a selected face.</param>
    private sealed record ExtrudedArea(int Face, FacePlane Plane, IReadOnlyList<Vec3> Corners, Vec3 Offset, bool IsSelected)
    {
        public static ExtrudedArea Of(IMesh mesh, int face, Vec3 offset, bool isSelected) =>
            new(face, FacePlane.Of(mesh, face), [.. mesh.Faces[face].Loop.Select(v => mesh.Vertices[v])], offset, isSelected);

        // Resolving a sketch across the face's outline splits the face, so the faces that take its place are found by the area that it covered.
        public bool Covers(IMesh mesh, int face) =>
            face == Face || (Plane.SamePlaneAs(FacePlane.Of(mesh, face)) && Topology.IsWithin(mesh, face, Corners));
    }

    private static List<ExtrudedArea> AreasOf(BodyMesh mesh, List<int> faces, Vec3 offset)
    {
        MirrorMap mirror = MirrorMap.Of(mesh);
        var areas = new List<ExtrudedArea>();
        var seen = new HashSet<int>();
        foreach (int face in faces)
        {
            if (seen.Add(face)) areas.Add(ExtrudedArea.Of(mesh, face, offset, isSelected: true));
            foreach (Reflection r in mirror.Reflections)
                if (mirror.TryGetFacePartner(r, face, out int image) && seen.Add(image))
                    areas.Add(ExtrudedArea.Of(mesh, image, r.Apply(offset) - r.Apply(Vec3.Zero), isSelected: false));
        }
        return areas;
    }

    private static EditResult ExtrudeAreas(BodyMesh mesh, List<ExtrudedArea> areas, Vec3 offset)
    {
        var offsets = new Dictionary<int, Vec3>();
        var selected = new List<int>();
        foreach (ExtrudedArea area in areas)
            foreach (int face in mesh.Faces.Keys.Where(f => !offsets.ContainsKey(f) && area.Covers(mesh, f)))
            {
                offsets[face] = area.Offset;
                if (area.IsSelected) selected.Add(face);
            }

        MirrorMap mirror = MirrorMap.Of(mesh);
        if (Punching.Through(mesh, mirror, offsets) is { } punched) return punched;
        MeshDraft draft = mesh.ToDraft();
        List<(int From, int To)> outline = Topology.OpenEdges(draft, offsets.Keys);
        Dictionary<int, int> copies = CopyAndJoin(draft, offsets, outline);
        BodyMesh joined = draft.ToMesh();
        DrivenVertices driven = DrivenVertices.Of(joined, mirror.WithCopies(joined, copies), selected.SelectMany(f => joined.Faces[f].Loop));
        return Moving.UntilContact(joined, driven.Targets(p => p + offset), [.. outline.SelectMany(e => new[] { e.From, e.To }).Distinct()]);
    }

    /// <summary>The copies stay where the originals are, so the walls have no height yet.</summary>
    /// <returns>Vertex -> copy.</returns>
    private static Dictionary<int, int> CopyAndJoin(MeshDraft draft, Dictionary<int, Vec3> offsets, List<(int From, int To)> outline)
    {
        Dictionary<(int From, int To), int> faceByEdge = Topology.FaceByDirectedEdge(draft);
        List<(int From, int To, int? Notched)> sides = [.. outline.Select(e => (e.From, e.To, NotchedFace(draft, faceByEdge, e, offsets[faceByEdge[e]])))];

        var copies = new Dictionary<int, int>();
        foreach (int v in offsets.Keys.SelectMany(f => draft.Faces[f].Loop).Distinct().ToList()) copies[v] = draft.AddVertex(draft.Vertices[v]);
        foreach (int face in offsets.Keys) draft.SetLoop(face, [.. draft.Faces[face].Loop.Select(v => copies[v])]);
        foreach (var (from, to, notched) in sides)
            if (notched is null) draft.AddFace([from, to, copies[to], copies[from]]);
        foreach (var (from, to, notched) in sides)
        {
            if (notched is not { } face) continue;
            IReadOnlyList<int> loop = draft.Faces[face].Loop;
            int after = Loops.IndexOf(loop, to) + 1;
            draft.SetLoop(face, [.. loop.Take(after), copies[to], copies[from], .. loop.Skip(after)]);
        }
        // A face that borders consecutive edges of the outline takes in the copy of their shared corner twice, on either side of the corner.
        foreach (int face in sides.Select(s => s.Notched).OfType<int>().Distinct()) draft.SetLoop(face, Loops.WithoutDoublingBack(draft.Faces[face].Loop));
        draft.RemoveUnusedVertices();
        return copies;
    }

    /// <summary>
    /// The face beyond an edge of the outline if a wall there would lie back to back with it, as when extruding into the body
    /// beside a face in the wall's plane. That face takes in the wall's outline instead, which notches it.
    /// </summary>
    private static int? NotchedFace(IMesh mesh, Dictionary<(int From, int To), int> faceByEdge, (int From, int To) edge, Vec3 offset)
    {
        if (!faceByEdge.TryGetValue((edge.To, edge.From), out int beyond) || FacePlane.Of(mesh, beyond) is not { IsFlat: true } plane) return null;
        Vec3 wallNormal = (mesh.Vertices[edge.To] - mesh.Vertices[edge.From]).Cross(offset);
        return Math.Abs(plane.Normal.Dot(offset)) < Tolerances.Rounding * offset.Length && plane.Normal.Dot(wallNormal) < 0 ? beyond : null;
    }
}
