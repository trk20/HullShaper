using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Convex polygon that a moved area and the surface it lands on share.</summary>
/// <param name="normal">Normal of either of the two surfaces.</param>
internal sealed class SharedArea(IReadOnlyList<Vec3> corners, Vec3 normal)
{
    public IReadOnlyList<Vec3> Corners { get; } = corners;

    public IReadOnlyList<Vec3> Normals { get; } = [normal, -normal];

    public Vec3 Centre { get; } = Vec3.Mean(corners);

    public bool IsInPlaneOf(FacePlane plane) => plane.IsFlat && Normals.Any(n => plane.Normal.Dot(n) > 1 - Tolerances.SameDirection) && plane.Contains(Centre);

    public IEnumerable<SharedArea> HalvedBy(MirrorPlane plane)
    {
        List<int> sides = [.. Corners.Select(plane.Side)];
        return sides.Contains(1) && sides.Contains(-1) ? [new SharedArea(PartOn(1), normal), new SharedArea(PartOn(-1), normal)] : [this];

        List<Vec3> PartOn(int side)
        {
            var kept = new List<Vec3>();
            for (int i = 0; i < Corners.Count; i++)
            {
                int next = (i + 1) % Corners.Count;
                if (sides[i] != -side) kept.Add(Corners[i]);
                if (sides[i] * sides[next] >= 0) continue;
                double from = plane.SignedDistance(Corners[i]), to = plane.SignedDistance(Corners[next]);
                kept.Add(Geometry3.Lerp(Corners[i], Corners[next], from / (from - to)).Rounded());
            }
            return kept;
        }
    }
}
