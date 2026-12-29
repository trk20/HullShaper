using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

internal static class Moving
{
    public static EditResult Move(BodyMesh mesh, IEnumerable<int> vertices, Vec3 offset) =>
        UntilContact(mesh, Targets(mesh, vertices, offset), extrudedOutline: []);

    /// <summary>Where a move takes the vertices and their mirror images if nothing is in the way.</summary>
    public static IReadOnlyDictionary<int, Vec3> Targets(BodyMesh mesh, IEnumerable<int> vertices, Vec3 offset) =>
        DrivenVertices.Of(mesh, vertices).Targets(p => p + offset);

    public static EditResult Transform(BodyMesh mesh, IEnumerable<int> vertices, AffineTransform transform)
    {
        DrivenVertices driven = DrivenVertices.Of(mesh, vertices);
        if (driven.AnyCrossesMirrorPlane(transform.Apply)) return Refusal.CrossesMirror;
        MeshDraft draft = Placed(mesh, driven.Targets(transform.Apply));
        Topology.Weld(draft);
        return Tidied(mesh, draft);
    }

    /// <summary>Move the vertices to their targets, or as far as the first surface in the way, and join the body there.</summary>
    /// <param name="extrudedOutline">The original vertices of an extrusion's outline, to remove where they end up in the middle of a straight edge.</param>
    public static EditResult UntilContact(BodyMesh mesh, IReadOnlyDictionary<int, Vec3> targets, IReadOnlyCollection<int> extrudedOutline)
    {
        if (Contact.First(mesh, targets) is not { } contact)
        {
            MeshDraft moved = Placed(mesh, targets);
            RemoveStraightThrough(moved, extrudedOutline);
            Topology.Weld(moved);
            return Tidied(mesh, moved);
        }
        if (contact.Targets is not { } stopped) return Refusal.PassesThroughBody;
        EditResult joined = Joined(Joining.CutOut);
        return joined.IsApplied || mesh.Symmetry.Planes.Count == 0 ? joined : Joined(Joining.CutOutInHalves);

        EditResult Joined(Func<MeshDraft, IReadOnlyList<SharedArea>, Refusal?> cutOut)
        {
            MeshDraft moved = Placed(mesh, stopped);
            RemoveStraightThrough(moved, extrudedOutline);
            Topology.SplitEdgesTouchedByTheirFace(moved, moved.Faces.Keys);
            Topology.Weld(moved);
            if (cutOut(moved, contact.SharedAreas) is { } refusal) return refusal;
            EditResult result = Tidied(mesh, moved);
            return result.Mesh is { } tidied ? EditResult.Applied(tidied, Math.Min(1, contact.Reached)) : result;
        }
    }

    /// <summary>
    /// Adds the vertices that resolving sketches made on edges and flat faces whose corners all move, so that a face keeps
    /// its shape when it moves with a sketch on it.
    /// </summary>
    public static List<int> WithVerticesAddedBetween(BodyMesh original, BodyMesh edited, IReadOnlyCollection<int> moved)
    {
        var isMoved = new HashSet<int>(moved);
        return [.. moved, .. edited.Vertices.Where(v => !original.Vertices.ContainsKey(v.Key) && (IsOnMovedEdge(v.Value) || IsOnMovedFace(v.Value))).Select(v => v.Key)];

        bool IsOnMovedEdge(Vec3 p) => original.Faces.Values
            .SelectMany(f => Loops.Edges(f.Loop))
            .Any(e => isMoved.Contains(e.Low) && isMoved.Contains(e.High)
                && Geometry3.DistanceToSegment(p, original.Vertices[e.Low], original.Vertices[e.High]) < Tolerances.SamePoint);

        bool IsOnMovedFace(Vec3 p) => original.Faces
            .Where(f => f.Value.Loop.All(isMoved.Contains))
            .Any(f => FacePlane.Of(original, f.Key) is { IsFlat: true } plane && plane.Contains(p) && Polygon2.InsideOrOn(plane.Outline(original, f.Key), plane.Project(p)));
    }

    private static MeshDraft Placed(BodyMesh mesh, IReadOnlyDictionary<int, Vec3> positions)
    {
        MeshDraft draft = mesh.ToDraft();
        foreach (var (vertex, position) in positions) draft.MoveVertex(vertex, position);
        return draft;
    }

    private static EditResult Tidied(BodyMesh before, MeshDraft moved)
    {
        Overlaps.CutBack(before, moved);
        if (Validation.ClosedRefusal(moved) is { } refusal) return refusal;
        Folding.FoldNewlyBentQuads(before, moved);
        Folding.RefoldClashes(moved);
        EditResult result = Validation.Check(moved.ToMesh());
        return result.Mesh is { } after && Bodies.AnyTurnsInsideOut(before, after) ? Refusal.TurnsInsideOut : result;
    }

    private static void RemoveStraightThrough(MeshDraft draft, IEnumerable<int> vertices)
    {
        foreach (int v in vertices)
        {
            if (!draft.Vertices.TryGetValue(v, out Vec3 p) || Topology.Neighbours(draft, v) is not [int previous, int next]) continue;
            // The two edges can run straight on through the vertex or double back on themselves.
            Vec3 toPrevious = draft.Vertices[previous] - p, toNext = draft.Vertices[next] - p;
            if (toPrevious.Cross(toNext).Length <= Tolerances.Rounding * toPrevious.Length * toNext.Length) draft.TakeOutOfFaces(v);
        }
        draft.RemoveUnusedVertices();
    }
}
