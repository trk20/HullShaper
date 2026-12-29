using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

internal enum SplitBy
{
    AllShapes,

    /// <summary>Only lines that enclose part of the area, on their own or together with the faces' edges.</summary>
    EnclosingLines,
}

internal sealed class SplitPlan
{
    private readonly FacePlane _plane;
    private readonly List<int> _area;
    private readonly LineNetwork _network;
    private readonly Dictionary<int, (List<Edge> Pieces, List<int> Points)> _inFaces = [];

    private SplitPlan(IMesh mesh, List<int> area, List<Shape> shapes, SplitBy splitBy)
    {
        _plane = FacePlane.Of(mesh, area[0]);
        _area = area;
        _network = LineNetwork.Of(mesh, _plane, area, shapes, splitBy);
        foreach (int face in area)
        {
            List<Vec2> outline = _plane.Outline(mesh, face);
            List<Edge> pieces = [.. _network.Splitting.Where(p => Polygon2.InsideOrOn(outline, _network.Middle(p)))];
            List<int> points = [.. _network.LonePoints.Where(n => Polygon2.InsideOrOn(outline, _network.At(n)))];
            if (pieces.Count + points.Count > 0) _inFaces[face] = (pieces, points);
        }
    }

    public bool HasSplits => _network.UsedNodes.Any();

    public IEnumerable<Shape> LeftLoose => _network.Leftovers();

    public static SplitPlan? Of(IMesh mesh, MirrorMap mirror, List<int> area, List<Shape> shapes, SplitBy splitBy)
    {
        var plan = new SplitPlan(mesh, area, shapes, splitBy);
        var centrelines = new List<Shape>();
        foreach (int face in plan._inFaces.Keys)
            foreach (Reflection reflection in mirror.Reflections)
            {
                if (reflection.OnlyPlane is not { } plane) continue;
                if (!mirror.TryGetFacePartner(reflection, face, out int image) || image != face || !plan.NeedsHalves(face, reflection)) continue;
                if (Drawing.LineAlongPlane(mesh, face, mesh.Symmetry.Planes[plane]) is not { } centreline) return null;
                centrelines.Add(centreline);
            }
        return centrelines.Count == 0 ? plan : new SplitPlan(mesh, area, [.. shapes, .. centrelines], splitBy);
    }

    /// <param name="stayingLoose">Points and lines that the edges added around shapes avoid crossing.</param>
    public bool TryApply(MeshDraft draft, IReadOnlyList<Shape> stayingLoose)
    {
        List<(Vec2 A, Vec2 B)> loose =
        [
            .. stayingLoose.SelectMany(s => s.Kind == ShapeKind.Point ? [(A: s.Points[0], B: s.Points[0])] : s.Segments)
                .Select(s => (_plane.Project(s.A), _plane.Project(s.B))),
        ];
        Dictionary<int, int> vertices = _network.AddVertices(draft, _area);
        foreach (var (face, (pieces, points)) in _inFaces)
        {
            IReadOnlyList<int> outline = draft.Faces[face].Loop;
            List<Edge> edges = [.. pieces.Select(p => new Edge(vertices[p.Low], vertices[p.High]))];
            List<int> lonePoints = [.. points.Select(n => vertices[n])];
            // An edge across a sketch would cut the parts that the shape encloses later, so that is the last resort.
            if ((new FaceParts(draft, _plane, loose).Fill(outline, edges, lonePoints) ?? new FaceParts(draft, _plane, []).Fill(outline, edges, lonePoints)) is not { } parts) return false;
            draft.RemoveFace(face);
            foreach (List<int> loop in parts) draft.AddFace(loop);
        }
        return true;
    }

    /// <summary>A shape and its reflection inside the same face can only be joined to its outline symmetrically in separate halves.</summary>
    private bool NeedsHalves(int face, Reflection reflection)
    {
        var (pieces, points) = _inFaces[face];
        HashSet<Edge> closed = [.. PieceGraph.Closed(pieces, _network.IsOnOutline)];
        List<Edge> open = [.. pieces.Where(p => !closed.Contains(p))];
        List<List<Edge>> groups = PieceGraph.Groups(pieces, _network.IsOnOutline);
        // The edge between two shapes that lie along the plane has to be on the plane.
        bool joinsShapesAlongPlane = open.Count > 0 && groups.Count + points.Count > 1;
        return joinsShapesAlongPlane
            || open.Any(p => !_network.IsOnSymmetricLine(p, reflection))
            || points.Any(n => !_network.IsSymmetric([n], reflection))
            || groups.Any(g => PieceGraph.Nodes(g).Count(_network.IsOnOutline) <= 1 && !_network.IsSymmetric([.. PieceGraph.Nodes(g)], reflection));
    }
}
