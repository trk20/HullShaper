using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Splits faces by drawn shapes. A shape can lie across the faces of a flat area, and is cut into a piece for each of them.</summary>
internal static class Drawing
{
    public static EditResult Draw(BodyMesh mesh, int face, Shape shape)
    {
        if (!mesh.Faces.ContainsKey(face)) return Refusal.NoSuchFace;
        MirrorMap mirror = MirrorMap.Of(mesh);
        List<int> area = Topology.FlatAreaAround(mesh, face);
        List<Shape> shapes = [shape];
        var images = new List<(Reflection Reflection, int Face)>();
        foreach (Reflection r in mirror.Reflections)
        {
            if (!mirror.TryGetFacePartner(r, face, out int image)) continue;
            // An area that is its own mirror image takes the reflection beside the shape.
            if (image != face && !area.Contains(image)) images.Add((r, image));
            else if (shape.Reflected(r) is var reflected && !shapes.Any(reflected.HasSamePointsAs))
            {
                if (r.OnlyPlane is { } plane && shape.Crosses(mesh.Symmetry.Planes[plane])) return Refusal.ShapeNotSymmetric;
                shapes.Add(reflected);
            }
        }

        MeshDraft draft = mesh.ToDraft();
        if (SplitArea(draft, mirror, area, shapes) is { } refusal) return refusal;
        var drawnOn = new HashSet<int>(area);
        foreach (var (reflection, image) in images)
        {
            if (drawnOn.Contains(image) || !draft.Faces.ContainsKey(image)) continue;
            List<int> imageArea = Topology.FlatAreaAround(draft, image);
            drawnOn.UnionWith(imageArea);
            if (SplitArea(draft, mirror, imageArea, [.. shapes.Select(s => s.Reflected(reflection))]) is { } imageRefusal) return imageRefusal;
        }
        Folding.KeepFolds(mesh, draft);
        return Validation.Check(draft.ToMesh());
    }

    private static Refusal? SplitArea(MeshDraft draft, MirrorMap mirror, List<int> area, List<Shape> shapes)
    {
        if (shapes is [{ Kind: ShapeKind.Rectangle } rectangle]) return SplitByConvexOutline(draft, area, rectangle.Points);
        return shapes.All(LiesOnArea) ? SketchSplitting.SplitAlongShapes(draft, mirror, area, shapes) : Refusal.OffFlatArea;

        bool LiesOnArea(Shape shape) =>
            shape.Kind == ShapeKind.Rectangle ? PiecesUnder(draft, area, FacePlane.Of(draft, area[0]), shape.Points) is not null : Sketches.LiesOn(draft, area[0], shape);
    }

    public static Refusal? SplitFaceAlongPlane(MeshDraft draft, int face, MirrorPlane plane) =>
        LineAlongPlane(draft, face, plane) is { } line && SketchSplitting.SplitAlongShapes(draft, MirrorMap.Of(draft), [face], [line]) is null
            ? null
            : Refusal.CantSplitAlongMirror;

    public static Shape? LineAlongPlane(IMesh mesh, int face, MirrorPlane plane)
    {
        var crossings = new List<Vec3>();
        foreach (var (from, to) in Loops.DirectedEdges(mesh.Faces[face].Loop))
        {
            Vec3 a = mesh.Vertices[from], b = mesh.Vertices[to];
            if (plane.Contains(a)) crossings.Add(a);
            else if (plane.Side(a) * plane.Side(b) < 0)
                crossings.Add(Geometry3.Lerp(a, b, plane.SignedDistance(a) / (plane.SignedDistance(a) - plane.SignedDistance(b))).Rounded());
        }
        return crossings.Count == 2 ? Shape.Line(crossings) : null;
    }

    public static Refusal? SplitByConvexOutline(MeshDraft draft, List<int> area, IReadOnlyList<Vec3> corners)
    {
        FacePlane plane = FacePlane.Of(draft, area[0]);
        if (PiecesUnder(draft, area, plane, corners) is not { } pieces) return Refusal.OffFlatArea;
        return pieces.Where(p => !p.IsWholeFace).Select(p => SplitFace(draft, p.Face, plane, p.Piece)).FirstOrDefault(refusal => refusal is not null);
    }

    private static List<(int Face, List<Vec2> Piece, bool IsWholeFace)>? PiecesUnder(IMesh mesh, List<int> area, FacePlane plane, IReadOnlyList<Vec3> corners)
    {
        const double SameArea = 1e-7, SameTotal = 1e-6;
        List<Vec2> outline = [.. corners.Select(plane.Project)];
        if (Polygon2.SignedArea(outline) < 0) outline.Reverse();
        double total = Polygon2.SignedArea(outline), covered = 0;
        var pieces = new List<(int Face, List<Vec2> Piece, bool IsWholeFace)>();
        foreach (int face in area)
        {
            List<Vec2> faceOutline = plane.Outline(mesh, face), piece = Polygon2.ClipConvex(faceOutline, outline);
            double pieceArea = piece.Count >= 3 ? Math.Abs(Polygon2.SignedArea(piece)) : 0;
            if (pieceArea < Tolerances.SmallestArea) continue;
            covered += pieceArea;
            pieces.Add((face, piece, IsWholeFace: Math.Abs(pieceArea - Math.Abs(Polygon2.SignedArea(faceOutline))) <= SameArea));
        }
        // Part of the outline is off the area if the pieces don't add up to all of it.
        return Math.Abs(covered - total) <= SameTotal * Math.Max(1, total) ? pieces : null;
    }

    private static Refusal? SplitFace(MeshDraft draft, int face, FacePlane plane, List<Vec2> corners)
    {
        List<int> inner = [.. corners.Select(q => FindOrAddVertex(draft, face, plane, q))];
        double area = Polygon2.SignedArea(plane.Outline(draft, inner));
        if (inner.Distinct().Count() != inner.Count || Math.Abs(area) < Tolerances.SmallestArea) return Refusal.TooSmall;
        if (area < 0) inner.Reverse();
        if (new RingBuilder(draft, plane, obstacles: []).Around(draft.Faces[face].Loop, inner) is not { } ring) return Refusal.CantSplitFace;
        draft.RemoveFace(face);
        foreach (List<int> loop in ring.Append(inner)) draft.AddFace(loop);
        return null;
    }

    private static int FindOrAddVertex(MeshDraft draft, int face, FacePlane plane, Vec2 at)
    {
        IReadOnlyList<int> loop = draft.Faces[face].Loop;
        int corner = Loops.FirstIndex(loop.Count, i => plane.Project(draft, loop[i]).IsAt(at));
        if (corner >= 0) return loop[corner];
        Vec3 position = plane.Lift(at);
        int vertex = Topology.VertexAt(draft, position) ?? draft.AddVertex(position);
        foreach (var (from, to) in Loops.DirectedEdges(loop))
        {
            if (!Polygon2.OnSegment(at, plane.Project(draft, from), plane.Project(draft, to))) continue;
            Topology.InsertOnEdge(draft, from, to, vertex);
            break;
        }
        return vertex;
    }
}
