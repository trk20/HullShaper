using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class MovingTests
{
    [Test]
    public void A_point_on_the_mirror_plane_stays_in_it()
    {
        BodyMesh box = Box();
        BodyMesh drawn = Applied(box.Draw(Facing(box, Up), Shape.Point(new Vec3(0, 4, 2.5))));
        int point = VertexAt(drawn, new Vec3(0, 4, 2.5));

        BodyMesh raised = Applied(drawn.Move([point], new Vec3(1, 1, 0)));

        raised.Vertices[point].ShouldBe(new Vec3(0, 5, 2.5));
        raised.Volume().ShouldBeGreaterThan(box.Volume());
    }

    [Test]
    public void A_move_applies_to_every_mirror_image_under_two_planes()
    {
        BodyMesh box = Box(Symmetry.Of(new MirrorPlane(Axis.X, 0), new MirrorPlane(Axis.Y, 2)));

        BodyMesh moved = Applied(box.Move([VertexAt(box, new Vec3(2, 4, 5))], new Vec3(0.5, 0.5, 1)));

        foreach (Vec3 image in new[] { new Vec3(2.5, 4.5, 6), new Vec3(-2.5, 4.5, 6), new Vec3(2.5, -0.5, 6), new Vec3(-2.5, -0.5, 6) })
            moved.Vertices.Values.ShouldContain(image);
        moved.Vertices.Values.ShouldContain(new Vec3(2, 4, 0));
    }

    [Test]
    public void A_move_towards_a_plane_on_a_block_boundary_stops_at_it_and_welds_the_partners()
    {
        // The plane of an even-width body is between the two middle blocks.
        BodyMesh box = Box(new Vec3(-1.5, 0, 0), new Vec3(2.5, 4, 5), Symmetry.Of(new MirrorPlane(Axis.X, 0.5)));

        BodyMesh moved = Applied(box.Move([VertexAt(box, new Vec3(2.5, 4, 5))], new Vec3(-10, 0, 0)));

        moved.Vertices.Count.ShouldBe(7);
        moved.Vertices.Values.ShouldContain(new Vec3(0.5, 4, 5));
    }

    [Test]
    public void Rotating_and_scaling_the_whole_body_about_the_mirror_plane_keeps_it_rigid()
    {
        BodyMesh box = Box();
        int[] all = [.. box.Vertices.Keys];
        var pivot = new Vec3(0, 2, 2.5);

        AffineTransform pitch = AffineTransform.Rotate(pivot, Starboard, Math.PI / 6);
        BodyMesh pitched = Applied(box.Transform(all, pitch));
        foreach (int v in all) (pitched.Vertices[v] - pitch.Apply(box.Vertices[v])).Length.ShouldBeLessThan(1e-8);
        pitched.Volume().ShouldBe(box.Volume(), 1e-6);

        BodyMesh doubled = Applied(box.Transform(all, AffineTransform.Scale(pivot, new Vec3(2, 2, 2))));
        doubled.Volume().ShouldBe(box.Volume() * 8, 1e-6);
    }

    [Test]
    [Arguments(0, -1, 25.0 / 6)]
    [Arguments(0, 1, -25.0 / 6)]
    [Arguments(1, -1, 25.0 / 6)]
    public void A_point_on_the_top_edge_of_a_pointed_bow_pulls_into_a_ridge_or_pushes_into_a_notch(double up, double back, double addedVolume)
    {
        BodyMesh box = Box(new Vec3(-2.5, 0, 0), new Vec3(2.5, 5, 10));
        BodyMesh bow = Applied(box.Move([VertexAt(box, new Vec3(2.5, 0, 0))], new Vec3(-2.5, 0, 0)));
        BodyMesh drawn = Applied(bow.Draw(Facing(bow, Up), Shape.Point(new Vec3(0, 5, 0))));

        BodyMesh moved = Applied(drawn.Move([VertexAt(drawn, new Vec3(0, 5, 0))], new Vec3(0, up, back)));

        moved.Volume().ShouldBe(bow.Volume() + addedVolume, 1e-6);
    }

    [Test]
    public void Faces_that_a_move_bends_fold_the_way_that_bends_them_least()
    {
        BodyMesh mesh = SampleBodies.Stem();

        BodyMesh closed = Applied(mesh.Move([VertexAt(mesh, new Vec3(2, 0, 5))], new Vec3(-2.5, 0, 0.5)));

        // The other way to fold the bow would leave a fin in the mirror plane, and the other way to fold the side would hollow it out.
        Vec3 deckCorner = new(2, 4, 5), footOfStem = new(0, 2, 6), aftCorner = new(2, 0, 0);
        VertexAt(closed, new Vec3(0, 0, 5.5));
        MeshTriangulation.Of(closed).Faces.Values.SelectMany(f => f.Folds).ShouldBe(
        [
            EdgeBetween(closed, deckCorner, footOfStem), EdgeBetween(closed, Mirrored(deckCorner), footOfStem),
            EdgeBetween(closed, deckCorner, aftCorner), EdgeBetween(closed, Mirrored(deckCorner), Mirrored(aftCorner)),
        ], ignoreOrder: true);
    }

    [Test]
    public void A_face_that_would_fold_back_onto_its_neighbour_folds_another_way_instead()
    {
        BodyMesh bow = SampleBodies.TaperedBow();

        BodyMesh raised = Applied(bow.Move([VertexAt(bow, new Vec3(0, 4, 9))], Up));

        VertexAt(raised, new Vec3(0, 5, 9));
        ShouldBeSound(raised);
    }

    [Test]
    [Arguments(3, 3)]
    [Arguments(5, 4)]
    [Arguments(7, 4)]
    [Arguments(10, 5)]
    [Arguments(12, 5)]
    public void A_notch_pushed_back_past_the_lines_between_sections_cuts_into_the_sections_behind(double depth, int deckFaces)
    {
        BodyMesh mesh = SampleBodies.SectionedBody();

        BodyMesh notched = Applied(mesh.Move(InnerRectangle(mesh), new Vec3(0, 0, -depth)));

        double notch = (7 + 5) / 2.0 * depth;
        notched.Volume().ShouldBe((12 * 15 - notch) * 3, 1e-6);
        DeckArea(notched).ShouldBe(12 * 15 - notch, 1e-6);
        FacesFacing(notched, Up).Count().ShouldBe(deckFaces);
    }

    [Test]
    public void A_notch_cannot_be_pushed_back_past_a_line_where_the_deck_changes_slope()
    {
        BodyMesh mesh = SampleBodies.SectionedBody();
        IEnumerable<int> stern = mesh.Vertices.Where(v => v.Value is { Y: 3, Z: 5 or 0 }).Select(v => v.Key);
        BodyMesh sloped = Applied(mesh.Move(stern, new Vec3(0, 2, 0)));

        Applied(sloped.Move(InnerRectangle(sloped), new Vec3(0, 0, -4))).Volume().ShouldBe(sloped.Volume() - (7 + 5) / 2.0 * 4 * 3, 1e-6);
        sloped.Move(InnerRectangle(sloped), new Vec3(0, 0, -7)).Refusal.ShouldNotBeNull();
    }

    [Test]
    [Arguments(-4, true)]
    [Arguments(-6, false)]
    public void A_side_can_be_pushed_up_to_the_opposite_side_but_not_past_it(double distance, bool isAllowed)
    {
        BodyMesh box = Box();

        EditResult moved = box.Move(box.Faces[Facing(box, Forward)].Loop, new Vec3(0, 0, distance));

        moved.Refusal.ShouldBe(isAllowed ? null : Refusal.TurnsInsideOut);
    }

    [Test]
    public void Scaling_or_turning_a_side_past_the_opposite_side_is_refused()
    {
        BodyMesh box = Box();
        IReadOnlyList<int> front = box.Faces[Facing(box, Forward)].Loop;

        box.Transform(front, AffineTransform.Scale(Vec3.Zero, new Vec3(1, 1, -1))).Refusal.ShouldBe(Refusal.TurnsInsideOut);
        box.Transform(box.Vertices.Keys, AffineTransform.Scale(new Vec3(0, 2, 2.5), new Vec3(1, 1, -1))).Refusal.ShouldBe(Refusal.TurnsInsideOut);
    }

    [Test]
    public void A_body_that_would_turn_inside_out_is_refused_beside_others()
    {
        var (mesh, cube) = Box().WithCube(new Vec3(0, 0, 50), 3);
        int front = FacesFacing(mesh, Forward).Single(cube.Contains);

        mesh.Move(mesh.Faces[front].Loop, new Vec3(0, 0, -5)).Refusal.ShouldBe(Refusal.TurnsInsideOut);
    }

    private static List<int> InnerRectangle(BodyMesh mesh) => [.. mesh.Vertices.Where(v => v.Value.Z == 15 && Math.Abs(v.Value.X) == 2.5).Select(v => v.Key)];
}
