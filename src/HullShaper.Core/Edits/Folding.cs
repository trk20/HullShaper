using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Chord across a face between two of its vertices that aren't neighbours, such as one of its fold lines.</summary>
public readonly record struct Chord(Edge Ends, int Face);

internal static class Folding
{
    // Refolding runs while the player drags, and a face with ten vertices can fold in over a thousand ways.
    private const int MaxRefoldsTried = 16, MaxFlipsTried = 64;

    public static EditResult MakeEdges(BodyMesh mesh, IEnumerable<Chord> chords)
    {
        MirrorMap mirror = MirrorMap.Of(mesh);
        IReadOnlyDictionary<int, FaceTriangulation> shown = Triangulation.OfAll(mesh, mirror);
        MeshDraft draft = mesh.ToDraft();
        var pieces = new OrderedGroups<int, int>();
        foreach (Chord chord in chords.SelectMany(c => WithPartners(mirror, c)).Distinct().Where(c => mesh.Faces.ContainsKey(c.Face)))
        {
            List<int> candidates = pieces.Keys.Contains(chord.Face) ? [.. pieces[chord.Face]] : [chord.Face];
            foreach (int piece in candidates)
            {
                IReadOnlyList<int> loop = draft.Faces[piece].Loop;
                int i = Loops.IndexOf(loop, chord.Ends.Low), j = Loops.IndexOf(loop, chord.Ends.High);
                if (i < 0 || j < 0 || i == j || Loops.AreNeighbours(loop.Count, i, j)) continue;
                var (between, around) = Loops.Split(loop, i, j);
                draft.SetLoop(piece, between);
                draft.SetFold(piece, default);
                if (!pieces.Keys.Contains(chord.Face)) pieces.Add(chord.Face, piece);
                pieces.Add(chord.Face, draft.AddFace(around));
                break;
            }
        }
        if (pieces.Keys.Count == 0) return Refusal.NoFoldLine;

        foreach (int face in pieces.Keys)
            foreach (int piece in pieces[face])
                if (draft.Faces[piece].Loop is [var a, var b, var c, var d] && !FacePlane.Of(draft, piece).IsFlat)
                    // Keeps the fold that was shown before, so nothing jumps.
                    draft.SetFold(piece, new Fold(Flipped: Shows(face, b, d) && !Shows(face, a, c), Rank: 0));
        return Validation.Check(draft.ToMesh());

        bool Shows(int face, int one, int other) => shown[face].Triangles.Any(t => t.Contains(one) && t.Contains(other));
    }

    private static IEnumerable<Chord> WithPartners(MirrorMap mirror, Chord chord)
    {
        yield return chord;
        foreach (Reflection r in mirror.Reflections)
            if (mirror.TryGetPartner(r, chord.Ends.Low, out int a) && mirror.TryGetPartner(r, chord.Ends.High, out int b) && mirror.TryGetFacePartner(r, chord.Face, out int face))
                yield return new Chord(new Edge(a, b), face);
    }

    /// <summary>
    /// Fold the bent faces that have gained vertices on their edges the way they did before. Left alone, they would take
    /// whichever fold bends least with the new vertices, which changes the shape of the body.
    /// </summary>
    public static void KeepFolds(BodyMesh before, MeshDraft after)
    {
        List<int> extended =
        [
            .. after.Faces
                .Where(f => before.Faces.TryGetValue(f.Key, out Face? was) && f.Value.Loop.Count > was.Loop.Count && !FacePlane.Of(before, f.Key).IsFlat)
                .Select(f => f.Key),
        ];
        if (extended.Count == 0) return;
        MirrorMap mirrorBefore = MirrorMap.Of(before), mirrorAfter = MirrorMap.Of(after);
        foreach (int face in extended.Where(f => mirrorAfter.FoldOwner(f) == f))
        {
            var folds = new HashSet<Edge>(Triangulation.Of(before, face, mirrorBefore).Folds);
            if (Triangulation.FoldChoices(after, face, mirrorAfter).Where(c => folds.SetEquals(c.Folds)).ToList() is [var same, ..]) after.SetFold(face, same.Fold);
        }
    }

    public static void FoldNewlyBentQuads(BodyMesh before, MeshDraft after)
    {
        MirrorMap mirror = MirrorMap.Of(after);
        foreach (int quad in after.Faces.Where(f => f.Value.Loop.Count == 4).Select(f => f.Key).ToList())
            if ((!before.Faces.ContainsKey(quad) || FacePlane.Of(before, quad).IsFlat) && Triangulation.FoldChoices(after, quad, mirror) is [var leastBent, ..])
                after.SetFold(quad, leastBent.Fold);
    }

    /// <summary>
    /// Refold bent faces that fold back onto a neighbour or pass through another face, where another fold avoids it. Clashes
    /// that no fold avoids are left.
    /// </summary>
    public static void RefoldClashes(MeshDraft draft)
    {
        MirrorMap mirror = MirrorMap.Of(draft);
        List<(int, int)> clashes = Validation.Clashes(draft, mirror);
        while (clashes.Count > 0)
        {
            List<Refold> refolds = [.. clashes.SelectMany(c => new[] { c.Item1, c.Item2 }).Select(mirror.FoldOwner).Distinct().SelectMany(f => Refolds(draft, mirror, f))];
            if (refolds.OrderBy(r => r.Clashes.Count).ThenBy(r => r.Choice.Bend).FirstOrDefault() is not { } best || best.Clashes.Count >= clashes.Count) return;
            draft.SetFold(best.Face, best.Choice.Fold);
            clashes = best.Clashes;
        }
    }

    /// <summary>Another way to fold a face, and the clashes that are left with it.</summary>
    private sealed record Refold(int Face, FoldChoice Choice, List<(int, int)> Clashes);

    private static List<Refold> Refolds(MeshDraft draft, MirrorMap mirror, int face)
    {
        Fold current = draft.Faces[face].Fold;
        var refolds = new List<Refold>();
        foreach (FoldChoice choice in Triangulation.FoldChoices(draft, face, mirror).Take(MaxRefoldsTried))
        {
            draft.SetFold(face, choice.Fold);
            refolds.Add(new Refold(face, choice, Validation.Clashes(draft, mirror)));
        }
        draft.SetFold(face, current);
        return refolds;
    }

    public static EditResult FlipFolds(BodyMesh mesh, IEnumerable<int> faces)
    {
        MirrorMap mirror = MirrorMap.Of(mesh);
        List<int> bent = [.. faces.Where(mesh.Faces.ContainsKey).Select(mirror.FoldOwner).Distinct().Where(f => mesh.Faces[f].Loop.Count >= 4 && !FacePlane.Of(mesh, f).IsFlat)];
        if (bent.Count == 0) return Refusal.NoBentFace;
        MeshDraft draft = mesh.ToDraft();
        bool anyFlipped = false;
        foreach (int face in bent) anyFlipped |= TryFlip(draft, mirror, face);
        return anyFlipped ? Validation.Check(draft.ToMesh()) : Refusal.NoOtherFold;
    }

    private static bool TryFlip(MeshDraft draft, MirrorMap mirror, int face)
    {
        Fold start = draft.Faces[face].Fold;
        var folds = new HashSet<Edge>(Triangulation.Of(draft, face, mirror).Folds);
        IEnumerable<Fold> others = draft.Faces[face].Loop.Count == 4
            ? [start with { Flipped = !start.Flipped }]
            : Enumerable.Range(1, MaxFlipsTried).Select(step => start with { Rank = start.Rank + step });
        foreach (Fold other in others)
        {
            draft.SetFold(face, other);
            if (!folds.SetEquals(Triangulation.Of(draft, face, mirror).Folds) && !Validation.FoldsBack(draft, mirror)) return true;
        }
        draft.SetFold(face, start);
        return false;
    }
}
