using System;

namespace HullShaper.Core;

/// <summary>
/// The unit cells that a triangle touches, by the method in Schwarz and Seidel, "Fast Parallel Surface and Solid
/// Voxelization on GPUs", 2010. Cells of neighbouring triangles leave no gap that a flood fill could leak through.
/// </summary>
internal static class TriangleCells
{
    public static void Visit(Vec3 a, Vec3 b, Vec3 c, Action<int, int, int> visit)
    {
        Vec3 low = Vec3.Lowest(a, b, c), high = Vec3.Highest(a, b, c);
        int x0 = Floor(low.X), x1 = Floor(high.X);
        int y0 = Floor(low.Y), y1 = Floor(high.Y);
        int z0 = Floor(low.Z), z1 = Floor(high.Z);
        int wideAxes = (x1 > x0 ? 1 : 0) + (y1 > y0 ? 1 : 0) + (z1 > z0 ? 1 : 0);
        if (wideAxes <= 1)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z1; z++) visit(x, y, z);
            return;
        }

        Vec3 normal = (b - a).Cross(c - a);
        double nx = Math.Abs(normal.X), ny = Math.Abs(normal.Y), nz = Math.Abs(normal.Z);
        // Turned so that w is the axis the triangle faces most. The turns keep the axes' handedness.
        if (nz >= nx && nz >= ny) VisitColumns(a, b, c, x0, x1, y0, y1, z0, z1, visit);
        else if (nx >= ny) VisitColumns(YZX(a), YZX(b), YZX(c), y0, y1, z0, z1, x0, x1, (u, v, w) => visit(w, u, v));
        else VisitColumns(ZXY(a), ZXY(b), ZXY(c), z0, z1, x0, x1, y0, y1, (u, v, w) => visit(v, w, u));
    }

    private static void VisitColumns(Vec3 a, Vec3 b, Vec3 c, int u0, int u1, int v0, int v1, int w0, int w1, Action<int, int, int> visit)
    {
        Vec3 normal = (b - a).Cross(c - a);
        // A triangle without area is covered by its neighbours, which share its corners.
        if (normal.Z == 0) return;
        var uv = new Outline(a.X, a.Y, b.X, b.Y, c.X, c.Y, normal.Z);
        var vw = new Outline(a.Y, a.Z, b.Y, b.Z, c.Y, c.Z, normal.X);
        var wu = new Outline(a.Z, a.X, b.Z, b.X, c.Z, c.X, normal.Y);
        // The plane as w = level + slopeU · u + slopeV · v.
        double slopeU = -normal.X / normal.Z, slopeV = -normal.Y / normal.Z, level = a.Z - slopeU * a.X - slopeV * a.Y;
        double lowest = level + Math.Min(0, slopeU) + Math.Min(0, slopeV), highest = level + Math.Max(0, slopeU) + Math.Max(0, slopeV);
        for (int u = u0; u <= u1; u++)
            for (int v = v0; v <= v1; v++)
            {
                if (!uv.Touches(u, v)) continue;
                double across = slopeU * u + slopeV * v;
                int from = Math.Max(w0, Floor(lowest + across)), to = Math.Min(w1, Floor(highest + across));
                for (int w = from; w <= to; w++)
                    if (vw.Touches(v, w) && wu.Touches(w, u)) visit(u, v, w);
            }
    }

    private static Vec3 YZX(Vec3 p) => new(p.Y, p.Z, p.X);

    private static Vec3 ZXY(Vec3 p) => new(p.Z, p.X, p.Y);

    private static int Floor(double value) => (int)Math.Floor(value);

    /// <summary>Triangle's outline projected along an axis, as three half-planes moved out to include every unit square they touch.</summary>
    private readonly struct Outline
    {
        private const double Slack = 1e-9;
        private readonly HalfPlane _ab, _bc, _ca;

        /// <param name="facing">The normal's component along the projected axis. Its sign tells which way round the projected corners run.</param>
        public Outline(double ap, double aq, double bp, double bq, double cp, double cq, double facing)
        {
            double side = facing >= 0 ? 1 : -1;
            _ab = new HalfPlane(ap, aq, bp, bq, side);
            _bc = new HalfPlane(bp, bq, cp, cq, side);
            _ca = new HalfPlane(cp, cq, ap, aq, side);
        }

        public bool Touches(int p, int q) => _ab.At(p, q) >= -Slack && _bc.At(p, q) >= -Slack && _ca.At(p, q) >= -Slack;
    }

    private readonly struct HalfPlane
    {
        private readonly double _p, _q, _offset;

        public HalfPlane(double fromP, double fromQ, double toP, double toQ, double side)
        {
            _p = -(toQ - fromQ) * side;
            _q = (toP - fromP) * side;
            _offset = Math.Max(0, _p) + Math.Max(0, _q) - _p * fromP - _q * fromQ;
        }

        public double At(int p, int q) => _p * p + _q * q + _offset;
    }
}
