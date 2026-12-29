using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Points and lines on a flat area, with the lines cut into pieces wherever they meet each other or an edge. The points
/// and the ends of the pieces are nodes. Every edge of the area's faces counts as outline.
/// </summary>
internal sealed class LineNetwork
{
    private readonly FacePlane _plane;
    private readonly List<Shape> _shapes;
    private readonly List<Vec3> _nodes = [];
    private readonly List<(Vec2 A, Vec2 B)> _outlineEdges;
    private readonly HashSet<int> _onOutline;

    private readonly List<List<int>> _nodesAlongShapes;
    private readonly HashSet<int> _usedShapes;
    private readonly HashSet<Edge> _isSplitting;

    private LineNetwork(FacePlane plane, List<(Vec3 A, Vec3 B)> edges, List<Shape> shapes, SplitBy splitBy)
    {
        _plane = plane;
        _shapes = shapes;
        _outlineEdges = [.. edges.Select(e => (plane.Project(e.A), plane.Project(e.B)))];
        List<Vec3> points = [.. shapes.Where(s => s.Kind == ShapeKind.Point).Select(s => s.Points[0])];
        List<(Vec3 A, Vec3 B)> segments = [.. edges, .. shapes.SelectMany(l => l.Segments)];
        _nodesAlongShapes = [.. shapes.Select(s => Chain(s, segments, points))];
        _onOutline = [.. Enumerable.Range(0, _nodes.Count).Where(n => IsAtOutline(At(n)))];

        var shapesByPiece = new OrderedGroups<Edge, int>();
        for (int shape = 0; shape < shapes.Count; shape++)
            foreach (Edge piece in Pieces(shape)) shapesByPiece.Add(piece, shape);
        List<Edge> inside = [.. shapesByPiece.Keys.Where(p => !IsAtOutline(Middle(p)))];
        if (splitBy == SplitBy.EnclosingLines)
        {
            HashSet<Edge> closed = [.. PieceGraph.Closed(inside, IsOnOutline)];
            _usedShapes = EnclosingLines(shapesByPiece, inside, closed);
            inside = [.. inside.Where(closed.Contains)];
        }
        else _usedShapes = [.. Enumerable.Range(0, shapes.Count)];
        Splitting = [.. inside.Where(p => shapesByPiece[p].Any(_usedShapes.Contains))];
        _isSplitting = [.. Splitting];
    }

    /// <summary>The pieces that split the area and aren't edges already.</summary>
    public IReadOnlyList<Edge> Splitting { get; }

    /// <summary>The points that no line and no edge goes through.</summary>
    public IEnumerable<int> LonePoints
    {
        get
        {
            HashSet<int> onLines = [.. PieceGraph.Nodes(Splitting)];
            return _usedShapes.Where(s => _shapes[s].Kind == ShapeKind.Point).Select(s => _nodesAlongShapes[s][0]).Where(n => !IsOnOutline(n) && !onLines.Contains(n)).Distinct();
        }
    }

    /// <summary>The nodes that have to become vertices, including the ends of lines that run along an edge.</summary>
    public IEnumerable<int> UsedNodes =>
        _usedShapes.SelectMany(s => _shapes[s].Kind == ShapeKind.Point ? _nodesAlongShapes[s] : PieceGraph.Nodes(Pieces(s).Where(IsUsed))).Distinct().OrderBy(n => n);

    public static LineNetwork Of(IMesh mesh, FacePlane plane, List<int> area, List<Shape> shapes, SplitBy splitBy)
    {
        IEnumerable<Edge> edges = area.SelectMany(f => Loops.Edges(mesh.Faces[f].Loop)).Distinct();
        return new LineNetwork(plane, [.. edges.Select(e => (mesh.Vertices[e.Low], mesh.Vertices[e.High]))], shapes, splitBy);
    }

    public Vec2 At(int node) => _plane.Project(_nodes[node]);

    public Vec2 Middle(Edge piece) => Vec2.Midpoint(At(piece.Low), At(piece.High));

    public bool IsOnOutline(int node) => _onOutline.Contains(node);

    public bool IsSymmetric(IReadOnlyList<int> nodes, Reflection reflection) =>
        nodes.All(n => nodes.Any(m => IsSameNode(reflection.Apply(_nodes[n]), _nodes[m])));

    public bool IsOnSymmetricLine(Edge piece, Reflection reflection) =>
        Enumerable.Range(0, _shapes.Count).Any(s => _shapes[s].IsSymmetric(reflection) && Pieces(s).Contains(piece));

    public IEnumerable<Shape> Leftovers() => _shapes.SelectMany((shape, i) =>
    {
        List<int> chain = _nodesAlongShapes[i];
        return _usedShapes.Contains(i) ? shape.PartsBetween([.. chain.Select(n => _nodes[n])], k => !IsUsed(new Edge(chain[k], chain[k + 1]))) : [shape];
    });

    /// <returns>Node -> vertex.</returns>
    public Dictionary<int, int> AddVertices(MeshDraft draft, List<int> area)
    {
        var vertices = new Dictionary<int, int>();
        foreach (int node in UsedNodes)
        {
            Vec2 at = At(node);
            List<(int From, int To)> edges = [.. area.SelectMany(f => Loops.DirectedEdges(draft.Faces[f].Loop))];
            int existing = edges.FindIndex(e => Projected(e.From).IsAt(at));
            if (existing >= 0)
            {
                vertices[node] = edges[existing].From;
                continue;
            }
            vertices[node] = draft.AddVertex(_nodes[node]);
            int under = edges.FindIndex(e => Polygon2.OnSegment(at, Projected(e.From), Projected(e.To)));
            if (under >= 0) Topology.InsertOnEdge(draft, edges[under].From, edges[under].To, vertices[node]);
        }
        return vertices;

        Vec2 Projected(int vertex) => _plane.Project(draft, vertex);
    }

    private static bool IsSameNode(Vec3 p, Vec3 q) => (p - q).Length < Tolerances.OnFace;

    private bool IsUsed(Edge piece) => _isSplitting.Contains(piece) || IsAtOutline(Middle(piece));

    private bool IsAtOutline(Vec2 q) => _outlineEdges.Any(e => e.A.IsAt(q) || e.B.IsAt(q) || Polygon2.OnSegment(q, e.A, e.B));

    private IEnumerable<Edge> Pieces(int shape) => _nodesAlongShapes[shape].Zip(_nodesAlongShapes[shape].Skip(1), (a, b) => new Edge(a, b));

    private int FindOrAddNode(Vec3 p)
    {
        int existing = _nodes.FindIndex(q => IsSameNode(p, q));
        if (existing >= 0) return existing;
        _nodes.Add(p.Rounded());
        return _nodes.Count - 1;
    }

    private List<int> Chain(Shape shape, List<(Vec3 A, Vec3 B)> segments, List<Vec3> points)
    {
        var chain = new List<int> { FindOrAddNode(shape.Points[0]) };
        foreach (var (from, to) in shape.Segments)
            foreach (int node in Cuts(from, to, segments, points).Append(to).OrderBy(p => (p - from).Length).Select(FindOrAddNode))
                if (node != chain[^1]) chain.Add(node);
        return chain;
    }

    /// <summary>The points inside a segment where something else meets or crosses it.</summary>
    private IEnumerable<Vec3> Cuts(Vec3 from, Vec3 to, List<(Vec3 A, Vec3 B)> segments, List<Vec3> points)
    {
        Vec2 start = _plane.Project(from), end = _plane.Project(to);
        foreach (Vec3 p in points.Concat(segments.SelectMany(s => new[] { s.A, s.B })))
            if (Polygon2.OnSegment(_plane.Project(p), start, end)) yield return p;
        foreach (var (a, b) in segments.Select(s => (_plane.Project(s.A), _plane.Project(s.B))))
        {
            if (!Polygon2.ProperCross(start, end, a, b)) continue;
            double startSide = Polygon2.Cross(a, b, start), endSide = Polygon2.Cross(a, b, end);
            yield return Geometry3.Lerp(from, to, startSide / (startSide - endSide));
        }
    }

    /// <summary>The lines that enclose something together with other lines, or alone from outline to outline.</summary>
    private HashSet<int> EnclosingLines(OrderedGroups<Edge, int> shapesByPiece, List<Edge> inside, HashSet<Edge> closed)
    {
        HashSet<Edge> open = [.. inside.Where(p => !closed.Contains(p))];
        HashSet<int> enclosing = [.. Enumerable.Range(0, _shapes.Count).Where(s => _shapes[s].Kind == ShapeKind.Line && !Pieces(s).Any(open.Contains))];
        foreach (List<Edge> group in PieceGraph.Groups(closed, IsOnOutline))
        {
            List<int> lines = [.. group.SelectMany(p => shapesByPiece[p]).Distinct()];
            if (lines.Count > 1) enclosing.UnionWith(lines);
        }
        return enclosing;
    }
}
