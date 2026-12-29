using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

internal static class Topology
{
    public static Dictionary<Edge, List<int>> FacesByEdge(IMesh mesh)
    {
        var output = new Dictionary<Edge, List<int>>();
        foreach (var (id, face) in mesh.Faces)
            foreach (Edge e in Loops.Edges(face.Loop))
            {
                if (!output.TryGetValue(e, out List<int>? faces)) output[e] = faces = [];
                faces.Add(id);
            }
        return output;
    }

    public static Dictionary<(int From, int To), int> FaceByDirectedEdge(IMesh mesh)
    {
        var output = new Dictionary<(int From, int To), int>();
        foreach (var (id, face) in mesh.Faces)
            foreach (var e in Loops.DirectedEdges(face.Loop)) output[e] = id;
        return output;
    }

    /// <summary>The edges that none of the other faces runs along the other way.</summary>
    public static List<(int From, int To)> OpenEdges(IMesh mesh, IEnumerable<int> faces)
    {
        List<(int From, int To)> edges = [.. faces.SelectMany(f => Loops.DirectedEdges(mesh.Faces[f].Loop)).Distinct()];
        var directed = new HashSet<(int From, int To)>(edges);
        return [.. edges.Where(e => !directed.Contains((e.To, e.From)))];
    }

    /// <summary>The outline in the direction of the faces' own loops.</summary>
    public static List<int>? SingleOutline(IMesh mesh, IEnumerable<int> faces) =>
        Loops.FromEdges(OpenEdges(mesh, faces)) is [var outline] ? outline : null;

    public static List<int> Neighbours(IMesh mesh, int vertex)
    {
        var output = new OrderedSet<int>();
        foreach (Face face in mesh.Faces.Values)
        {
            int i = Loops.IndexOf(face.Loop, vertex);
            if (i < 0) continue;
            output.Add(face.Loop[(i + 1) % face.Loop.Count]);
            output.Add(face.Loop[(i + face.Loop.Count - 1) % face.Loop.Count]);
        }
        return [.. output];
    }

    public static List<int> VerticesBetween(IMesh mesh, IEnumerable<int> vertices, Vec3 from, Vec3 to) =>
    [
        .. vertices
            .Select(v => (Id: v, At: mesh.Vertices[v]))
            .Where(v => !v.At.IsAt(from) && !v.At.IsAt(to) && Geometry3.DistanceToSegment(v.At, from, to) < Tolerances.SamePoint)
            .OrderBy(v => (v.At - from).Length)
            .Select(v => v.Id),
    ];

    public static int? VertexAt(IMesh mesh, Vec3 p)
    {
        var key = MirrorMap.PositionKey(p);
        foreach (var (id, q) in mesh.Vertices)
            if (MirrorMap.PositionKey(q) == key) return id;
        return null;
    }

    public static int? FlatFaceAt(IMesh mesh, Vec3 p, Func<FacePlane, bool> accepts)
    {
        foreach (int face in mesh.Faces.Keys)
            if (FacePlane.Of(mesh, face) is { IsFlat: true } plane && plane.Contains(p) && accepts(plane)
                && Polygon2.InsideOrOn(plane.Outline(mesh, face), plane.Project(p)))
                return face;
        return null;
    }

    /// <summary>Needs a polygon that no edge of the face crosses, because it only tests a single point of the face.</summary>
    public static bool IsWithin(IMesh mesh, int face, IReadOnlyList<Vec3> polygon) =>
        FacePlane.Of(mesh, face) is { IsFlat: true } plane && polygon.All(plane.Contains)
        && Polygon2.InteriorPoint(plane.Outline(mesh, face)) is { } inside && Polygon2.InsideOrOn([.. polygon.Select(plane.Project)], inside);

    public static bool Spans(IMesh mesh, int face, MirrorPlane plane)
    {
        List<int> sides = [.. mesh.Faces[face].Loop.Select(v => plane.Side(mesh.Vertices[v]))];
        return sides.Contains(1) && sides.Contains(-1);
    }

    public static List<int> FlatAreaAround(IMesh mesh, int start)
    {
        FacePlane plane = FacePlane.Of(mesh, start);
        return plane.IsFlat ? ConnectedFaces(mesh, start, f => plane.SamePlaneAs(FacePlane.Of(mesh, f))) : [start];
    }

    public static List<int> ConnectedFaces(IMesh mesh, int start, Func<int, bool> belongs)
    {
        Dictionary<Edge, List<int>> facesByEdge = FacesByEdge(mesh);
        var found = new OrderedSet<int> { start };
        var stack = new Stack<int>([start]);
        while (stack.Count > 0)
            foreach (int face in Loops.Edges(mesh.Faces[stack.Pop()].Loop).SelectMany(e => facesByEdge[e]))
                if (!found.Contains(face) && belongs(face))
                {
                    found.Add(face);
                    stack.Push(face);
                }
        return [.. found];
    }

    public static void Weld(MeshDraft draft)
    {
        MergeCoincidentVertices(draft);
        RemoveSlivers(draft);
        draft.RemoveUnusedVertices();
    }

    private static void MergeCoincidentVertices(MeshDraft draft)
    {
        var first = new Dictionary<(long, long, long), int>();
        var replacement = new Dictionary<int, int>();
        foreach (var (id, p) in draft.Vertices)
            if (!first.TryAdd(MirrorMap.PositionKey(p), id)) replacement[id] = first[MirrorMap.PositionKey(p)];
        foreach (var (id, face) in draft.Faces.ToList())
        {
            List<int> loop = Loops.WithoutDoublingBack(Loops.WithoutConsecutiveRepeats([.. face.Loop.Select(v => replacement.TryGetValue(v, out int kept) ? kept : v)]));
            if (loop.Count >= 3 && loop.Distinct().Count() == loop.Count)
            {
                draft.SetLoop(id, loop);
                continue;
            }
            // The merge made the outline meet itself, so the parts on either side become faces of their own.
            draft.RemoveFace(id);
            foreach (List<int> part in Loops.SimpleParts(loop)) draft.AddFace(part);
        }
    }

    /// <summary>Slivers are pairs of faces with the same vertices, which have nothing left between them.</summary>
    private static void RemoveSlivers(MeshDraft draft)
    {
        var byVertexSet = new Dictionary<string, int>();
        foreach (var (id, face) in draft.Faces.ToList())
        {
            string key = MirrorMap.VertexSetKey(face.Loop);
            if (byVertexSet.TryAdd(key, id)) continue;
            draft.RemoveFace(byVertexSet[key]);
            draft.RemoveFace(id);
            byVertexSet.Remove(key);
        }
    }

    public static void InsertOnEdge(MeshDraft draft, int a, int b, int vertex)
    {
        var edge = new Edge(a, b);
        foreach (var (id, face) in draft.Faces.ToList())
        {
            int at = Loops.FirstIndex(face.Loop.Count, i => new Edge(face.Loop[i], face.Loop[(i + 1) % face.Loop.Count]).Equals(edge));
            if (at >= 0) draft.SetLoop(id, [.. face.Loop.Take(at + 1), vertex, .. face.Loop.Skip(at + 1)]);
        }
    }

    public static void InsertVerticesOnEdge(MeshDraft draft, int from, int to, IEnumerable<int> vertices)
    {
        int previous = from;
        foreach (int v in VerticesBetween(draft, vertices, draft.Vertices[from], draft.Vertices[to]))
        {
            InsertOnEdge(draft, previous, to, v);
            previous = v;
        }
    }

    /// <summary>A vertex can touch another edge of its own face when a notch reaches the far side of the face.</summary>
    public static void SplitEdgesTouchedByTheirFace(MeshDraft draft, IEnumerable<int> faces)
    {
        foreach (int face in faces.ToList())
            foreach (var (from, to) in Loops.DirectedEdges(draft.Faces[face].Loop).ToList())
                InsertVerticesOnEdge(draft, from, to, draft.Faces[face].Loop);
    }
}
