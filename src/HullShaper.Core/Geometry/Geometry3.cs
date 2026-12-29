using System;

namespace HullShaper.Core;

internal static class Geometry3
{
    public static Vec3 Lerp(Vec3 a, Vec3 b, double t) => a + (b - a) * t;

    public static Vec3 Unit(Axis axis) => Vec3.Zero.With(axis, 1);

    public static double DistanceToSegment(Vec3 p, Vec3 a, Vec3 b)
    {
        Vec3 d = b - a;
        double lengthSquared = d.Dot(d), t = lengthSquared == 0 ? 0 : Math.Clamp((p - a).Dot(d) / lengthSquared, 0, 1);
        return (p - Lerp(a, b, t)).Length;
    }

    /// <summary>Distance along the ray to a hit from either side, by Möller and Trumbore's method.</summary>
    /// <param name="edgeTolerance">How far outside the triangle still counts as a hit, as a fraction of its size.</param>
    public static double? HitTriangle(Ray ray, Vec3 a, Vec3 b, Vec3 c, double edgeTolerance = 0)
    {
        Vec3 ab = b - a, ac = c - a, p = ray.Direction.Cross(ac);
        double determinant = ab.Dot(p);
        if (Math.Abs(determinant) < Tolerances.ZeroProduct) return null;
        Vec3 fromA = ray.Origin - a, q = fromA.Cross(ab);
        double alongAb = fromA.Dot(p) / determinant, alongAc = ray.Direction.Dot(q) / determinant;
        if (alongAb < -edgeTolerance || alongAc < -edgeTolerance || alongAb + alongAc > 1 + edgeTolerance) return null;
        double distance = ac.Dot(q) / determinant;
        return distance > 0 ? distance : null;
    }

    public static Vec3? HitPlane(Ray ray, Vec3 normal, Vec3 point)
    {
        double along = ray.Direction.Dot(normal);
        if (Math.Abs(along) < 1e-9) return null;
        double t = (point - ray.Origin).Dot(normal) / along;
        return t > 0 ? ray.At(t) : null;
    }

    /// <summary>Distance from the line's origin to its point nearest to the ray.</summary>
    /// <param name="direction">Unit vector.</param>
    public static double? NearestOnLine(Ray ray, Vec3 origin, Vec3 direction)
    {
        Vec3 w = origin - ray.Origin;
        double b = direction.Dot(ray.Direction), d = direction.Dot(w), e = ray.Direction.Dot(w), denominator = 1 - b * b;
        return denominator < 1e-6 ? null : (b * e - d) / denominator;
    }
}
