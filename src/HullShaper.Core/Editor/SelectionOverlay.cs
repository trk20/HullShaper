using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

internal static class SelectionOverlay
{
    private const double PointSize = 11, LineWidth = 4;

    public static void AddSelected(EditorOverlay overlay, MeshState state, EditorSelection selection)
    {
        foreach (Pick pick in selection.Items)
        {
            AddHighlight(overlay, state, pick, OverlayRole.Selected);
            foreach (Reflection r in state.Mirror.Reflections)
                if (pick.Reflected(r, state.Mirror) is { } image && !selection.Contains(image))
                    AddHighlight(overlay, state, image, OverlayRole.MirrorImage);
        }
    }

    public static void AddHighlight(EditorOverlay overlay, MeshState state, Pick pick, OverlayRole role)
    {
        IReadOnlyDictionary<int, Vec3> vertices = state.Mesh.Vertices;
        switch (pick)
        {
            case VertexPick v: AddPoint(vertices[v.Vertex]); break;
            case SketchPointPick s: AddPoint(s.At); break;
            case EdgePick e: AddLine(vertices[e.Edge.Low], vertices[e.Edge.High]); break;
            case FoldPick f: AddLine(vertices[f.Edge.Low], vertices[f.Edge.High]); break;
            case SketchLinePick s: AddLine(s.A, s.B); break;
            case FacePick f: overlay.AddFace(state, f.Face, role); break;
            default: throw new ArgumentOutOfRangeException(nameof(pick), pick, "There is no highlight for this kind of part.");
        }

        void AddPoint(Vec3 at) => overlay.Points.Add(new(at, role, PointSize));
        void AddLine(Vec3 a, Vec3 b) => overlay.Lines.Add(new(a, b, role, LineWidth));
    }

    public static void AddDimensions(EditorOverlay overlay, IView view, MeshState state, EditorSelection selection, IReadOnlyList<ScreenPoint> keepClear)
    {
        var (min, max) = MeasuredBodies(state, selection).Bounds();
        Dimensions.AddOverall(overlay, view, min, max, keepClear);
        Dimensions.AddLengths(overlay, view, SelectedSides(state, selection, view), keepClear);
    }

    private static BodyMesh MeasuredBodies(MeshState state, EditorSelection selection)
    {
        HashSet<int> vertices = [.. selection.Items.SelectMany(p => p.Faces(state)).Distinct().Select(f => state.Mesh.Faces[f].Loop[0])];
        HashSet<int> measured = [.. state.Bodies.Where(b => b.Overlaps(vertices)).SelectMany(b => b)];
        return measured.Count == 0 ? state.Mesh : state.Mesh.OnlyBodies(measured);
    }

    private static List<MeasuredSide> SelectedSides(MeshState state, EditorSelection selection, IView view)
    {
        IReadOnlyDictionary<int, Vec3> vertices = state.Mesh.Vertices;
        Vec3 outward = selection.Outward(state);
        return
        [
            .. selection.Items.SelectMany(pick => pick switch
            {
                EdgePick e => [Beside(vertices[e.Edge.Low], vertices[e.Edge.High])],
                FoldPick f => [Beside(vertices[f.Edge.Low], vertices[f.Edge.High])],
                SketchLinePick s => [Beside(s.A, s.B)],
                FacePick f => Dimensions.SidesOf([.. state.Mesh.Faces[f.Face].Loop.Select(v => vertices[v])], view),
                _ => Enumerable.Empty<MeasuredSide>(),
            }),
        ];

        // The gizmo sits in the middle of the line with its handles pointing outward, so the label goes on the other side.
        MeasuredSide Beside(Vec3 a, Vec3 b) => new(a, b, (a + b) / 2 + outward);
    }
}
