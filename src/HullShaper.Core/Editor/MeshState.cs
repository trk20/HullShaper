using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Mesh and the data that the editor derives from it. Built once for each mesh.</summary>
internal sealed class MeshState
{
    private readonly ILookup<int, int> _facesByVertex;

    public MeshState(BodyMesh mesh)
    {
        Mesh = mesh;
        Mirror = MirrorMap.Of(mesh);
        Triangulation = MeshTriangulation.Of(mesh);
        Bodies = [.. Core.Bodies.Of(mesh)];
        Edges = [.. mesh.Faces.Values.SelectMany(f => Loops.Edges(f.Loop))];
        Sketches = [.. mesh.Faces.Values.SelectMany(f => f.Sketch)];
        Picker = new BodyPicker(mesh, Triangulation, Edges, Sketches);
        _facesByVertex = mesh.Faces.SelectMany(f => f.Value.Loop, (f, vertex) => (Face: f.Key, Vertex: vertex)).ToLookup(at => at.Vertex, at => at.Face);
    }

    public BodyMesh Mesh { get; }
    public MirrorMap Mirror { get; }
    public MeshTriangulation Triangulation { get; }
    public BodyPicker Picker { get; }

    /// <summary>The vertices of each separate body.</summary>
    public IReadOnlyList<HashSet<int>> Bodies { get; }

    public HashSet<Edge> Edges { get; }
    public IReadOnlyList<Shape> Sketches { get; }

    public HashSet<int> BodyOfFace(int face) => Bodies.First(b => b.Contains(Mesh.Faces[face].Loop[0]));

    public IEnumerable<int> FacesAround(int vertex) => _facesByVertex[vertex];

    public IEnumerable<int> FacesWithSketchAt(params Vec3[] positions) =>
        Mesh.Faces.Where(f => f.Value.Sketch.Any(s => s.HasPointAt(positions))).Select(f => f.Key);
}
