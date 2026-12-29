using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Way that a bent polygon can fold, as triangles of indices into its points.</summary>
/// <param name="Bend">The sum of fold angle² × fold length.</param>
internal sealed record FoldOption(IReadOnlyList<Triangle> Triangles, IReadOnlyList<Edge> Folds, double Bend);

internal static class FoldSearch
{
    // The number of triangulations grows about fourfold with each vertex.
    private const int MaxSearchedVertices = 10;

    /// <summary>
    /// Every distinct way to fold a bent polygon that each pairing maps onto itself. Empty if the polygon has too many
    /// vertices to try them all.
    /// </summary>
    /// <param name="pairings">For each reflection that maps the polygon onto itself, the index that each index is mirrored to.</param>
    public static List<FoldOption> LeastBentFirst(IReadOnlyList<Vec3> points, IReadOnlyList<Vec2> outline, IReadOnlyList<int[]> pairings)
    {
        if (points.Count > MaxSearchedVertices) return [];
        var options = new List<FoldOption>();
        var optionWith = new Dictionary<string, int>();
        foreach (List<Triangle> triangles in Triangulations(outline))
        {
            if (triangles.Any(t => UnitNormal(points[t.A], points[t.B], points[t.C]) is null)) continue;
            FoldOption option = Folded(points, triangles);
            if (!pairings.All(p => MapsOntoItself(option.Folds, p))) continue;
            string folds = string.Join(",", option.Folds.OrderBy(e => e.Low).ThenBy(e => e.High));
            if (optionWith.TryAdd(folds, options.Count)) options.Add(option);
            else if (option.Bend < options[optionWith[folds]].Bend - Tolerances.Rounding) options[optionWith[folds]] = option;
        }
        return [.. options.OrderBy(o => o.Bend)];
    }

    public static List<(Edge Edge, double Cosine)> FoldsBetween(IReadOnlyList<Triangle> triangles, Func<int, Vec3> at, Func<Edge, bool> isBoundary)
    {
        var normals = new OrderedGroups<Edge, Vec3>();
        foreach (Triangle t in triangles)
        {
            if (UnitNormal(at(t.A), at(t.B), at(t.C)) is not { } normal) continue;
            foreach (Edge e in t.Edges)
                if (!isBoundary(e)) normals.Add(e, normal);
        }
        var folds = new List<(Edge, double)>();
        foreach (Edge e in normals.Keys)
            if (normals[e] is [var a, var b] && a.Dot(b) is var cosine && cosine < 1 - Tolerances.Unfolded) folds.Add((e, cosine));
        return folds;
    }

    private static FoldOption Folded(IReadOnlyList<Vec3> points, IReadOnlyList<Triangle> triangles)
    {
        List<(Edge Edge, double Cosine)> folds = FoldsBetween(triangles, i => points[i], e => Loops.AreNeighbours(points.Count, e.Low, e.High));
        double bend = 0;
        foreach (var (e, cosine) in folds) bend += Math.Pow(Math.Acos(Math.Max(-1, cosine)), 2) * (points[e.Low] - points[e.High]).Length;
        return new FoldOption(triangles, [.. folds.Select(f => f.Edge)], bend);
    }

    private static bool MapsOntoItself(IReadOnlyList<Edge> folds, int[] pairing) => folds.All(e => folds.Contains(new Edge(pairing[e.Low], pairing[e.High])));

    private static List<List<Triangle>> Triangulations(IReadOnlyList<Vec2> outline)
    {
        var found = new Dictionary<(int, int), List<List<Triangle>>>();
        return Between(0, outline.Count - 1);

        // The triangulations of the part of the polygon that a chord from i to j cuts off.
        List<List<Triangle>> Between(int i, int j)
        {
            if (j - i < 2) return [[]];
            if (found.TryGetValue((i, j), out var known)) return known;
            var all = new List<List<Triangle>>();
            for (int k = i + 1; k < j; k++)
            {
                if (!Polygon2.InsideChord(outline, i, k) || !Polygon2.InsideChord(outline, k, j)) continue;
                foreach (List<Triangle> before in Between(i, k))
                    foreach (List<Triangle> after in Between(k, j)) all.Add([.. before, .. after, new Triangle(i, k, j)]);
            }
            return found[(i, j)] = all;
        }
    }

    private static Vec3? UnitNormal(Vec3 a, Vec3 b, Vec3 c)
    {
        Vec3 normal = (b - a).Cross(c - a);
        double length = normal.Length;
        return length < Tolerances.SmallestArea ? null : normal / length;
    }
}
