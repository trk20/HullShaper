using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Mirror partners of a mesh's vertices and faces under each of its reflections.</summary>
internal sealed class MirrorMap
{
    private readonly Symmetry _symmetry;
    private readonly Dictionary<int, int>[] _vertexPartners;
    private readonly Dictionary<int, int>[] _facePartners;

    private MirrorMap(Symmetry symmetry, Dictionary<int, int>[] vertexPartners, Dictionary<int, int>[] facePartners)
    {
        _symmetry = symmetry;
        _vertexPartners = vertexPartners;
        _facePartners = facePartners;
    }

    public IReadOnlyList<Reflection> Reflections => _symmetry.Reflections;

    public static MirrorMap Of(IMesh mesh) => WithFaces(mesh, VertexPartnersByPosition(mesh));

    /// <summary>
    /// Map that also covers vertex copies (original -> copy) that still sit on their originals, which positions can't
    /// tell apart. A copy's partner is the copy of its original's partner.
    /// </summary>
    public MirrorMap WithCopies(IMesh mesh, IReadOnlyDictionary<int, int> copies)
    {
        var vertexPartners = _vertexPartners.Select(p => new Dictionary<int, int>(p)).ToArray();
        for (int r = 0; r < vertexPartners.Length; r++)
            foreach (var (original, copy) in copies)
                if (_vertexPartners[r].TryGetValue(original, out int partner))
                {
                    if (partner == original) vertexPartners[r][copy] = copy;
                    else if (copies.TryGetValue(partner, out int partnerCopy)) vertexPartners[r][copy] = partnerCopy;
                }
        return WithFaces(mesh, vertexPartners);
    }

    public bool TryGetPartner(Reflection reflection, int vertex, out int partner) =>
        _vertexPartners[reflection.Mask - 1].TryGetValue(vertex, out partner);

    public bool TryGetPartner(Reflection reflection, Edge edge, out Edge partner)
    {
        partner = default;
        if (!TryGetPartner(reflection, edge.Low, out int a) || !TryGetPartner(reflection, edge.High, out int b)) return false;
        partner = new Edge(a, b);
        return true;
    }

    public bool TryGetFacePartner(Reflection reflection, int face, out int partner) =>
        _facePartners[reflection.Mask - 1].TryGetValue(face, out partner);

    public IEnumerable<int> WithPartners(int vertex) =>
        Reflections.Select(r => TryGetPartner(r, vertex, out int partner) ? partner : vertex).Prepend(vertex).Distinct();

    public IEnumerable<int> FaceWithPartners(int face) =>
        Reflections.Select(r => TryGetFacePartner(r, face, out int partner) ? partner : face).Prepend(face).Distinct();

    public IEnumerable<Edge> EdgesWithPartners(IEnumerable<Edge> edges)
    {
        foreach (Edge e in edges)
        {
            yield return e;
            foreach (Reflection r in Reflections)
                if (TryGetPartner(r, e.Low, out int a) && TryGetPartner(r, e.High, out int b)) yield return new Edge(a, b);
        }
    }

    /// <summary>The face in a mirror group whose fold choice the others copy.</summary>
    public int FoldOwner(int face) => FaceWithPartners(face).Min();

    public bool IsComplete(IMesh mesh) =>
        _vertexPartners.All(p => p.Count == mesh.Vertices.Count) && _facePartners.All(p => p.Count == mesh.Faces.Count);

    private static Dictionary<int, int>[] VertexPartnersByPosition(IMesh mesh)
    {
        Symmetry symmetry = mesh.Symmetry;
        ILookup<(long, long, long), int> byPosition = mesh.Vertices.ToLookup(v => PositionKey(v.Value), v => v.Key);
        var images = new Lazy<BodyImages>(() => new BodyImages(mesh));
        var single = new Dictionary<int, int>[symmetry.Planes.Count];
        for (int i = 0; i < single.Length; i++)
        {
            single[i] = [];
            foreach (var (id, p) in mesh.Vertices)
            {
                if (symmetry.IsOnPlane(i, p)) single[i][id] = id;
                else if (PartnerAt(id, symmetry.Planes[i]) is { } partner) single[i][id] = partner;
            }
        }
        var partners = new Dictionary<int, int>[symmetry.Reflections.Count];
        foreach (Reflection r in symmetry.Reflections)
        {
            var map = partners[r.Mask - 1] = [];
            foreach (int id in mesh.Vertices.Keys)
            {
                int current = id;
                bool found = true;
                for (int i = 0; i < single.Length && found; i++)
                    if (r.Includes(i)) found = single[i].TryGetValue(current, out current);
                if (found) map[id] = current;
            }
        }
        return partners;

        int? PartnerAt(int vertex, MirrorPlane plane) => byPosition[PositionKey(plane.Reflect(mesh.Vertices[vertex]))].ToList() switch
        {
            [] => null,
            [var only] => only,
            var several => images.Value.Partner(vertex, plane, several),
        };
    }

    private static MirrorMap WithFaces(IMesh mesh, Dictionary<int, int>[] vertexPartners)
    {
        var byVertexSet = new Dictionary<string, int>();
        foreach (var (id, face) in mesh.Faces) byVertexSet[VertexSetKey(face.Loop)] = id;
        var facePartners = new Dictionary<int, int>[vertexPartners.Length];
        for (int r = 0; r < vertexPartners.Length; r++)
        {
            facePartners[r] = [];
            foreach (var (id, face) in mesh.Faces)
            {
                List<int> images = [.. face.Loop.Where(vertexPartners[r].ContainsKey).Select(v => vertexPartners[r][v])];
                if (images.Count == face.Loop.Count && byVertexSet.TryGetValue(VertexSetKey(images), out int partnerFace))
                    facePartners[r][id] = partnerFace;
            }
        }
        return new MirrorMap(mesh.Symmetry, vertexPartners, facePartners);
    }

    /// <summary>Position to the nearest 0.1 mm, so that a reflected position finds its partner despite rounding.</summary>
    internal static (long, long, long) PositionKey(Vec3 p) => (Key(p.X), Key(p.Y), Key(p.Z));

    // Coordinates are stored to 1e-9 m. The edges between keys lie halfway between two such values, so no stored
    // coordinate is close enough to an edge for a tiny error in its reflection to change its key.
    private static long Key(double v) => (long)Math.Floor((v - 0.5e-9) * 1e4 + 0.5);

    internal static string VertexSetKey(IEnumerable<int> vertices) => string.Join(",", vertices.OrderBy(v => v));
}
