using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Joins a body where two of its surfaces have met, by cutting the areas that they share out of both.</summary>
internal static class Joining
{
    /// <summary>Needs the moved vertices to be in place and welded.</summary>
    public static Refusal? CutOut(MeshDraft draft, IReadOnlyList<SharedArea> sharedAreas)
    {
        foreach (SharedArea area in sharedAreas)
            foreach (Vec3 normal in area.Normals)
            {
                // Welding already removes faces that match exactly, so there may be nothing left to split.
                if (Topology.FlatFaceAt(draft, area.Centre, plane => plane.Normal.Dot(normal) > 1 - Tolerances.SameDirection) is not { } under) continue;
                if (Drawing.SplitByConvexOutline(draft, Topology.FlatAreaAround(draft, under), area.Corners) is { } refusal) return refusal;
            }
        foreach (int face in draft.Faces.Keys.Where(f => sharedAreas.Any(a => Topology.IsWithin(draft, f, a.Corners))).ToList()) draft.RemoveFace(face);
        MatchOpenEdges(draft);
        Topology.Weld(draft);
        return null;
    }

    /// <summary>
    /// Cut the shared areas out in halves on either side of each mirror plane. That adds edges along the planes, but it
    /// keeps the mirror when an area lies on one side of a plane that the surface spans, or when a vertex on the plane has
    /// no single nearest corner.
    /// </summary>
    public static Refusal? CutOutInHalves(MeshDraft draft, IReadOnlyList<SharedArea> sharedAreas)
    {
        foreach (MirrorPlane plane in draft.Symmetry.Planes)
        {
            if (SplitContactFacesAlongPlane(draft, sharedAreas, plane) is { } refusal) return refusal;
            sharedAreas = [.. sharedAreas.SelectMany(a => a.HalvedBy(plane))];
        }
        return CutOut(draft, sharedAreas);
    }

    private static Refusal? SplitContactFacesAlongPlane(MeshDraft draft, IReadOnlyList<SharedArea> sharedAreas, MirrorPlane plane)
    {
        foreach (int face in draft.Faces.Keys.ToList())
        {
            FacePlane facePlane = FacePlane.Of(draft, face);
            if (Topology.Spans(draft, face, plane) && sharedAreas.Any(a => a.IsInPlaneOf(facePlane)) && Drawing.SplitFaceAlongPlane(draft, face, plane) is { } refusal) return refusal;
        }
        return null;
    }

    /// <summary>Gives the two sides of the cut the same vertices.</summary>
    private static void MatchOpenEdges(MeshDraft draft)
    {
        List<(int From, int To)> open = Topology.OpenEdges(draft, draft.Faces.Keys);
        List<int> ends = [.. open.SelectMany(e => new[] { e.From, e.To }).Distinct()];
        foreach (var (from, to) in open) Topology.InsertVerticesOnEdge(draft, from, to, ends);
    }
}
