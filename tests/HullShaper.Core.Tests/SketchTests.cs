using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class SketchTests
{
    private static readonly Vec3 OffCentre = new(1, 4, 2.5);
    private static readonly Vec3[] Pair = [OffCentre, Mirrored(OffCentre)];

    private static IEnumerable<Vec3> SketchPoints(BodyMesh mesh) => mesh.Faces.Values.SelectMany(f => f.Sketch).SelectMany(s => s.Points);

    private static BodyMesh SketchedTop(out BodyMesh box)
    {
        box = Box();
        return Applied(box.Sketch(Facing(box, Up), Shape.Point(OffCentre)));
    }

    [Test]
    public void A_loose_point_leaves_the_faces_alone_and_gains_its_mirror_image()
    {
        BodyMesh sketched = SketchedTop(out BodyMesh box);

        Surface(sketched).ShouldBe(Surface(box));
        SketchPoints(sketched).ShouldBe(Pair, ignoreOrder: true);
    }

    [Test]
    public void Pulling_a_loose_point_out_splits_its_face_and_raises_it_and_its_mirror_image()
    {
        BodyMesh sketched = SketchedTop(out BodyMesh box);

        BodyMesh resolved = Applied(sketched.ResolveSketches([OffCentre]));
        SketchPoints(resolved).ShouldBeEmpty();
        resolved.Volume().ShouldBe(box.Volume(), 1e-9);
        BodyMesh pulled = Applied(resolved.Move([VertexAt(resolved, OffCentre)], Up));

        foreach (Vec3 p in Pair) pulled.VertexAt(p + Up).ShouldNotBeNull();
        pulled.Volume().ShouldBeGreaterThan(box.Volume());
    }

    [Test]
    public void A_loose_line_pulled_out_makes_a_ridge_on_each_side()
    {
        BodyMesh box = Box();
        Vec3 a = new(1, 4, 1), b = new(1, 4, 4);
        BodyMesh sketched = Applied(box.Sketch(Facing(box, Up), Shape.Line([a, b])));
        Surface(sketched).ShouldBe(Surface(box));

        BodyMesh resolved = Applied(sketched.ResolveSketches([a]));
        BodyMesh pulled = Applied(resolved.Move([VertexAt(resolved, a), VertexAt(resolved, b)], Up));

        foreach (Vec3 p in new[] { a, b, Mirrored(a), Mirrored(b) }) pulled.VertexAt(p + Up).ShouldNotBeNull();
    }

    [Test]
    public void Deleting_a_loose_point_takes_its_mirror_image_too()
    {
        BodyMesh sketched = SketchedTop(out BodyMesh box);

        BodyMesh deleted = Applied(sketched.Delete(new Selection(sketches: [OffCentre])));

        SketchPoints(deleted).ShouldBeEmpty();
        Surface(deleted).ShouldBe(Surface(box));
    }

    [Test]
    public void Loose_points_survive_a_save_round_trip()
    {
        BodyMesh sketched = SketchedTop(out _);

        SketchPoints(Applied(MeshFile.Read(MeshFile.Write(sketched)))).ShouldBe(SketchPoints(sketched), ignoreOrder: true);
    }

    [Test]
    public void Loose_points_stay_loose_through_edits_beside_them_and_move_with_an_extruded_face()
    {
        BodyMesh sketched = SketchedTop(out _);
        int top = Facing(sketched, Up);

        BodyMesh drawn = WithRectangle(sketched, top, new Vec3(-1, 4, 0), new Vec3(1, 4, 1)).Drawn;
        SketchPoints(drawn).ShouldBe(Pair, ignoreOrder: true);

        BodyMesh extruded = Applied(sketched.Extrude([top], new Vec3(0, 2, 0)));
        SketchPoints(extruded).ShouldBe(Pair.Select(p => p + new Vec3(0, 2, 0)), ignoreOrder: true);
    }

    [Test]
    public void A_loose_point_on_a_face_that_a_move_bends_is_split_into_it_first()
    {
        BodyMesh box = Box();
        Vec3 onSide = new(2, 2, 2.5);
        BodyMesh sketched = Applied(box.Sketch(Facing(box, Starboard), Shape.Point(onSide)));

        BodyMesh moved = Applied(sketched.Move([VertexAt(sketched, new Vec3(2, 4, 5))], Starboard));

        SketchPoints(moved).ShouldBeEmpty();
        moved.VertexAt(onSide).ShouldNotBeNull();
        moved.VertexAt(Mirrored(onSide)).ShouldNotBeNull();
    }

    [Test]
    public void Moving_the_whole_body_takes_its_loose_points_along()
    {
        BodyMesh sketched = SketchedTop(out _);

        BodyMesh moved = Applied(sketched.Move(sketched.Vertices.Keys, new Vec3(0, 0, 3)));

        SketchPoints(moved).ShouldBe(Pair.Select(p => p + new Vec3(0, 0, 3)), ignoreOrder: true);
    }

    [Test]
    [Arguments(3.0)]
    [Arguments(1.0)]
    public void A_loose_line_across_two_faces_becomes_edges_when_only_one_of_them_is_extruded(double extrudedFaceAt)
    {
        BodyMesh box = Box();
        BodyMesh split = WithSideSplit(box);
        Vec3 onEdge = new(2, 4, 2.5), looseEnd = new(2, 1, 2.5);
        BodyMesh sketched = Applied(split.Sketch(SideFace(split, 3), Shape.Line([onEdge, looseEnd])));

        BodyMesh extruded = Applied(sketched.Extrude([SideFace(sketched, extrudedFaceAt)], Starboard));

        SketchPoints(extruded).ShouldBeEmpty();
        extruded.Volume().ShouldBe(box.Volume() + 20, 1e-9);
        Vec3 crossing = new(extrudedFaceAt > 2 ? 3 : 2, 2, 2.5);
        foreach (Vec3 p in new[] { crossing, Mirrored(crossing) }) extruded.VertexAt(p).ShouldNotBeNull();
        extruded.VertexAt(extrudedFaceAt > 2 ? looseEnd : looseEnd.With(Axis.X, 3)).ShouldNotBeNull();
    }

    [Test]
    public void Moving_a_face_that_a_loose_line_crosses_out_of_keeps_the_face_flat_and_bends_the_neighbour_to_the_line()
    {
        BodyMesh box = Box();
        BodyMesh split = WithSideSplit(box);
        Vec3 looseEnd = new(2, 1, 2.5);
        BodyMesh sketched = Applied(split.Sketch(SideFace(split, 3), Shape.Line([new Vec3(2, 4, 2.5), looseEnd])));

        BodyMesh moved = Applied(sketched.Move(sketched.Faces[SideFace(sketched, 3)].Loop, Starboard));

        SketchPoints(moved).ShouldBeEmpty();
        moved.Vertices.Values.Where(p => p.X > 0 && p.Y >= 2).ShouldAllBe(p => p.X == 3);
        moved.VertexAt(looseEnd).ShouldNotBeNull();
        moved.VertexAt(new Vec3(3, 2, 2.5)).ShouldNotBeNull();
    }

    [Test]
    public void Extruding_the_bottom_up_into_the_body_trims_a_loose_line_on_the_side_to_what_is_left_of_the_side()
    {
        BodyMesh box = Box();
        BodyMesh sketched = Applied(box.Sketch(Facing(box, Starboard), Shape.Line([new Vec3(2, 0, 2.5), new Vec3(2, 2, 2.5)])));

        BodyMesh extruded = Applied(sketched.Extrude([Facing(sketched, Down)], Up));

        Surface(extruded).ShouldBe(Surface(Box(new Vec3(-2, 1, 0), new Vec3(2, 4, 5))));
        extruded.Faces.Values.SelectMany(f => f.Sketch).Select(s => s.Points).ShouldBe(
            [[new Vec3(2, 1, 2.5), new Vec3(2, 2, 2.5)], [new Vec3(-2, 1, 2.5), new Vec3(-2, 2, 2.5)]], ignoreOrder: true);
    }

    [Test]
    public void A_loose_line_across_the_edge_of_a_centred_rectangle_becomes_edges_on_both_sides_when_the_rectangle_is_extruded()
    {
        BodyMesh box = Box();
        var (drawn, rectangle) = WithRectangle(box, Facing(box, Up), new Vec3(-1, 4, 1), new Vec3(1, 4, 4));
        BodyMesh sketched = Applied(drawn.Sketch(rectangle, Shape.Line([new Vec3(0.5, 4, 0.5), new Vec3(0.5, 4, 2.5)])));

        BodyMesh extruded = Applied(sketched.Extrude([rectangle], Up));

        extruded.Volume().ShouldBe(box.Volume() + 6, 1e-9);
        SketchPoints(extruded).ShouldBeEmpty();
        foreach (Vec3 p in new[] { new Vec3(0.5, 4, 0.5), new Vec3(0.5, 5, 1), new Vec3(0.5, 5, 2.5) })
        {
            extruded.VertexAt(p).ShouldNotBeNull();
            extruded.VertexAt(Mirrored(p)).ShouldNotBeNull();
        }
    }

    /// <summary>The box with its sides split by a line along them at y = 2.</summary>
    private static BodyMesh WithSideSplit(BodyMesh box) => Applied(box.Draw(Facing(box, Starboard), Shape.Line([new Vec3(2, 2, 0), new Vec3(2, 2, 5)])));

    /// <summary>The part of the split side that is at a height.</summary>
    private static int SideFace(BodyMesh mesh, double y) =>
        FacesFacing(mesh, Starboard).Single(f => Corners(mesh, f).Min(p => p.Y) < y && Corners(mesh, f).Max(p => p.Y) > y);
}
