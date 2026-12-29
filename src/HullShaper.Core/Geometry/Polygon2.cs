using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>2D polygon operations. Triangulating a polygon and clipping by one need counter-clockwise polygons.</summary>
internal static class Polygon2
{
    public static double SignedArea(IReadOnlyList<Vec2> points)
    {
        double sum = 0;
        for (int i = 0; i < points.Count; i++) sum += points[i].Cross(points[(i + 1) % points.Count]);
        return sum / 2;
    }

    /// <summary>Twice the signed area of o, a, b: positive when they turn counter-clockwise.</summary>
    public static double Cross(Vec2 o, Vec2 a, Vec2 b) => (a - o).Cross(b - o);

    public static bool IsConvex(IReadOnlyList<Vec2> points)
    {
        double sign = Math.Sign(SignedArea(points));
        for (int i = 0; i < points.Count; i++)
            if (sign * Cross(points[(i + points.Count - 1) % points.Count], points[i], points[(i + 1) % points.Count]) < -Tolerances.Rounding) return false;
        return sign != 0;
    }

    public static IEnumerable<List<Vec2>> ConvexParts(List<Vec2> points) =>
        IsConvex(points) ? [points] : EarClip(points).Select(t => new List<Vec2> { points[t.A], points[t.B], points[t.C] });

    public static Vec2? InteriorPoint(List<Vec2> points) =>
        EarClip(points) is [var ear, ..] ? new Vec2((points[ear.A].X + points[ear.B].X + points[ear.C].X) / 3, (points[ear.A].Y + points[ear.B].Y + points[ear.C].Y) / 3) : null;

    /// <summary>True if q lies on segment ab strictly between its ends.</summary>
    public static bool OnSegment(Vec2 q, Vec2 a, Vec2 b)
    {
        double length = (b - a).Length;
        if (length < Tolerances.ZeroProduct) return false;
        double along = (q - a).Dot(b - a) / (length * length);
        return along > Tolerances.Rounding && along < 1 - Tolerances.Rounding && Math.Abs(Cross(a, b, q)) / length < Tolerances.OnFace;
    }

    public static bool OnOutline(IReadOnlyList<Vec2> polygon, Vec2 q)
    {
        for (int i = 0; i < polygon.Count; i++)
            if (polygon[i].IsAt(q) || OnSegment(q, polygon[i], polygon[(i + 1) % polygon.Count])) return true;
        return false;
    }

    public static bool InsideOrOn(IReadOnlyList<Vec2> polygon, Vec2 q)
    {
        if (OnOutline(polygon, q)) return true;
        bool inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            Vec2 a = polygon[i], b = polygon[j];
            if ((a.Y > q.Y) != (b.Y > q.Y) && q.X < (b.X - a.X) * (q.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }

    public static bool ProperCross(Vec2 p1, Vec2 p2, Vec2 q1, Vec2 q2)
    {
        return AreOnOppositeSides(Cross(q1, q2, p1), Cross(q1, q2, p2)) && AreOnOppositeSides(Cross(p1, p2, q1), Cross(p1, p2, q2));

        static bool AreOnOppositeSides(double a, double b) =>
            (a > Tolerances.Rounding && b < -Tolerances.Rounding) || (a < -Tolerances.Rounding && b > Tolerances.Rounding);
    }

    /// <summary>The polyline with a point added wherever it crosses an edge of the outlines.</summary>
    public static List<Vec2> CutAtCrossings(IReadOnlyList<Vec2> polyline, IReadOnlyCollection<IReadOnlyList<Vec2>> outlines)
    {
        var cut = new List<Vec2> { polyline[0] };
        for (int i = 0; i + 1 < polyline.Count; i++)
        {
            Vec2 from = polyline[i], to = polyline[i + 1];
            IEnumerable<double> crossings = outlines.SelectMany(o => o.Select((a, k) => FractionAtCrossing(from, to, a, o[(k + 1) % o.Count]))).OfType<double>().OrderBy(t => t);
            foreach (Vec2 p in crossings.Select(t => from + (to - from) * t).Append(to))
                if (Vec2.DistanceSquared(p, cut[^1]) > Tolerances.ZeroProduct) cut.Add(p);
        }
        return cut;
    }

    private static double? FractionAtCrossing(Vec2 from, Vec2 to, Vec2 edgeStart, Vec2 edgeEnd)
    {
        const double Tolerance = Tolerances.Rounding;
        Vec2 along = to - from, edge = edgeEnd - edgeStart;
        double determinant = along.Cross(edge);
        if (Math.Abs(determinant) < Tolerances.ZeroProduct) return null;
        double onSegment = (edgeStart - from).Cross(edge) / determinant, onEdge = (edgeStart - from).Cross(along) / determinant;
        return onSegment > Tolerance && onSegment < 1 - Tolerance && onEdge > -Tolerance && onEdge < 1 + Tolerance ? onSegment : null;
    }

    public static bool CrossesItself(IReadOnlyList<Vec2> polygon)
    {
        for (int i = 0; i < polygon.Count; i++)
            for (int j = i + 2; j < polygon.Count; j++)
                if (ProperCross(polygon[i], polygon[i + 1], polygon[j], polygon[(j + 1) % polygon.Count])) return true;
        return false;
    }

    public static bool InsideChord(IReadOnlyList<Vec2> polygon, int i, int j)
    {
        int n = polygon.Count;
        if (Loops.AreNeighbours(n, i, j)) return true;
        for (int k = 0; k < n; k++)
        {
            Vec2 a = polygon[k], b = polygon[(k + 1) % n];
            if (ProperCross(polygon[i], polygon[j], a, b) || (OnSegment(a, polygon[i], polygon[j]) && k != i && k != j)) return false;
        }
        return InsideOrOn(polygon, Vec2.Midpoint(polygon[i], polygon[j]));
    }

    /// <summary>Clips by the Sutherland-Hodgman method.</summary>
    public static List<Vec2> ClipConvex(IReadOnlyList<Vec2> polygon, IReadOnlyList<Vec2> clip)
    {
        const double Zero = Tolerances.ZeroProduct;
        List<Vec2> output = [.. polygon];
        for (int i = 0; i < clip.Count && output.Count > 0; i++)
        {
            Vec2 a = clip[i], b = clip[(i + 1) % clip.Count];
            List<Vec2> input = output;
            output = [];
            for (int j = 0; j < input.Count; j++)
            {
                Vec2 p = input[j], q = input[(j + 1) % input.Count];
                double sideOfP = Cross(a, b, p), sideOfQ = Cross(a, b, q);
                if (sideOfP >= -Zero) output.Add(p);
                if ((sideOfP > Zero && sideOfQ < -Zero) || (sideOfP < -Zero && sideOfQ > Zero)) output.Add(p + (q - p) * (sideOfP / (sideOfP - sideOfQ)));
            }
        }
        return [.. output.Where((p, i) => Vec2.DistanceSquared(p, output[(i + 1) % output.Count]) > Zero)];
    }

    /// <summary>Triangles of indices into the points. Collinear vertices are skipped.</summary>
    public static List<Triangle> EarClip(IReadOnlyList<Vec2> points)
    {
        const double Zero = Tolerances.ZeroProduct;
        List<int> remaining = [.. Enumerable.Range(0, points.Count)];
        var triangles = new List<Triangle>();
        while (remaining.Count > 3)
        {
            int ear = Loops.FirstIndex(remaining.Count, IsEar);
            if (ear >= 0) triangles.Add(Corner(ear));
            int cut = ear >= 0 ? ear : Loops.FirstIndex(remaining.Count, at => Math.Abs(Turn(Corner(at))) <= Zero);
            if (cut < 0)
            {
                // The polygon crosses itself, so no triangulation is right. A fan at least covers it.
                for (int k = 1; k + 1 < remaining.Count; k++) triangles.Add(new Triangle(remaining[0], remaining[k], remaining[k + 1]));
                return triangles;
            }
            remaining.RemoveAt(cut);
        }
        if (remaining.Count == 3 && Math.Abs(Turn(Corner(1))) > Zero) triangles.Add(Corner(1));
        return triangles;

        Triangle Corner(int at) => new(remaining[(at + remaining.Count - 1) % remaining.Count], remaining[at], remaining[(at + 1) % remaining.Count]);

        double Turn(Triangle corner) => Cross(points[corner.A], points[corner.B], points[corner.C]);

        bool IsEar(int at)
        {
            Triangle corner = Corner(at);
            if (Turn(corner) <= Zero) return false;
            Vec2 a = points[corner.A], b = points[corner.B], c = points[corner.C];
            foreach (int v in remaining)
                if (!corner.Contains(v) && Cross(a, b, points[v]) >= -Zero && Cross(b, c, points[v]) >= -Zero && Cross(c, a, points[v]) >= -Zero) return false;
            return true;
        }
    }
}
