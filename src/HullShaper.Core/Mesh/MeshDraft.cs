using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Mutable copy of a mesh that an edit works on. It can be open or lopsided until the edit is finished.</summary>
internal sealed class MeshDraft(Symmetry symmetry, SortedDictionary<int, Vec3> vertices, SortedDictionary<int, Face> faces, int nextId) : IMesh
{
    private int _nextId = nextId;

    public Symmetry Symmetry => symmetry;
    public IReadOnlyDictionary<int, Vec3> Vertices => vertices;
    public IReadOnlyDictionary<int, Face> Faces => faces;

    public BodyMesh ToMesh() => new(symmetry, new SortedDictionary<int, Vec3>(vertices), new SortedDictionary<int, Face>(faces), _nextId);

    public int AddVertex(Vec3 p)
    {
        int id = _nextId++;
        vertices[id] = p.Rounded();
        return id;
    }

    public void MoveVertex(int id, Vec3 to) => vertices[id] = to;

    public void RemoveVertex(int id) => vertices.Remove(id);

    public int AddFace(IReadOnlyList<int> loop)
    {
        int id = _nextId++;
        faces[id] = new Face(loop);
        return id;
    }

    public void RemoveFace(int id) => faces.Remove(id);

    public void SetLoop(int face, IReadOnlyList<int> loop) => faces[face] = faces[face] with { Loop = loop };

    public void SetFold(int face, Fold fold) => faces[face] = faces[face] with { Fold = fold };

    public void SetSketch(int face, IReadOnlyList<Shape> sketch) => faces[face] = faces[face] with { Sketch = sketch };

    /// <summary>Loops can be left with fewer than three vertices.</summary>
    public void TakeOutOfFaces(int vertex)
    {
        foreach (var (id, face) in faces.ToList())
            if (face.Loop.Contains(vertex)) SetLoop(id, [.. face.Loop.Where(v => v != vertex)]);
    }

    public void RemoveUnusedVertices()
    {
        var used = new HashSet<int>(faces.Values.SelectMany(f => f.Loop));
        foreach (int id in vertices.Keys.Where(id => !used.Contains(id)).ToList()) vertices.Remove(id);
    }
}
