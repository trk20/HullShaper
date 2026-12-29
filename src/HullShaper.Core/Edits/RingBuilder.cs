using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Fills the space between a flat face's outline and shapes inside it with faces, by joining the shapes to the outline with edges.</summary>
/// <param name="obstacles">Segments that the edges don't cross.</param>
internal sealed class RingBuilder(IMesh mesh, FacePlane plane, IReadOnlyList<(Vec2 A, Vec2 B)> obstacles)
{
    private const double SharedVertexPenalty = 1e6, HiddenPenalty = 1e4, AngleTolerance = Tolerances.Rounding;

    /// <summary>
    /// Faces around a single shape. Each outline vertex joins a shape vertex, chosen so that the edges don't cross and are
    /// short in total. Outline vertices that see no shape vertex aren't joined, so the faces beside them merge.
    /// </summary>
    /// <param name="inner">The shape's vertices, counter-clockwise. A line goes along its vertices and back.</param>
    public List<List<int>>? Around(IReadOnlyList<int> outline, IReadOnlyList<int> inner)
    {
        bool[,] joinable = Joinable(outline, inner);
        List<Join> joins = [.. CheapestJoins(outline, inner, joinable).Where(j => joinable[j.OutlineIndex, j.InnerIndex % inner.Count])];
        if (joins.Count == 0 || AnyCross(outline, inner, joins)) return null;
        // From the last join the faces go on to the first, a whole turn further along both loops.
        joins.Add(new Join(joins[0].OutlineIndex + outline.Count, joins[0].InnerIndex + inner.Count));

        var faces = new List<List<int>>();
        foreach (var (from, to) in joins.Zip(joins.Skip(1), (from, to) => (from, to)))
        {
            List<int> face = Loops.WithoutConsecutiveRepeats(
            [
                .. Enumerable.Range(from.OutlineIndex, to.OutlineIndex - from.OutlineIndex + 1).Select(i => At(outline, i)),
                .. Enumerable.Range(from.InnerIndex, to.InnerIndex - from.InnerIndex + 1).Reverse().Select(i => At(inner, i)),
            ]);
            if (face.Count < 3 || Math.Abs(Area(face)) < Tolerances.SmallestArea) continue;
            if (SplitWhereItRepeats(face) is not { } simple || simple.Any(f => Area(f) <= 0)) return null;
            faces.AddRange(simple);
        }
        return faces;
    }

    /// <summary>
    /// Faces around all of the shapes at once. The shapes are joined to the outline and to each other by the shortest edges
    /// that fit, so this works where the shapes are in the way of a ring.
    /// </summary>
    public List<List<int>>? AroundAll(IReadOnlyList<int> outline, IReadOnlyList<List<int>> inners)
    {
        IReadOnlyList<int> loop = outline;
        // Seen from the space around it, a shape's outline runs the other way.
        List<List<int>> left = [.. inners.Select(i => Enumerable.Reverse(i).ToList())];
        while (left.Count > 0)
        {
            if (ShortestBridge(loop, left) is not var (shape, at, start)) return null;
            loop = Loops.WithoutConsecutiveRepeats([.. loop.Take(at + 1), .. shape.Skip(start), .. shape.Take(start + 1), .. loop.Skip(at)]);
            left.Remove(shape);
        }
        return SplitWhereItRepeats(loop) is { } simple && simple.All(f => Area(f) > 0) ? simple : null;
    }

    /// <summary>A single vertex gives a segment without length.</summary>
    public static IEnumerable<(Vec2 A, Vec2 B)> Segments(IMesh mesh, FacePlane plane, IReadOnlyList<int> loop) =>
        Loops.DirectedEdges(loop).Select(e => (plane.Project(mesh, e.From), plane.Project(mesh, e.To)));

    /// <summary>Tiny cost that is the same for mirrored positions, so equally near vertices are chosen the same way on both sides of a plane.</summary>
    public static double TieBreak(Symmetry symmetry, Vec3 p)
    {
        foreach (MirrorPlane plane in symmetry.Planes) p = p.With(plane.Axis, Math.Abs(plane.SignedDistance(p)));
        return p.Dot(new Vec3(1.0e-7, 1.7e-7, 2.9e-7));
    }

    /// <summary>Edge from an outline vertex to a shape vertex. The indices go on past the end of a loop into another turn around it.</summary>
    private readonly record struct Join(int OutlineIndex, int InnerIndex);

    private static int At(IReadOnlyList<int> loop, int index) => loop[index % loop.Count];

    private Vec2 Projected(int vertex) => plane.Project(mesh, vertex);

    private double Area(IReadOnlyList<int> loop) => Polygon2.SignedArea(plane.Outline(mesh, loop));

    private bool AnyCross(IReadOnlyList<int> outline, IReadOnlyList<int> inner, List<Join> joins)
    {
        List<(Vec2 A, Vec2 B)> edges = [.. joins.Select(j => (Projected(outline[j.OutlineIndex]), Projected(At(inner, j.InnerIndex))))];
        return edges.Where((e, i) => edges.Skip(i + 1).Any(f => Polygon2.ProperCross(e.A, e.B, f.A, f.B))).Any();
    }

    private (List<int> Shape, int LoopIndex, int ShapeIndex)? ShortestBridge(IReadOnlyList<int> loop, List<List<int>> shapes)
    {
        List<(Vec2 A, Vec2 B)> edges = [.. Segments(mesh, plane, loop), .. shapes.SelectMany(s => Segments(mesh, plane, s)), .. obstacles];
        return (from shape in shapes
                from i in Enumerable.Range(0, loop.Count)
                from j in Enumerable.Range(0, shape.Count)
                where loop[i] == shape[j]
                    ? LeadsInside(loop, i, At(shape, j + 1))
                    : LeadsInside(loop, i, shape[j]) && LeadsInside(shape, j, loop[i]) && IsClear(edges, Projected(loop[i]), Projected(shape[j]))
                orderby LengthWithTieBreak(loop[i], shape[j])
                select ((List<int>, int, int)?)(shape, i, j)).FirstOrDefault();
    }

    /// <summary>
    /// Cuts a loop into loops that pass through each vertex once. A loop repeats vertices when it goes around the end of a
    /// line that no outline vertex joins.
    /// </summary>
    private List<List<int>>? SplitWhereItRepeats(IReadOnlyList<int> loop)
    {
        int n = loop.Count;
        List<(int First, int Second)> repeats = [.. from i in Enumerable.Range(0, n) from j in Enumerable.Range(i + 1, n - i - 1) where loop[i] == loop[j] select (i, j)];
        if (repeats.Count == 0) return [[.. loop]];
        List<(Vec2 A, Vec2 B)> edges = [.. Segments(mesh, plane, loop), .. obstacles];
        (int I, int J)? shortest =
            (from i in Enumerable.Range(0, n)
             from j in Enumerable.Range(i + 1, n - i - 1)
             where loop[i] != loop[j] && Separates(i, j) && LeadsInside(loop, i, loop[j]) && LeadsInside(loop, j, loop[i]) && IsClear(edges, Projected(loop[i]), Projected(loop[j]))
             orderby LengthWithTieBreak(loop[i], loop[j])
             select ((int, int)?)(i, j)).FirstOrDefault();
        if (shortest is not var (from, to)) return null;
        var (between, around) = Loops.Split(loop, from, to);
        return SplitWhereItRepeats(between) is { } one && SplitWhereItRepeats(around) is { } other ? [.. one, .. other] : null;

        // A cut only helps if it leaves a repeated vertex on both sides of it.
        bool Separates(int i, int j)
        {
            return repeats.Any(r => IsBetween(r.First) != IsBetween(r.Second) && !IsEnd(r.First) && !IsEnd(r.Second));

            bool IsBetween(int k) => k > i && k < j;
            bool IsEnd(int k) => k == i || k == j;
        }
    }

    private bool LeadsInside(IReadOnlyList<int> loop, int from, int to)
    {
        if (loop.Count == 1) return true;
        Vec2 centre = Projected(loop[from]), after = Projected(At(loop, from + 1)), before = Projected(At(loop, from + loop.Count - 1));
        double inside = Turn(centre, after, before), turn = Turn(centre, after, Projected(to));
        return turn > AngleTolerance && (inside < AngleTolerance || turn < inside - AngleTolerance);
    }

    private double LengthWithTieBreak(int a, int b) =>
        (mesh.Vertices[a] - mesh.Vertices[b]).Length + TieBreak(mesh.Symmetry, mesh.Vertices[a]) + TieBreak(mesh.Symmetry, mesh.Vertices[b]);

    private static bool IsClear(List<(Vec2 A, Vec2 B)> segments, Vec2 a, Vec2 b) =>
        !segments.Any(s => Polygon2.ProperCross(a, b, s.A, s.B) || Polygon2.OnSegment(s.A, a, b) || Polygon2.OnSegment(s.B, a, b));

    private bool[,] Joinable(IReadOnlyList<int> outline, IReadOnlyList<int> inner)
    {
        List<Vec2> outlinePoints = plane.Outline(mesh, outline), innerPoints = plane.Outline(mesh, inner);
        List<(Vec2 A, Vec2 B)> edges = [.. Segments(mesh, plane, outline), .. Segments(mesh, plane, inner), .. obstacles];
        List<MirrorPlane> planesOfShape = [.. mesh.Symmetry.Planes.Where(p => inner.All(v => inner.Any(w => p.Reflect(mesh.Vertices[v]).IsAt(mesh.Vertices[w]))))];

        var joinable = new bool[outline.Count, inner.Count];
        for (int i = 0; i < outline.Count; i++)
            for (int j = 0; j < inner.Count; j++)
                joinable[i, j] = CanJoin(outline[i], j);
        return joinable;

        bool CanJoin(int from, int innerIndex)
        {
            int to = inner[innerIndex];
            if (from == to) return true;
            if (!IsOnOuterSide(from, innerIndex)) return false;
            // Keeps the ring symmetric when the shape is.
            if (planesOfShape.Any(p => p.Contains(mesh.Vertices[from]) && !p.Contains(mesh.Vertices[to]))) return false;
            if (!IsClear(edges, Projected(from), Projected(to))) return false;
            Vec2 middle = Vec2.Midpoint(Projected(from), Projected(to));
            return Polygon2.InsideOrOn(outlinePoints, middle) && (Loops.AreAdjacent(inner, from, to) || !Polygon2.InsideOrOn(innerPoints, middle));
        }

        // A line's vertices come up on the way along it and on the way back, and each time only one side of the line can be joined.
        bool IsOnOuterSide(int from, int innerIndex)
        {
            Vec2 centre = innerPoints[innerIndex], before = innerPoints[(innerIndex + inner.Count - 1) % inner.Count], after = innerPoints[(innerIndex + 1) % inner.Count];
            double outside = Turn(centre, before, after), turn = Turn(centre, before, Projected(from));
            return outside < AngleTolerance || turn <= outside + AngleTolerance;
        }
    }

    /// <summary>Angle from one point to another around a centre, counter-clockwise from 0 to a full turn.</summary>
    private static double Turn(Vec2 centre, Vec2 from, Vec2 to)
    {
        Vec2 a = from - centre, b = to - centre;
        return (Math.Atan2(b.Y, b.X) - Math.Atan2(a.Y, a.X) + 4 * Math.PI) % (2 * Math.PI);
    }

    /// <summary>
    /// Joins each outline vertex to a shape vertex at the lowest total cost, by dynamic programming. The shape indices
    /// never go down from an outline vertex to the next and go around the shape once at most, so the joins don't cross.
    /// </summary>
    private List<Join> CheapestJoins(IReadOnlyList<int> outline, IReadOnlyList<int> inner, bool[,] joinable)
    {
        double[] tieBreaks = [.. inner.Select(v => TieBreak(mesh.Symmetry, mesh.Vertices[v]))];
        double lowestCost = double.PositiveInfinity;
        List<Join> cheapest = [];
        for (int firstInner = 0; firstInner < inner.Count; firstInner++)
        {
            // The cost of the joins so far, by how many steps past firstInner the latest one is.
            double[] costs = [.. Enumerable.Repeat(double.PositiveInfinity, inner.Count + 1)];
            costs[0] = Cost(0, firstInner);
            var cameFrom = new List<int[]>();
            for (int i = 1; i < outline.Count; i++)
            {
                double[] nextCosts = new double[costs.Length];
                int[] previousSteps = new int[costs.Length];
                int cheapestSoFar = 0;
                for (int steps = 0; steps < costs.Length; steps++)
                {
                    if (costs[steps] < costs[cheapestSoFar]) cheapestSoFar = steps;
                    nextCosts[steps] = costs[cheapestSoFar] + Cost(i, firstInner + steps);
                    previousSteps[steps] = cheapestSoFar;
                }
                costs = nextCosts;
                cameFrom.Add(previousSteps);
            }
            int last = Array.IndexOf(costs, costs.Min());
            if (costs[last] >= lowestCost) continue;
            lowestCost = costs[last];
            cheapest = Traced(firstInner, cameFrom, last);
        }
        return cheapest;

        double Cost(int outlineIndex, int innerIndex)
        {
            int from = outline[outlineIndex], j = innerIndex % inner.Count;
            return (mesh.Vertices[from] - mesh.Vertices[inner[j]]).Length + tieBreaks[j]
                + (inner[j] != from && inner.Contains(from) ? SharedVertexPenalty : 0)
                + (joinable[outlineIndex, j] ? 0 : HiddenPenalty);
        }

        static List<Join> Traced(int firstInner, List<int[]> cameFrom, int last)
        {
            List<Join> joins = [new Join(cameFrom.Count, firstInner + last)];
            for (int i = cameFrom.Count - 1; i >= 0; i--)
            {
                last = cameFrom[i][last];
                joins.Add(new Join(i, firstInner + last));
            }
            joins.Reverse();
            return joins;
        }
    }
}
