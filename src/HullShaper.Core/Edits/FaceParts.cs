using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Loops that fill a face around points and lines on it. Each part that the lines enclose is a single face, and edges are
/// added out to the outline only around what doesn't reach it.
/// </summary>
/// <param name="obstacles">Segments that the edges added around shapes don't cross.</param>
internal sealed class FaceParts(IMesh mesh, FacePlane plane, IReadOnlyList<(Vec2 A, Vec2 B)> obstacles)
{
    public List<List<int>>? Fill(IReadOnlyList<int> outline, List<Edge> pieces, List<int> points)
    {
        List<Edge> closed = [.. PieceGraph.Closed(pieces, outline.Contains)];
        HashSet<Edge> across =
        [
            .. PieceGraph.Groups(PieceGraph.WithoutPendants(closed, outline.Contains), outline.Contains)
                .Where(g => PieceGraph.Nodes(g).Count(outline.Contains) > 1).SelectMany(g => g),
        ];
        return across.Count > 0
            ? FillEach(TracedLoops([.. Loops.DirectedEdges(outline), .. BothWays(across)]), [.. pieces.Where(p => !across.Contains(p))], points)
            : FillAround(outline, pieces, closed, points);
    }

    private List<List<int>>? FillEach(List<List<int>> cells, List<Edge> pieces, List<int> points)
    {
        var parts = new List<List<int>>();
        foreach (List<int> cell in cells)
        {
            if (!IsSimple(cell) || Area(cell) <= 0) return null;
            List<Vec2> outline = plane.Outline(mesh, cell);
            if (Fill(cell, [.. pieces.Where(p => IsInside(p, outline))], [.. points.Where(v => IsInside(v, outline))]) is not { } filled) return null;
            parts.AddRange(filled);
        }
        return parts;
    }

    /// <summary>Needs pieces that each touch the outline at a single point at most.</summary>
    private List<List<int>>? FillAround(IReadOnlyList<int> outline, List<Edge> pieces, List<Edge> closed, List<int> points)
    {
        List<List<int>> enclosed = OutermostEnclosed(outline, closed);
        HashSet<Edge> rims = [.. enclosed.SelectMany(Loops.Edges)];
        if (Holes(outline, pieces, points, enclosed, rims) is not { } holes) return null;
        if (FillEach(enclosed, [.. pieces.Where(p => !rims.Contains(p))], points) is not { } inside || FillBetween(outline, holes) is not { } around) return null;
        return [.. inside, .. around];
    }

    private List<List<int>> OutermostEnclosed(IReadOnlyList<int> outline, List<Edge> closed)
    {
        // A loop's area is positive when it goes around a part from inside. Around the outside of a group it is negative, or zero if the group encloses nothing.
        List<List<List<int>>> partsByGroup = [.. PieceGraph.Groups(closed, outline.Contains).Select(g =>
            TracedLoops([.. BothWays(g)]).Where(l => Area(l) > Tolerances.SmallestArea).ToList())];
        // Loops of the same group lie side by side, so only another group's loop can be around a loop.
        return [.. partsByGroup.Where(parts => !partsByGroup.Any(others => others != parts && others.Any(o => IsInside(parts[0], plane.Outline(mesh, o))))).SelectMany(parts => parts)];
    }

    /// <summary>The outlines, seen from inside, of what the space next to the face's outline goes around.</summary>
    private List<List<int>>? Holes(IReadOnlyList<int> outline, List<Edge> pieces, List<int> points, List<List<int>> enclosed, HashSet<Edge> rims)
    {
        List<List<Vec2>> covered = [.. enclosed.Select(l => plane.Outline(mesh, l))];
        var holes = new List<List<int>>();
        foreach (List<Edge> group in PieceGraph.Groups(pieces.Where(p => rims.Contains(p) || !covered.Any(o => IsInside(p, o))), outline.Contains))
        {
            if (TracedLoops([.. BothWays(group)]).Where(l => Area(l) <= Tolerances.SmallestArea).ToList() is not [var outside]) return null;
            holes.Add([.. Enumerable.Reverse(outside)]);
        }
        holes.AddRange(points.Where(v => !covered.Any(o => IsInside(v, o))).Select(v => new List<int> { v }));
        // The order decides which hole gets its edges first, so it has to be the same on both sides of a mirror plane.
        return [.. holes.OrderBy(h => h.Average(v => RingBuilder.TieBreak(mesh.Symmetry, mesh.Vertices[v])))];
    }

    private List<List<int>>? FillBetween(IReadOnlyList<int> outline, List<List<int>> holes) =>
        holes.Count == 0 ? [[.. outline]] : RingsAround(outline, holes) ?? new RingBuilder(mesh, plane, obstacles).AroundAll(outline, holes);

    /// <summary>A ring around the first hole, with the other holes filled around in whichever faces of the ring they are in.</summary>
    private List<List<int>>? RingsAround(IReadOnlyList<int> outline, List<List<int>> holes)
    {
        List<List<int>> others = [.. holes.Skip(1)];
        var builder = new RingBuilder(mesh, plane, [.. others.SelectMany(h => RingBuilder.Segments(mesh, plane, h)), .. obstacles]);
        if (builder.Around(outline, holes[0]) is not { } ring) return null;
        var parts = new List<List<int>>();
        foreach (List<int> part in ring)
        {
            List<Vec2> partOutline = plane.Outline(mesh, part);
            if (FillBetween(part, [.. others.Where(h => IsInside(h, partOutline))]) is not { } filled) return null;
            parts.AddRange(filled);
        }
        return parts;
    }

    private double Area(List<int> loop) => Polygon2.SignedArea(plane.Outline(mesh, loop));

    private static bool IsSimple(List<int> loop) => loop.Count >= 3 && loop.Distinct().Count() == loop.Count;

    private bool IsInside(int vertex, List<Vec2> outline) => Polygon2.InsideOrOn(outline, plane.Project(mesh, vertex));

    private bool IsInside(Edge piece, List<Vec2> outline) => Polygon2.InsideOrOn(outline, Vec2.Midpoint(plane.Project(mesh, piece.Low), plane.Project(mesh, piece.High)));

    private bool IsInside(List<int> loop, List<Vec2> outline) => IsInside(new Edge(loop[0], loop[^1]), outline);

    private static IEnumerable<(int From, int To)> BothWays(IEnumerable<Edge> pieces) => pieces.SelectMany(p => new[] { (p.Low, p.High), (p.High, p.Low) });

    /// <summary>Follows each edge to the next one clockwise from it, which keeps to the outline of the part on its left.</summary>
    private List<List<int>> TracedLoops(List<(int From, int To)> edges)
    {
        ILookup<int, int> onward = edges.ToLookup(e => e.From, e => e.To);
        var used = new HashSet<(int, int)>();
        var loops = new List<List<int>>();
        foreach (var start in edges)
        {
            var loop = new List<int>();
            for (var edge = start; used.Add(edge); edge = (edge.To, Next(edge))) loop.Add(edge.From);
            if (loop.Count > 0) loops.Add(loop);
        }
        return loops;

        int Next((int From, int To) edge)
        {
            double back = Direction(edge.To, edge.From);
            return onward[edge.To].OrderBy(v => v == edge.From ? 2 * Math.PI : (back - Direction(edge.To, v) + 4 * Math.PI) % (2 * Math.PI)).First();
        }

        double Direction(int from, int to)
        {
            Vec2 d = plane.Project(mesh, to) - plane.Project(mesh, from);
            return Math.Atan2(d.Y, d.X);
        }
    }
}
