using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

public sealed partial class BodyMesh
{
    /// <summary>Move vertices and their mirror images. The offset is clamped so that no vertex crosses a mirror plane.</summary>
    public EditResult Move(IEnumerable<int> vertices, Vec3 offset)
    {
        List<int> moved = [.. vertices];
        // Limited for all the bodies together, so that they keep their places relative to each other.
        offset = ClampToMirrorPlanes(moved, offset);
        return Bodies.Edit(
            this,
            HasAny(moved),
            body => SketchCarrying.Across(body, mesh => Moving.Move(mesh, Moving.WithVerticesAddedBetween(body, mesh, moved), offset), SketchCarrying.FollowVertices, UnheldSketches.Resolve),
            (body, others) => Bodies.ReachedBy(body, Moving.Targets(body, moved, offset), others));
    }

    /// <summary>Scale or rotate vertices and their mirror images. Refused if a vertex would cross a mirror plane.</summary>
    public EditResult Transform(IEnumerable<int> vertices, AffineTransform transform)
    {
        List<int> moved = [.. vertices];
        return Bodies.Edit(
            this,
            HasAny(moved),
            body => SketchCarrying.Across(body, mesh => Moving.Transform(mesh, Moving.WithVerticesAddedBetween(body, mesh, moved), transform),
                SketchCarrying.FollowVertices, UnheldSketches.Resolve));
    }

    /// <summary>Extrude faces and their mirror images by an offset, which is clamped so that no vertex crosses a mirror plane.</summary>
    public EditResult Extrude(IEnumerable<int> faces, Vec3 offset)
    {
        List<int> extruded = [.. faces.Where(_faces.ContainsKey)];
        if (extruded.Count == 0) return Refusal.NothingToExtrude;
        offset = ClampToMirrorPlanes(extruded.SelectMany(f => _faces[f].Loop), offset);
        if (offset == Vec3.Zero) return EditResult.Applied(this);
        return Bodies.Edit(
            this,
            body => extruded.Any(body.Faces.ContainsKey),
            body => Extruding.Extrude(body, extruded, offset),
            (body, others) => Bodies.ReachedBy(body, Extruding.Targets(body, extruded, offset), others));
    }

    /// <summary>Split the flat area around a face by a shape, and its mirror images by the reflected shape.</summary>
    public EditResult Draw(int face, Shape shape) => Bodies.Edit(this, body => body.Faces.ContainsKey(face), body =>
    {
        EditResult result = SketchCarrying.Across(body, mesh => Drawing.Draw(mesh, face, shape), SketchCarrying.StayPut, UnheldSketches.Drop);
        return result.Mesh is { } drawn ? EditResult.Applied(SketchSplitting.SplitEnclosed(drawn)) : result;
    });

    /// <summary>
    /// Draw a point or line on a flat face, and its reflections on the face's mirror images. It stays loose unless it
    /// encloses part of the face.
    /// </summary>
    public EditResult Sketch(int face, Shape shape) => Bodies.Edit(this, body => body.Faces.ContainsKey(face), body => Sketches.Add(body, face, shape));

    /// <summary>Split faces by the sketches that have a point at one of the positions, and by the other sketches on those faces.</summary>
    public EditResult ResolveSketches(IEnumerable<Vec3> at)
    {
        List<Vec3> positions = [.. at];
        return Bodies.Edit(this, body => body.Faces.Values.Any(f => f.Sketch.Count > 0), body => Sketches.ResolveAt(body, positions));
    }

    /// <summary>
    /// Delete a selection and its mirror images. A body with all of its faces selected goes completely, so the result can be
    /// empty.
    /// </summary>
    public EditResult Delete(Selection selection) => Bodies.Edit(
        Sketches.Without(this, selection.Sketches),
        HasAny(selection.AllVertices(this)),
        body => SketchCarrying.Across(body, mesh => Deleting.Delete(mesh, selection), SketchCarrying.StayPut, UnheldSketches.Drop));

    /// <summary>Turn chords and their mirror images into real edges.</summary>
    public EditResult MakeEdges(IEnumerable<Chord> chords) =>
        SketchCarrying.Across(this, mesh => Folding.MakeEdges(mesh, chords), SketchCarrying.StayPut, UnheldSketches.Drop);

    public EditResult FlipFolds(IEnumerable<int> faces) =>
        SketchCarrying.Across(this, mesh => Folding.FlipFolds(mesh, faces), SketchCarrying.StayPut, UnheldSketches.Drop);

    internal Vec3 ClampToMirrorPlanes(IEnumerable<int> vertices, Vec3 offset) => DrivenVertices.Of(this, vertices).ClampToMirrorPlanes(offset);

    private static Func<BodyMesh, bool> HasAny(IEnumerable<int> vertices)
    {
        List<int> listed = [.. vertices];
        return body => listed.Any(body.Vertices.ContainsKey);
    }
}
