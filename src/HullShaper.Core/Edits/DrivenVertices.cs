using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// The vertices that a move works out positions for: a single one from each mirror group with a selected vertex. The
/// others in the group take its reflections. Driven vertices on a mirror plane stay in it.
/// </summary>
internal sealed class DrivenVertices
{
    private readonly IMesh _mesh;
    private readonly MirrorMap _mirror;
    private readonly List<int> _vertices;

    private DrivenVertices(IMesh mesh, MirrorMap mirror, List<int> vertices)
    {
        _mesh = mesh;
        _mirror = mirror;
        _vertices = vertices;
    }

    private IReadOnlyList<MirrorPlane> Planes => _mesh.Symmetry.Planes;

    public static DrivenVertices Of(IMesh mesh, IEnumerable<int> selection) => Of(mesh, MirrorMap.Of(mesh), selection);

    public static DrivenVertices Of(IMesh mesh, MirrorMap mirror, IEnumerable<int> selection)
    {
        List<int> selected = [.. selection.Where(mesh.Vertices.ContainsKey).Distinct()];
        var isSelected = new HashSet<int>(selected);
        // When several vertices of a mirror group are selected, the one on the positive side of the planes is driven.
        return new DrivenVertices(mesh, mirror, [.. selected.Where(v => v == mirror.WithPartners(v).Where(isSelected.Contains).OrderBy(NegativeSides).ThenBy(u => u).First())]);

        // A bit for each plane that the vertex is on the negative side of, with earlier planes higher.
        int NegativeSides(int vertex) => mesh.Symmetry.Planes.Aggregate(0, (bits, plane) => (bits << 1) | (plane.Side(mesh.Vertices[vertex]) < 0 ? 1 : 0));
    }

    public Vec3 ClampToMirrorPlanes(Vec3 offset)
    {
        foreach (MirrorPlane plane in Planes)
        {
            double along = offset[plane.Axis];
            foreach (double distance in _vertices.Select(v => _mesh.Vertices[v]).Where(p => !plane.Contains(p)).Select(plane.SignedDistance))
                along = distance > 0 ? Math.Max(along, -distance) : Math.Min(along, -distance);
            offset = offset.With(plane.Axis, along);
        }
        return offset;
    }

    public bool AnyCrossesMirrorPlane(Func<Vec3, Vec3> move) =>
        _vertices.Select(v => _mesh.Vertices[v]).Any(p => Planes.Any(plane => plane.Side(p) * plane.Side(move(p)) < 0));

    public Dictionary<int, Vec3> Targets(Func<Vec3, Vec3> move)
    {
        var targets = new Dictionary<int, Vec3>();
        foreach (int v in _vertices)
        {
            Vec3 from = _mesh.Vertices[v];
            Vec3 to = Planes.Where(plane => plane.Contains(from)).Aggregate(move(from), (p, plane) => plane.Project(p));
            targets[v] = to.Rounded();
            foreach (Reflection r in _mirror.Reflections)
                if (_mirror.TryGetPartner(r, v, out int partner) && partner != v) targets[partner] = r.Apply(to).Rounded();
        }
        return targets;
    }
}
