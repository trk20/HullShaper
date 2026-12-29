using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// The separate bodies in a mesh. Bodies can overlap or touch without being joined, so an edit runs on a mesh that holds
/// only the body that it changes and that body's mirror images. That keeps it from welding them to others that they touch.
/// </summary>
internal static class Bodies
{
    /// <summary>The vertices of each body. A body and its mirror image count separately.</summary>
    public static List<HashSet<int>> Of(IMesh mesh) => [.. ConnectedByFaces(mesh).Sets().Select(s => new HashSet<int>(s))];

    /// <summary>A mesh for each body together with its mirror images.</summary>
    public static List<BodyMesh> Split(BodyMesh mesh)
    {
        DisjointSets groups = ConnectedByFaces(mesh);
        if (groups.Sets().Count <= 1) return [mesh];
        MirrorMap mirror = MirrorMap.Of(mesh);
        foreach (int v in mesh.Vertices.Keys)
            foreach (int image in mirror.WithPartners(v)) groups.Join(v, image);
        return [.. groups.Sets().Select(vertices => mesh.OnlyBodies(new HashSet<int>(vertices)))];
    }

    /// <summary>Edit bodies on their own and put the others back beside them.</summary>
    /// <param name="edit">Gets a mesh that holds a body and its mirror images, and has to skip parts of the selection that aren't in it.</param>
    /// <param name="reached">
    /// Finds the other bodies that the edit of a body reaches, given that body and the others. Null for edits that never join
    /// bodies.
    /// </param>
    public static EditResult Edit(BodyMesh mesh, Func<BodyMesh, bool> isEdited, Func<BodyMesh, EditResult> edit,
        Func<BodyMesh, IReadOnlyList<BodyMesh>, IReadOnlyList<BodyMesh>>? reached = null)
    {
        List<BodyMesh> bodies = Split(mesh);
        if (bodies.Count == 1) return edit(mesh);
        List<BodyMesh> done = [.. bodies.Where(b => !isEdited(b))];
        int nextId = mesh.NextId;
        bool changed = false;
        double reachedFraction = 1;
        foreach (BodyMesh body in bodies.Where(isEdited))
        {
            BodyMesh alone = body.WithIdsFrom(nextId);
            IReadOnlyList<BodyMesh> others = reached?.Invoke(alone, done) ?? [];
            // Bodies are edited together so that they join. If that is refused, they stay separate and overlap.
            EditResult? joined = others.Count > 0 ? edit(Together([alone, .. others], nextId)) : null;
            if (joined is { IsApplied: true }) done.RemoveAll(others.Contains);
            EditResult result = joined is { IsApplied: true } ? joined : edit(alone);
            if (result.Mesh is not { } edited) return result;
            changed |= !ReferenceEquals(edited, alone);
            reachedFraction = Math.Min(reachedFraction, result.Reached);
            nextId = Math.Max(nextId, edited.NextId);
            done.Add(edited);
        }
        return EditResult.Applied(changed ? Together(done, nextId) : mesh, reachedFraction);
    }

    /// <summary>The other bodies that moved areas land on where they first touch a surface.</summary>
    /// <param name="targets">Where each moved vertex goes if nothing is in the way.</param>
    public static IReadOnlyList<BodyMesh> ReachedBy(BodyMesh body, IReadOnlyDictionary<int, Vec3> targets, IReadOnlyList<BodyMesh> others)
    {
        if (others.Count == 0) return [];
        HashSet<int> landedOn = [.. Contact.First(Together([body, .. others], body.NextId), targets)?.Surfaces ?? []];
        return [.. others.Where(o => landedOn.Any(o.Faces.ContainsKey))];
    }

    public static bool AnyTurnsInsideOut(BodyMesh before, BodyMesh after)
    {
        // Surfaces that the edit joins count together, so that closing off a space inside a body isn't mistaken for turning it inside out.
        return ConnectedByFaces(before, after).Sets().Select(s => new HashSet<int>(s)).Any(body => VolumeOf(before, body) > 0 && VolumeOf(after, body) < 0);

        static double VolumeOf(BodyMesh mesh, HashSet<int> vertices) => mesh.VolumeWithin(mesh.Faces.Where(f => vertices.Contains(f.Value.Loop[0])).Select(f => f.Key));
    }

    private static DisjointSets ConnectedByFaces(params IMesh[] meshes)
    {
        var groups = new DisjointSets(meshes.SelectMany(m => m.Vertices.Keys).Distinct());
        foreach (Face face in meshes.SelectMany(m => m.Faces.Values))
            foreach (int v in face.Loop) groups.Join(face.Loop[0], v);
        return groups;
    }

    /// <param name="meshes">Meshes that share no ids.</param>
    private static BodyMesh Together(IReadOnlyList<BodyMesh> meshes, int nextId) => new(
        meshes[0].Symmetry,
        new SortedDictionary<int, Vec3>(meshes.SelectMany(m => m.Vertices).ToDictionary(v => v.Key, v => v.Value)),
        new SortedDictionary<int, Face>(meshes.SelectMany(m => m.Faces).ToDictionary(f => f.Key, f => f.Value)),
        nextId);
}
