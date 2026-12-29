using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Triangles that a face is drawn with, and the inner edges that it folds along if it is bent.</summary>
public sealed class FaceTriangulation(IReadOnlyList<Triangle> triangles, IReadOnlyList<Edge> folds)
{
    public IReadOnlyList<Triangle> Triangles { get; } = triangles;
    public IReadOnlyList<Edge> Folds { get; } = folds;
}

public sealed class MeshTriangulation
{
    private MeshTriangulation(IReadOnlyDictionary<int, FaceTriangulation> faces) => Faces = faces;

    public IReadOnlyDictionary<int, FaceTriangulation> Faces { get; }

    public static MeshTriangulation Of(BodyMesh mesh) => new(Triangulation.OfAll(mesh, MirrorMap.Of(mesh)));
}

internal readonly record struct FoldChoice(Fold Fold, IReadOnlyList<Edge> Folds, double Bend);

internal static class Triangulation
{
    public static IReadOnlyDictionary<int, FaceTriangulation> OfAll(IMesh mesh, MirrorMap mirror) => mesh.Faces.Keys.ToDictionary(f => f, f => Of(mesh, f, mirror));

    public static FaceTriangulation Of(IMesh mesh, int faceId, MirrorMap mirror)
    {
        int owner = mirror.FoldOwner(faceId);
        // Mirror partners copy the owner's triangles, so both sides fold alike.
        if (owner != faceId) return Mirrored(Of(mesh, owner, mirror), mirror, ReflectionBetween(mirror, faceId, owner));

        Face face = mesh.Faces[faceId];
        FacePlane plane = FacePlane.Of(mesh, faceId);
        if (face.Loop is [var a, var b, var c]) return new FaceTriangulation([new Triangle(a, b, c)], []);
        if (!plane.IsFlat && face.Loop.Count == 4) return FoldedQuad(face);
        List<Triangle> triangles = [.. IndexTriangles(mesh, faceId, face, plane, mirror).Select(t => new Triangle(face.Loop[t.A], face.Loop[t.B], face.Loop[t.C]))];
        if (plane.IsFlat) return new FaceTriangulation(triangles, []);
        var outline = new HashSet<Edge>(Loops.Edges(face.Loop));
        return new FaceTriangulation(triangles, [.. FoldSearch.FoldsBetween(triangles, v => mesh.Vertices[v], outline.Contains).Select(f => f.Edge)]);
    }

    private static FaceTriangulation FoldedQuad(Face face)
    {
        int a = face.Loop[0], b = face.Loop[1], c = face.Loop[2], d = face.Loop[3];
        return face.Fold.Flipped
            ? new FaceTriangulation([new Triangle(a, b, d), new Triangle(b, c, d)], [new Edge(b, d)])
            : new FaceTriangulation([new Triangle(a, b, c), new Triangle(a, c, d)], [new Edge(a, c)]);
    }

    /// <summary>Triangles of indices into the face's loop.</summary>
    private static IReadOnlyList<Triangle> IndexTriangles(IMesh mesh, int faceId, Face face, FacePlane plane, MirrorMap mirror)
    {
        List<Vec2> outline = plane.Outline(mesh, faceId);
        if (plane.IsFlat) return Polygon2.EarClip(outline);
        List<int[]> pairings = SelfPairings(mirror, faceId, face.Loop);
        List<FoldOption> options = FoldSearch.LeastBentFirst([.. face.Loop.Select(v => mesh.Vertices[v])], outline, pairings);
        if (options.Count > 0) return options[(face.Fold.Rank % options.Count + options.Count) % options.Count].Triangles;
        // Faces with too many vertices to search still fold symmetrically if the rungs of a ladder stay inside the outline.
        return pairings is [var pairing] && Ladder(pairing) is { } rungs && rungs.All(t => t.Edges.All(e => Polygon2.InsideChord(outline, e.Low, e.High)))
            ? rungs
            : Polygon2.EarClip(outline);
    }

    /// <summary>Least bent first. Empty if the face has too many vertices to try every way.</summary>
    public static IReadOnlyList<FoldChoice> FoldChoices(IMesh mesh, int faceId, MirrorMap mirror)
    {
        IReadOnlyList<int> loop = mesh.Faces[faceId].Loop;
        FacePlane plane = FacePlane.Of(mesh, faceId);
        if (plane.IsFlat || loop.Count < 4) return [];
        List<FoldOption> options = FoldSearch.LeastBentFirst([.. loop.Select(v => mesh.Vertices[v])], plane.Outline(mesh, faceId), SelfPairings(mirror, faceId, loop));
        return
        [
            .. options.Select((option, rank) => new FoldChoice(
                loop.Count == 4 ? new Fold(Flipped: option.Triangles.All(t => t.Contains(1) && t.Contains(3)), Rank: 0) : new Fold(Flipped: false, rank),
                [.. option.Folds.Select(e => new Edge(loop[e.Low], loop[e.High]))],
                option.Bend)),
        ];
    }

    private static Reflection ReflectionBetween(MirrorMap mirror, int face, int partner) =>
        mirror.Reflections.First(r => mirror.TryGetFacePartner(r, face, out int p) && p == partner);

    private static FaceTriangulation Mirrored(FaceTriangulation source, MirrorMap mirror, Reflection reflection)
    {
        int Image(int v) => mirror.TryGetPartner(reflection, v, out int p) ? p : v;
        return new FaceTriangulation(
            [.. source.Triangles.Select(t => reflection.ReversesOrientation
                ? new Triangle(Image(t.A), Image(t.C), Image(t.B))
                : new Triangle(Image(t.A), Image(t.B), Image(t.C)))],
            [.. source.Folds.Select(e => new Edge(Image(e.Low), Image(e.High)))]);
    }

    /// <summary>For each reflection that maps the face onto itself, the loop index that each loop index maps to.</summary>
    private static List<int[]> SelfPairings(MirrorMap mirror, int faceId, IReadOnlyList<int> loop)
    {
        var pairings = new List<int[]>();
        foreach (Reflection r in mirror.Reflections)
        {
            if (!mirror.TryGetFacePartner(r, faceId, out int partner) || partner != faceId) continue;
            int[] pairing = [.. loop.Select(v => mirror.TryGetPartner(r, v, out int p) ? Loops.IndexOf(loop, p) : -1)];
            if (pairing.All(i => i >= 0)) pairings.Add(pairing);
        }
        return pairings;
    }

    /// <summary>
    /// Triangulates a face that is its own mirror image, by joining each vertex to its mirror image with a rung. The quad
    /// between two rungs is symmetric, so it is flat, and the face only folds along the rungs.
    /// </summary>
    /// <param name="pairing">The loop index that each loop index is mirrored to.</param>
    private static List<Triangle>? Ladder(int[] pairing)
    {
        int n = pairing.Length;
        // Start at a vertex on the mirror plane, or else at an edge across it.
        int right = Loops.FirstIndex(n, i => pairing[i] == i), left = right;
        if (right < 0)
        {
            right = Loops.FirstIndex(n, i => pairing[i] == (i + 1) % n);
            if (right < 0) return null;
            left = (right + 1) % n;
        }
        var triangles = new List<Triangle>();
        while (left == right || (left + 1) % n != right)
        {
            int nextLeft = (left + 1) % n, nextRight = (right + n - 1) % n;
            if (pairing[nextLeft] != nextRight) return null; // the loop isn't paired up like a ladder
            if (right != left) triangles.Add(new Triangle(nextRight, right, left));
            if (nextLeft == nextRight) return triangles;
            triangles.Add(new Triangle(nextRight, left, nextLeft));
            left = nextLeft;
            right = nextRight;
        }
        return triangles;
    }
}
