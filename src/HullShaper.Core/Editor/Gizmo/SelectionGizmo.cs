using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

internal static class SelectionGizmo
{
    /// <summary>
    /// Gizmo at the centre of the selection, or of all the bodies if nothing is selected. If those parts touch or cross a
    /// mirror plane, the pivot is kept on the plane so that edits stay symmetric.
    /// </summary>
    public static Gizmo? Of(MeshState state, EditorSelection selection, GizmoMode mode)
    {
        BodyMesh mesh = state.Mesh;
        List<Vec3> points = [.. selection.AllVertices(mesh).Select(v => mesh.Vertices[v]), .. selection.Sketches];
        if (points.Count == 0) points = [.. mesh.Vertices.Values];
        if (points.Count == 0) return null;
        List<MirrorPlane> planes = [.. mesh.Symmetry.Planes.Where(plane => TouchOrCross(points, plane))];
        Vec3 pivot = planes.Aggregate(Vec3.Mean(points), (at, plane) => plane.Project(at));
        return new Gizmo(mode, pivot, [.. planes.Select(p => p.Axis)], selection.Outward(state));
    }

    private static bool TouchOrCross(List<Vec3> points, MirrorPlane plane)
    {
        HashSet<int> sides = [.. points.Select(plane.Side)];
        return sides.Contains(0) || sides.Count == 2;
    }
}
