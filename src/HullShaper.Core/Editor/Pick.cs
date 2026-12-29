using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Part of a body that the player can point at and select.</summary>
public abstract record Pick
{
    /// <summary>Vertices that move when the part is moved.</summary>
    internal virtual IEnumerable<int> Vertices(BodyMesh mesh) => [];

    /// <summary>Positions of the sketched points, or ends of sketched lines, that the part is.</summary>
    internal virtual IEnumerable<Vec3> Sketches => [];

    /// <summary>Faces that the part is, touches or lies on.</summary>
    internal abstract IEnumerable<int> Faces(MeshState state);

    internal abstract bool ExistsIn(MeshState state);

    internal abstract Pick? Reflected(Reflection reflection, MirrorMap mirror);

    /// <summary>What the part becomes on a mesh where its sketches are resolved.</summary>
    internal virtual IEnumerable<Pick> ResolvedOn(BodyMesh mesh) => [this];
}

public sealed record VertexPick(int Vertex) : Pick
{
    internal override IEnumerable<int> Vertices(BodyMesh mesh) => [Vertex];

    internal override IEnumerable<int> Faces(MeshState state) => state.FacesAround(Vertex);

    internal override bool ExistsIn(MeshState state) => state.Mesh.Vertices.ContainsKey(Vertex);

    internal override Pick? Reflected(Reflection reflection, MirrorMap mirror) =>
        mirror.TryGetPartner(reflection, Vertex, out int image) ? new VertexPick(image) : null;
}

public sealed record EdgePick(Edge Edge) : Pick
{
    internal override IEnumerable<int> Vertices(BodyMesh mesh) => [Edge.Low, Edge.High];

    internal override IEnumerable<int> Faces(MeshState state) => state.FacesAround(Edge.Low).Concat(state.FacesAround(Edge.High));

    internal override bool ExistsIn(MeshState state) => state.Edges.Contains(Edge);

    internal override Pick? Reflected(Reflection reflection, MirrorMap mirror) =>
        mirror.TryGetPartner(reflection, Edge, out Edge image) ? new EdgePick(image) : null;
}

public sealed record FoldPick(Edge Edge, int Face) : Pick
{
    internal override IEnumerable<int> Vertices(BodyMesh mesh) => [Edge.Low, Edge.High];

    internal override IEnumerable<int> Faces(MeshState state) => [Face];

    internal override bool ExistsIn(MeshState state) => state.Triangulation.Faces.TryGetValue(Face, out FaceTriangulation? face) && face.Folds.Contains(Edge);

    internal override Pick? Reflected(Reflection reflection, MirrorMap mirror) =>
        mirror.TryGetPartner(reflection, Edge, out Edge image) && mirror.TryGetFacePartner(reflection, Face, out int face) ? new FoldPick(image, face) : null;
}

public sealed record FacePick(int Face) : Pick
{
    internal override IEnumerable<int> Vertices(BodyMesh mesh) => mesh.Faces.TryGetValue(Face, out Face? face) ? face.Loop : [];

    internal override IEnumerable<int> Faces(MeshState state) => [Face];

    internal override bool ExistsIn(MeshState state) => state.Mesh.Faces.ContainsKey(Face);

    internal override Pick? Reflected(Reflection reflection, MirrorMap mirror) =>
        mirror.TryGetFacePartner(reflection, Face, out int image) ? new FacePick(image) : null;
}

/// <summary>Sketched point, or an end of a sketched line.</summary>
public sealed record SketchPointPick(Vec3 At) : Pick
{
    internal override IEnumerable<Vec3> Sketches => [At];

    internal override IEnumerable<int> Faces(MeshState state) => state.FacesWithSketchAt(At);

    internal override bool ExistsIn(MeshState state) => state.Sketches.Any(s => s.HasPointAt([At]));

    internal override Pick Reflected(Reflection reflection, MirrorMap mirror) => new SketchPointPick(reflection.Apply(At));

    internal override IEnumerable<Pick> ResolvedOn(BodyMesh mesh) => mesh.VertexAt(At) is { } vertex ? [new VertexPick(vertex)] : [];
}

/// <summary>Segment of a sketched line.</summary>
public sealed record SketchLinePick(Vec3 A, Vec3 B) : Pick
{
    internal override IEnumerable<Vec3> Sketches => [A, B];

    internal override IEnumerable<int> Faces(MeshState state) => state.FacesWithSketchAt(A, B);

    internal override bool ExistsIn(MeshState state) => state.Sketches.Any(s => s.Segments.Any(e => e.A.IsAt(A) && e.B.IsAt(B)));

    internal override Pick Reflected(Reflection reflection, MirrorMap mirror) => new SketchLinePick(reflection.Apply(A), reflection.Apply(B));

    /// <summary>The line is split into several edges where it crosses others.</summary>
    internal override IEnumerable<Pick> ResolvedOn(BodyMesh mesh)
    {
        var onLine = new HashSet<int>(mesh.Vertices.Where(v => Geometry3.DistanceToSegment(v.Value, A, B) < Tolerances.SamePoint).Select(v => v.Key));
        return mesh.Faces.Values.SelectMany(f => Loops.Edges(f.Loop)).Where(e => onLine.Contains(e.Low) && onLine.Contains(e.High)).Distinct().Select(e => new EdgePick(e));
    }
}
