using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Loose points and lines, which sit on flat faces without splitting them. A sketch is kept on every mirror image of its
/// face, so a face that spans a mirror plane holds a shape and its reflection. Resolving a sketch splits its face by it.
/// </summary>
internal static class Sketches
{
    public static EditResult Add(BodyMesh mesh, int face, Shape shape)
    {
        if (!mesh.Faces.ContainsKey(face)) return Refusal.NoSuchFace;
        if (shape.Kind == ShapeKind.Rectangle) return Refusal.NotLoose;
        if (HomeFor(mesh, Topology.FlatAreaAround(mesh, face), shape) is not { } home) return Refusal.OffFlatArea;
        if (mesh.Faces[home].Sketch.Any(shape.SameAs)) return Refusal.AlreadyDrawn;
        if (shape.Kind == ShapeKind.Point && mesh.VertexAt(shape.Points[0]) is not null) return Refusal.AlreadyVertex;

        MirrorMap mirror = MirrorMap.Of(mesh);
        MeshDraft draft = mesh.ToDraft();
        Put(draft, home, shape);
        foreach (Reflection r in mirror.Reflections)
            if (mirror.TryGetFacePartner(r, home, out int image)) Put(draft, image, shape.Reflected(r));
        BodyMesh sketched = draft.ToMesh(), split = SketchSplitting.SplitEnclosed(sketched);
        if (!ReferenceEquals(split, sketched))
            return split.Vertices.Count == mesh.Vertices.Count && split.Faces.Count == mesh.Faces.Count ? Refusal.AlreadyEdge : EditResult.Applied(split);

        // Every sketch has to be resolvable, so check that this one is before keeping it.
        if (Resolve(draft, [home]) is { } unresolvable) return unresolvable;
        return Validation.Check(draft.ToMesh()).Refusal is { } invalid ? invalid : EditResult.Applied(sketched);
    }

    public static EditResult ResolveAt(BodyMesh mesh, IReadOnlyList<Vec3> positions)
    {
        List<int> faces = [.. mesh.Faces.Where(f => f.Value.Sketch.Any(s => s.HasPointAt(positions))).Select(f => f.Key)];
        if (faces.Count == 0) return EditResult.Applied(mesh);
        MeshDraft draft = mesh.ToDraft();
        return Resolve(draft, faces) is { } refusal ? refusal : Validation.Check(draft.ToMesh());
    }

    public static BodyMesh Without(BodyMesh mesh, IReadOnlyList<Vec3> positions)
    {
        if (positions.Count == 0) return mesh;
        List<Vec3> withImages = [.. positions, .. mesh.Symmetry.Reflections.SelectMany(r => positions.Select(r.Apply))];
        MeshDraft draft = mesh.ToDraft();
        foreach (var (id, face) in mesh.Faces) draft.SetSketch(id, [.. face.Sketch.Where(s => !s.HasPointAt(withImages))]);
        return draft.ToMesh();
    }

    /// <summary>Doesn't check the resulting mesh.</summary>
    public static Refusal? Resolve(MeshDraft draft, IEnumerable<int> faces)
    {
        MirrorMap mirror = MirrorMap.Of(draft);
        var areas = new List<(List<int> Faces, List<Shape> Shapes)>();
        foreach (int face in SketchedWithImages(draft, mirror, faces))
        {
            if (!areas.Any(a => a.Faces.Contains(face))) areas.Add((Topology.FlatAreaAround(draft, face), []));
            areas.Single(a => a.Faces.Contains(face)).Shapes.AddRange(draft.Faces[face].Sketch);
            draft.SetSketch(face, []);
        }
        if (areas.Count == 0) return null;

        BodyMesh before = draft.ToMesh();
        // Splitting replaces faces, so the sketches that stay loose are put back on whichever face holds them afterwards.
        List<Shape> others = Detach(draft);
        foreach (var (area, shapes) in areas)
            if (SketchSplitting.SplitAlongShapes(draft, mirror, area, shapes) is { } refusal) return refusal;
        Attach(draft, others);
        Folding.KeepFolds(before, draft);
        return null;
    }

    private static OrderedSet<int> SketchedWithImages(IMesh mesh, MirrorMap mirror, IEnumerable<int> faces)
    {
        var found = new OrderedSet<int>();
        var toVisit = new Queue<int>(faces.Where(mesh.Faces.ContainsKey).SelectMany(mirror.FaceWithPartners));
        while (toVisit.Count > 0)
        {
            int face = toVisit.Dequeue();
            if (mesh.Faces[face].Sketch.Count == 0 || !found.Add(face)) continue;
            // A sketch that touches several faces isn't always kept on the mirror image of the face that keeps its reflection.
            List<Shape> images = [.. mesh.Symmetry.Reflections.SelectMany(r => mesh.Faces[face].Sketch.Select(s => s.Reflected(r)))];
            foreach (var (other, holder) in mesh.Faces)
                if (holder.Sketch.Any(s => images.Any(s.SameAs))) toVisit.Enqueue(other);
        }
        return found;
    }

    public static void AddReflections(MeshDraft draft)
    {
        List<Shape> shapes = Detach(draft);
        Attach(draft, [.. shapes, .. draft.Symmetry.Reflections.SelectMany(r => shapes.Select(s => s.Reflected(r)))]);
    }

    public static List<Shape> Detach(MeshDraft draft)
    {
        List<Shape> shapes = [.. draft.Faces.Values.SelectMany(f => f.Sketch)];
        foreach (int face in draft.Faces.Keys.ToList()) draft.SetSketch(face, []);
        return shapes;
    }

    /// <summary>Drops the sketches that no flat face holds any more.</summary>
    public static void Attach(MeshDraft draft, IReadOnlyList<Shape> shapes)
    {
        foreach (Shape shape in shapes) TryPut(draft, draft.Faces.Keys, shape);
    }

    public static bool TryPut(MeshDraft draft, IEnumerable<int> faces, Shape shape)
    {
        if (HomeFor(draft, faces, shape) is not { } home) return false;
        Put(draft, home, shape);
        return true;
    }

    private static void Put(MeshDraft draft, int face, Shape shape)
    {
        IReadOnlyList<Shape> sketch = draft.Faces[face].Sketch;
        if (!sketch.Any(shape.SameAs)) draft.SetSketch(face, [.. sketch, shape]);
    }

    private static int? HomeFor(IMesh mesh, IEnumerable<int> faces, Shape shape)
    {
        foreach (int face in faces)
            if (FacePlane.Of(mesh, face) is { IsFlat: true } plane && shape.Points.All(plane.Contains)
                && Polygon2.InsideOrOn(plane.Outline(mesh, face), plane.Project(shape.Points[0])) && LiesOn(mesh, face, shape))
                return face;
        return null;
    }

    public static bool LiesOn(IMesh mesh, int face, Shape shape) => FacesUnder(mesh, face, shape) is not null;

    public static List<int>? FacesUnder(IMesh mesh, int face, Shape shape)
    {
        FacePlane plane = FacePlane.Of(mesh, face);
        if (!plane.IsFlat || !shape.Points.All(plane.Contains)) return null;
        List<int> area = Topology.FlatAreaAround(mesh, face);
        List<List<Vec2>> outlines = [.. area.Select(f => plane.Outline(mesh, f))];
        // Lines are sampled at the middle of each piece between the edges that they cross, so every face that they pass over is found.
        List<Vec2> cut = Polygon2.CutAtCrossings([.. shape.Points.Select(plane.Project)], outlines);
        IEnumerable<Vec2> samples = cut.Count == 1 ? cut : cut.Zip(cut.Skip(1), Vec2.Midpoint);
        List<int> under = [.. samples.Select(q => outlines.FindIndex(o => Polygon2.InsideOrOn(o, q))).Distinct()];
        return under.Contains(-1) ? null : [.. under.Select(i => area[i])];
    }
}
