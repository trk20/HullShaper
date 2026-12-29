using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Deletes a selection and its mirror images, keeping the body closed. Selected edges dissolve, so their two faces
/// merge. Selected vertices leave every face that they are in, and each face keeps the rest of its outline. The holes
/// that this leaves are filled with a single face each.
/// </summary>
internal static class Deleting
{
    public static EditResult Delete(BodyMesh mesh, Selection selection)
    {
        MirrorMap mirror = MirrorMap.Of(mesh);
        var selectedFaces = new HashSet<int>(selection.Faces.Where(mesh.Faces.ContainsKey).SelectMany(mirror.FaceWithPartners));
        if (mesh.Faces.Keys.All(selectedFaces.Contains)) return EditResult.Applied(BodyMesh.Empty(mesh.Symmetry));

        List<Edge> dissolved = [.. mirror.EdgesWithPartners(selection.Edges).Distinct()];
        var deleted = new OrderedSet<int>();
        foreach (int v in selection.Vertices.Where(mesh.Vertices.ContainsKey).SelectMany(mirror.WithPartners)) deleted.Add(v);
        foreach (int v in selectedFaces.SelectMany(f => mesh.Faces[f].Loop)) deleted.Add(v);

        MeshDraft draft = mesh.ToDraft();
        Outcome<OrderedSet<int>> merged = MergeAcross(draft, dissolved);
        if (merged.IsRefused) return merged.Refusal;
        if (deleted.Count > 0)
        {
            List<Edge> lines = StraightLinesThrough(draft, deleted);
            RemoveVertices(draft, [.. deleted]);
            if (FillHoles(draft, lines) is { } refusal) return refusal;
        }
        RemoveRedundant(draft, merged.Value);
        draft.RemoveUnusedVertices();
        return Validation.Check(draft.ToMesh());
    }

    /// <returns>The vertices whose edges changed: the ends of the dissolved edges, and any vertex that a merged face has all around it.</returns>
    private static Outcome<OrderedSet<int>> MergeAcross(MeshDraft draft, List<Edge> dissolved)
    {
        Dictionary<Edge, List<int>> facesByEdge = Topology.FacesByEdge(draft);
        var groups = new DisjointSets(draft.Faces.Keys);
        var changed = new OrderedSet<int>();
        foreach (Edge e in dissolved)
        {
            if (facesByEdge.TryGetValue(e, out List<int>? sides) && sides is [var one, var other]) groups.Join(one, other);
            changed.Add(e.Low);
            changed.Add(e.High);
        }
        foreach (List<int> faces in groups.Sets().Where(g => g.Count > 1))
        {
            List<(int From, int To)> edges = [.. faces.SelectMany(f => Loops.DirectedEdges(draft.Faces[f].Loop))], outside = Topology.OpenEdges(draft, faces);
            foreach (var (from, to) in edges.Except(outside))
            {
                changed.Add(from);
                changed.Add(to);
            }
            if (outside.Select(e => e.From).Distinct().Count() < outside.Count) return Refusal.LeavesFaceTouchingItself;
            if (Loops.FromEdges(outside) is not [var outline]) return Refusal.LeavesHoleInFace;
            foreach (int face in faces) draft.RemoveFace(face);
            draft.AddFace(outline);
        }
        return changed;
    }

    /// <summary>Edges between the remaining ends of straight lines that pass through deleted vertices.</summary>
    private static List<Edge> StraightLinesThrough(IMesh mesh, OrderedSet<int> deleted)
    {
        var straightOn = new Dictionary<int, Edge>();
        foreach (int v in deleted)
            if (StraightPair(mesh, v, deleted) is { } pair) straightOn[v] = pair;
        return
        [
            .. from v in deleted
               where straightOn.ContainsKey(v)
               from start in new[] { straightOn[v].Low, straightOn[v].High }
               where !deleted.Contains(start)
               let end = FollowLine(start, v)
               where end is not null && start < end
               select new Edge(start, end.Value),
        ];

        int? FollowLine(int start, int first)
        {
            int previous = start, current = first;
            while (deleted.Contains(current))
            {
                if (!straightOn.TryGetValue(current, out Edge pair) || (pair.Low != previous && pair.High != previous)) return null; // the line bends or ends at a deleted vertex
                (previous, current) = (current, pair.Low == previous ? pair.High : pair.Low);
            }
            return current;
        }
    }

    /// <summary>Also removes the faces that this leaves without area.</summary>
    private static void RemoveVertices(MeshDraft draft, IReadOnlyCollection<int> vertices)
    {
        List<int> around = [.. draft.Faces.Where(f => f.Value.Loop.Any(vertices.Contains)).Select(f => f.Key)];
        foreach (int v in vertices)
        {
            draft.TakeOutOfFaces(v);
            draft.RemoveVertex(v);
        }
        foreach (int face in around)
            if (draft.Faces[face].Loop is var loop && (loop.Count < 3 || FacePlane.NewellNormal(draft, loop).Length < Tolerances.SmallestArea)) draft.RemoveFace(face);
    }

    private static Refusal? FillHoles(MeshDraft draft, List<Edge> lines)
    {
        List<(int From, int To)> rims = [.. Topology.OpenEdges(draft, draft.Faces.Keys).Select(e => (e.To, e.From))];
        if (Loops.FromEdges(rims) is not { } holes || holes.Any(h => h.Count < 3)) return Refusal.CantFillHole;
        foreach (List<int> hole in holes)
        {
            IEnumerable<List<int>> pieces = lines.Aggregate(new List<List<int>> { hole }, (split, line) => [.. split.SelectMany(piece => SplitAlong(piece, line))]);
            foreach (List<int> piece in pieces) draft.AddFace(piece);
        }
        return null;
    }

    private static List<List<int>> SplitAlong(List<int> loop, Edge line)
    {
        int i = loop.IndexOf(line.Low), j = loop.IndexOf(line.High);
        if (i < 0 || j < 0 || Loops.AreNeighbours(loop.Count, i, j)) return [loop];
        var (between, around) = Loops.Split(loop, i, j);
        return [between, around];
    }

    private static void RemoveRedundant(MeshDraft draft, OrderedSet<int> vertices)
    {
        while (vertices.Where(v => draft.Vertices.ContainsKey(v) && IsRedundant(draft, v)).Select(v => (int?)v).FirstOrDefault() is { } redundant)
            RemoveVertices(draft, [redundant]);
    }

    private static bool IsRedundant(IMesh mesh, int vertex)
    {
        if (Topology.Neighbours(mesh, vertex).Count != 2) return false;
        if (StraightPair(mesh, vertex, deleted: []) is not null) return true;
        return mesh.Faces.Keys.Where(f => mesh.Faces[f].Loop.Contains(vertex)).Select(f => FacePlane.Of(mesh, f)).ToList() is [var a, var b] && a.SamePlaneAs(b);
    }

    /// <summary>Two neighbours that a vertex lies straight between. Prefers neighbours that aren't deleted.</summary>
    private static Edge? StraightPair(IMesh mesh, int vertex, OrderedSet<int> deleted)
    {
        Vec3 p = mesh.Vertices[vertex];
        List<int> neighbours = Topology.Neighbours(mesh, vertex);
        return (from i in Enumerable.Range(0, neighbours.Count)
                from j in Enumerable.Range(i + 1, neighbours.Count - i - 1)
                where IsStraightBetween(neighbours[i], neighbours[j])
                orderby new[] { neighbours[i], neighbours[j] }.Count(deleted.Contains)
                select (Edge?)new Edge(neighbours[i], neighbours[j])).FirstOrDefault();

        bool IsStraightBetween(int one, int other)
        {
            Vec3 a = mesh.Vertices[one] - p, b = mesh.Vertices[other] - p;
            return a.Cross(b).Length < Tolerances.Rounding * a.Length * b.Length + Tolerances.ZeroProduct && a.Dot(b) < 0;
        }
    }
}
