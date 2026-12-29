using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Where a move first takes a flat area onto a flat area that faces it, such as the ends of a U closing into an O.</summary>
/// <param name="Targets">Where each moved vertex stops. Null if the moves take an area only partly through the surface.</param>
/// <param name="Reached">The fraction of the moves that is made before they stop.</param>
/// <param name="Surfaces">The faces that the areas land on.</param>
internal sealed record Contact(IReadOnlyDictionary<int, Vec3>? Targets, double Reached, IReadOnlyList<SharedArea> SharedAreas, IReadOnlyList<int> Surfaces)
{
    private const double SameFraction = 1e-6, SameOffset = 1e-6, SmallestSharedArea = 1e-7;

    public static Contact? First(IMesh mesh, IReadOnlyDictionary<int, Vec3> targets)
    {
        List<Landing> landings = [.. MovedAreas(mesh, targets).SelectMany(a => Landings(mesh, targets, a)).Where(l => l.TouchesAt < 1 - SameFraction || l.LandsAt <= 1 + SameFraction)];
        if (landings.Count == 0) return null;
        double first = landings.Min(l => l.TouchesAt);
        List<Landing> together = [.. landings.Where(l => l.TouchesAt < first + SameFraction)];
        double stop = together.Max(l => l.LandsAt);
        return new Contact(
            stop > 1 + SameFraction ? null : StoppedAt(mesh, targets, together, stop),
            stop,
            [.. together.SelectMany(l => l.SharedAreas)],
            [.. together.SelectMany(l => l.Surfaces)]);
    }

    private sealed record MovedArea(List<int> Faces, FacePlane Plane, Vec3 Offset);

    /// <summary>
    /// A moved area landing on the surfaces in a plane. The fractions say how far along its move the area first touches
    /// one of them, and how far along all of it has reached the plane.
    /// </summary>
    private sealed record Landing(double TouchesAt, double LandsAt, IReadOnlyDictionary<int, Vec3> Landed, IReadOnlyList<SharedArea> SharedAreas, IReadOnlyList<int> Surfaces);

    private static IEnumerable<MovedArea> MovedAreas(IMesh mesh, IReadOnlyDictionary<int, Vec3> targets)
    {
        // Bodies that move as a whole pass others without joining them.
        HashSet<int> movedWhole = [.. Bodies.Of(mesh).Where(b => b.All(targets.ContainsKey)).SelectMany(b => b)];
        var seen = new HashSet<int>();
        foreach (int start in mesh.Faces.Keys)
        {
            if (seen.Contains(start) || movedWhole.Contains(mesh.Faces[start].Loop[0]) || OffsetOf(start) is not { } offset) continue;
            FacePlane plane = FacePlane.Of(mesh, start);
            if (!plane.IsFlat || plane.Normal.Dot(offset) < SameOffset) continue;
            List<int> faces = [.. Topology.FlatAreaAround(mesh, start).Where(f => OffsetOf(f) is { } other && IsSame(other, offset))];
            seen.UnionWith(faces);
            yield return new MovedArea(faces, plane, offset);
        }

        Vec3? OffsetOf(int face)
        {
            IReadOnlyList<int> loop = mesh.Faces[face].Loop;
            if (!loop.All(targets.ContainsKey)) return null;
            Vec3 offset = targets[loop[0]] - mesh.Vertices[loop[0]];
            return loop.All(v => IsSame(targets[v] - mesh.Vertices[v], offset)) ? offset : null;
        }

        static bool IsSame(Vec3 offset, Vec3 other) => (offset - other).Length < SameOffset;
    }

    private static IEnumerable<Landing> Landings(IMesh mesh, IReadOnlyDictionary<int, Vec3> targets, MovedArea area)
    {
        double approach = area.Offset.Length * Tolerances.SameDirection;
        List<(int Id, FacePlane Plane)> facing =
        [
            .. mesh.Faces.Where(f => !f.Value.Loop.Any(targets.ContainsKey))
                .Select(f => (Id: f.Key, Plane: FacePlane.Of(mesh, f.Key)))
                .Where(f => f.Plane.IsFlat && f.Plane.Normal.Dot(area.Offset) < -approach),
        ];
        while (facing.Count > 0)
        {
            FacePlane surface = facing[0].Plane;
            List<int> onSurface = [.. facing.Where(f => f.Plane.SamePlaneAs(surface)).Select(f => f.Id)];
            facing.RemoveAll(f => onSurface.Contains(f.Id));
            if (LandingOn(mesh, area, surface, onSurface) is { } landing) yield return landing;
        }
    }

    private static Landing? LandingOn(IMesh mesh, MovedArea area, FacePlane surface, List<int> onSurface)
    {
        double speed = surface.Normal.Dot(area.Offset);
        var landed = new Dictionary<int, Vec3>();
        double landsAt = 0;
        foreach (int v in area.Faces.SelectMany(f => mesh.Faces[f].Loop).Distinct())
        {
            Vec3 from = mesh.Vertices[v];
            double fraction = -surface.SignedDistance(from) / speed;
            if (fraction < -SameFraction) return null; // already past the plane
            landed[v] = (from + area.Offset * fraction).Rounded();
            landsAt = Math.Max(landsAt, fraction);
        }
        // The area faces the surface, so its outline runs the other way round there.
        List<List<Vec2>> arriving = [.. area.Faces.SelectMany(f => Polygon2.ConvexParts([.. mesh.Faces[f].Loop.Reverse().Select(v => surface.Project(landed[v]))]))];
        List<(int Face, SharedArea Area)> shared =
        [
            .. from face in onSurface
               from part in Polygon2.ConvexParts(surface.Outline(mesh, face))
               from other in arriving
               let clipped = Polygon2.ClipConvex(part, other)
               where clipped.Count >= 3 && Polygon2.SignedArea(clipped) > SmallestSharedArea
               select (face, new SharedArea([.. clipped.Select(q => surface.Lift(q).Rounded())], surface.Normal)),
        ];
        if (shared.Count == 0) return null; // misses the faces
        double touchesAt = shared.SelectMany(s => s.Area.Corners).Min(p => area.Plane.SignedDistance(p) / area.Plane.Normal.Dot(area.Offset));
        return new Landing(touchesAt, landsAt, landed, [.. shared.Select(s => s.Area)], [.. shared.Select(s => s.Face).Distinct()]);
    }

    private static Dictionary<int, Vec3> StoppedAt(IMesh mesh, IReadOnlyDictionary<int, Vec3> targets, List<Landing> landings, double fraction)
    {
        Dictionary<int, Vec3> stopped = targets.ToDictionary(t => t.Key, t => Geometry3.Lerp(mesh.Vertices[t.Key], t.Value, fraction).Rounded());
        foreach (var (vertex, position) in landings.SelectMany(l => l.Landed)) stopped[vertex] = position;
        return stopped;
    }
}
