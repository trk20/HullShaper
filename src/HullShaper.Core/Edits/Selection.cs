using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Selected vertices, edges, faces and sketches. Edits that use vertices take a face or an edge to mean its vertices.
/// Sketches are selected by a position on them: a sketched point, or an end of a sketched line.
/// </summary>
public sealed class Selection(IEnumerable<int>? vertices = null, IEnumerable<Edge>? edges = null, IEnumerable<int>? faces = null, IEnumerable<Vec3>? sketches = null)
{
    public IReadOnlyList<int> Vertices { get; } = [.. vertices ?? []];
    public IReadOnlyList<Edge> Edges { get; } = [.. edges ?? []];
    public IReadOnlyList<int> Faces { get; } = [.. faces ?? []];
    public IReadOnlyList<Vec3> Sketches { get; } = [.. sketches ?? []];

    public IEnumerable<int> AllVertices(BodyMesh mesh) =>
        Vertices
            .Concat(Edges.SelectMany(e => new[] { e.Low, e.High }))
            .Concat(Faces.Where(mesh.Faces.ContainsKey).SelectMany(f => mesh.Faces[f].Loop))
            .Distinct();
}
