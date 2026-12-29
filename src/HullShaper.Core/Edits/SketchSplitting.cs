using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

internal static class SketchSplitting
{
    /// <summary>
    /// Split faces along the sketched lines that enclose part of them. Ends that stick out of a closed shape stay loose, and so
    /// does a lone line with a loose end, even where it crosses a face from edge to edge.
    /// </summary>
    /// <returns>The same mesh if no lines enclose anything or the faces can't be split along them.</returns>
    public static BodyMesh SplitEnclosed(BodyMesh mesh)
    {
        MeshDraft draft = mesh.ToDraft();
        MirrorMap mirror = MirrorMap.Of(mesh);
        bool changed = false;
        foreach (List<int> area in AreasWithLines(mesh))
        {
            List<Shape> sketches = [.. area.SelectMany(f => draft.Faces[f].Sketch)], points = [.. sketches.Where(s => s.Kind == ShapeKind.Point)];
            if (SplitPlan.Of(draft, mirror, area, [.. sketches.Where(s => s.Kind == ShapeKind.Line)], SplitBy.EnclosingLines) is not { } plan) return mesh;
            if (!plan.HasSplits) continue;
            foreach (int face in area) draft.SetSketch(face, []);
            List<Shape> loose = [.. plan.LeftLoose, .. points];
            if (!plan.TryApply(draft, loose)) return mesh;
            Sketches.Attach(draft, [.. loose.Where(s => s.Kind != ShapeKind.Point || Topology.VertexAt(draft, s.Points[0]) is null)]);
            changed = true;
        }
        if (changed) Folding.KeepFolds(mesh, draft);
        return changed ? Validation.Check(draft.ToMesh()).Mesh ?? mesh : mesh;
    }

    /// <param name="mirror">Mirror partners from before any change to the area.</param>
    public static Refusal? SplitAlongShapes(MeshDraft draft, MirrorMap mirror, List<int> area, List<Shape> shapes) =>
        SplitPlan.Of(draft, mirror, area, shapes, SplitBy.AllShapes) is { } plan && plan.TryApply(draft, stayingLoose: []) ? null : Refusal.CantSplitFace;

    private static List<List<int>> AreasWithLines(BodyMesh mesh)
    {
        var areas = new List<List<int>>();
        foreach (var (id, face) in mesh.Faces)
            if (face.Sketch.Any(s => s.Kind == ShapeKind.Line) && !areas.Any(a => a.Contains(id)))
                areas.Add(Topology.FlatAreaAround(mesh, id));
        return areas;
    }
}
