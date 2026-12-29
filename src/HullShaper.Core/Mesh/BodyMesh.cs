using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Closed polygon mesh of all of a vehicle's bodies. Vertices and faces share an id counter. Meshes are immutable: every
/// edit returns a new mesh, so undo can keep earlier meshes as they are.
/// </summary>
public sealed partial class BodyMesh : IMesh
{
    private readonly SortedDictionary<int, Vec3> _vertices;
    private readonly SortedDictionary<int, Face> _faces;

    /// <param name="vertices">Not copied, so nothing may change it afterwards.</param>
    /// <param name="faces">Not copied, so nothing may change it afterwards.</param>
    internal BodyMesh(Symmetry symmetry, SortedDictionary<int, Vec3> vertices, SortedDictionary<int, Face> faces, int nextId)
    {
        Symmetry = symmetry;
        _vertices = vertices;
        _faces = faces;
        NextId = nextId;
    }

    public Symmetry Symmetry { get; }
    public IReadOnlyDictionary<int, Vec3> Vertices => _vertices;
    public IReadOnlyDictionary<int, Face> Faces => _faces;
    internal int NextId { get; }

    public static BodyMesh Empty(Symmetry symmetry) => new(symmetry, [], [], 1);

    public bool IsEmpty => _faces.Count == 0;

    public static EditResult Box(Symmetry symmetry, Vec3 min, Vec3 max)
    {
        MeshDraft draft = Empty(symmetry).ToDraft();
        AddBox(draft, min, max);
        return Validation.Check(draft.ToMesh());
    }

    /// <summary>Add a cube centred on a block, and its mirror images.</summary>
    /// <param name="blocks">Blocks along each side. An odd number, so that a block is at the centre.</param>
    /// <returns>The mesh, and the faces of the cube without those of its mirror images.</returns>
    public (BodyMesh Mesh, IReadOnlyList<int> Faces) WithCube(Vec3 centre, int blocks)
    {
        var half = new Vec3(blocks / 2.0, blocks / 2.0, blocks / 2.0);
        foreach (MirrorPlane plane in Symmetry.Planes)
        {
            // A cube that would touch or cross the plane is centred on it, and is a block wider if the plane lies between blocks.
            if (Math.Abs(plane.SignedDistance(centre)) > half[plane.Axis]) continue;
            centre = plane.Project(centre);
            if (plane.Offset % 1 != 0) half = half.With(plane.Axis, (blocks + 1) / 2.0);
        }
        MeshDraft draft = ToDraft();
        List<int> faces = AddBox(draft, centre - half, centre + half);
        foreach (Vec3 image in Symmetry.Reflections.Select(r => r.Apply(centre)).Where(c => c != centre).Distinct()) AddBox(draft, image - half, image + half);
        return (draft.ToMesh(), faces);
    }

    private static List<int> AddBox(MeshDraft draft, Vec3 min, Vec3 max)
    {
        // Corner i is at the maximum along x, y and z where bits 0, 1 and 2 of i are set.
        int[] corners = [.. Enumerable.Range(0, 8).Select(i => draft.AddVertex(new Vec3((i & 1) != 0 ? max.X : min.X, (i & 2) != 0 ? max.Y : min.Y, (i & 4) != 0 ? max.Z : min.Z)))];
        (int[] Corners, Vec3 Outward)[] sides =
        [
            ([0, 2, 6, 4], new Vec3(-1, 0, 0)), ([1, 3, 7, 5], new Vec3(1, 0, 0)),
            ([0, 1, 5, 4], new Vec3(0, -1, 0)), ([2, 3, 7, 6], new Vec3(0, 1, 0)),
            ([0, 1, 3, 2], new Vec3(0, 0, -1)), ([4, 5, 7, 6], new Vec3(0, 0, 1)),
        ];
        var faces = new List<int>();
        foreach (var (side, outward) in sides)
        {
            List<int> loop = [.. side.Select(i => corners[i])];
            if (FacePlane.NewellNormal(draft, loop).Dot(outward) < 0) loop.Reverse();
            faces.Add(draft.AddFace(loop));
        }
        return faces;
    }

    /// <summary>The same bodies with other mirror planes. Refused unless they are symmetric about them.</summary>
    public EditResult WithSymmetry(Symmetry symmetry)
    {
        if (Symmetry.Equals(symmetry)) return EditResult.Applied(this);
        MeshDraft draft = new BodyMesh(symmetry, _vertices, _faces, NextId).ToDraft();
        Sketches.AddReflections(draft);
        return Validation.Check(draft.ToMesh());
    }

    /// <summary>Keeps the ids of the bodies' vertices and faces.</summary>
    internal BodyMesh OnlyBodies(ICollection<int> vertices) => new(
        Symmetry,
        new SortedDictionary<int, Vec3>(_vertices.Where(v => vertices.Contains(v.Key)).ToDictionary(v => v.Key, v => v.Value)),
        new SortedDictionary<int, Face>(_faces.Where(f => vertices.Contains(f.Value.Loop[0])).ToDictionary(f => f.Key, f => f.Value)),
        NextId);

    internal BodyMesh WithIdsFrom(int nextId) => new(Symmetry, _vertices, _faces, nextId);

    internal MeshDraft ToDraft() => new(Symmetry, new SortedDictionary<int, Vec3>(_vertices), new SortedDictionary<int, Face>(_faces), NextId);

    public int? VertexAt(Vec3 p) => Topology.VertexAt(this, p);

    public double Volume() => VolumeWithin(_faces.Keys);

    /// <summary>Negative if the faces face inwards.</summary>
    internal double VolumeWithin(IEnumerable<int> faces)
    {
        IReadOnlyDictionary<int, FaceTriangulation> triangulations = MeshTriangulation.Of(this).Faces;
        double sum = 0;
        foreach (int face in faces)
            foreach (Triangle t in triangulations[face].Triangles)
                sum += _vertices[t.A].Dot(_vertices[t.B].Cross(_vertices[t.C]));
        return sum / 6;
    }

    public (Vec3 Min, Vec3 Max) Bounds()
    {
        var min = new Vec3(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
        Vec3 max = -min;
        foreach (Vec3 p in _vertices.Values)
        {
            min = Vec3.Lower(min, p);
            max = Vec3.Higher(max, p);
        }
        return (min, max);
    }
}
