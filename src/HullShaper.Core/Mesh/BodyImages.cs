using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Matches bodies to their mirror images by shape, for when bodies touch so that a position alone doesn't tell whose
/// vertex is there.
/// </summary>
internal sealed class BodyImages
{
    private readonly IMesh _mesh;
    private readonly List<HashSet<int>> _bodies;
    private readonly Dictionary<int, int> _bodyOf = [];
    private readonly Dictionary<string, List<int>> _byShape = [];

    public BodyImages(IMesh mesh)
    {
        _mesh = mesh;
        _bodies = Bodies.Of(mesh);
        for (int body = 0; body < _bodies.Count; body++)
        {
            foreach (int v in _bodies[body]) _bodyOf[v] = body;
            string shape = ShapeOf(body, p => p);
            if (!_byShape.TryGetValue(shape, out List<int>? alike)) _byShape[shape] = alike = [];
            alike.Add(body);
        }
    }

    /// <summary>Picks the vertex that belongs to the mirror image of a vertex's body, out of the vertices at its reflected position.</summary>
    public int? Partner(int vertex, MirrorPlane plane, IEnumerable<int> atReflection)
    {
        // Of several bodies that coincide exactly, the first matches the first of their images, and so on.
        int body = _bodyOf[vertex], rank = _byShape[ShapeOf(body, p => p)].IndexOf(body);
        if (!_byShape.TryGetValue(ShapeOf(body, plane.Reflect), out List<int>? images) || rank >= images.Count) return null;
        foreach (int v in atReflection)
            if (_bodyOf[v] == images[rank]) return v;
        return null;
    }

    private string ShapeOf(int body, Func<Vec3, Vec3> placed) =>
        string.Join(" ", _bodies[body].Select(v => MirrorMap.PositionKey(placed(_mesh.Vertices[v]))).OrderBy(k => k));
}
