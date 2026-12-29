using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class SymmetryTests
{
    [Test]
    public void A_box_that_is_not_symmetric_about_its_planes_is_refused() =>
        BodyMesh.Box(Centreline, Vec3.Zero, new Vec3(2, 4, 5)).Refusal.ShouldBe(Refusal.BreaksSymmetry);

    [Test]
    [Arguments(0.5)]
    [Arguments(1.0)]
    [Arguments(7.5)]
    public void A_symmetric_box_of_any_width_is_accepted_wherever_its_plane_is(double plane)
    {
        // Widths where the fifth decimal is a 5 are on the edge between two values once they are rounded to a tenth of a mm.
        for (int i = 0; i < 2000; i++)
        {
            double half = 1 + i * 0.0001 + 0.00005;
            BodyMesh.Box(Symmetry.Of(new MirrorPlane(Axis.X, plane)), new Vec3(plane - half, 0, 0), new Vec3(plane + half, 1, 1)).Refusal.ShouldBeNull();
        }
    }

    [Test]
    public void Turning_the_mirror_on_makes_edits_apply_to_both_sides()
    {
        BodyMesh mirrored = Applied(Box(Symmetry.None).WithSymmetry(Centreline));

        BodyMesh extruded = Applied(mirrored.Extrude([Facing(mirrored, Starboard)], Starboard));

        extruded.Bounds().Min.X.ShouldBe(-3);
    }

    [Test]
    public void Turning_the_mirror_on_is_refused_for_a_lopsided_body() =>
        Box(new Vec3(-1, 0, 0), new Vec3(2, 4, 5), Symmetry.None).WithSymmetry(Centreline).Refusal.ShouldBe(Refusal.BreaksSymmetry);

    [Test]
    public void Turning_the_mirror_on_gives_a_loose_point_its_mirror_image()
    {
        BodyMesh box = Box(Symmetry.None);
        BodyMesh sketched = Applied(box.Sketch(Facing(box, Up), Shape.Point(new Vec3(1, 4, 2))));

        BodyMesh mirrored = Applied(sketched.WithSymmetry(Centreline));

        mirrored.Faces.Values.SelectMany(f => f.Sketch).SelectMany(s => s.Points).ShouldBe([new Vec3(1, 4, 2), new Vec3(-1, 4, 2)], ignoreOrder: true);
    }

    [Test]
    [Arguments(0.5, 1.5)]
    [Arguments(0.5, 2)]
    [Arguments(0, 1.5)]
    public void A_rectangle_on_one_side_of_a_face_across_the_mirror_plane_extrudes_on_both_sides(double from, double to)
    {
        BodyMesh box = Box();

        var (drawn, rectangle) = WithRectangle(box, Facing(box, Up), new Vec3(from, 4, 1), new Vec3(to, 4, 4));
        BodyMesh extruded = Applied(drawn.Extrude([rectangle], Up));

        ShouldBeSound(drawn);
        extruded.Volume().ShouldBe(box.Volume() + 2 * (to - from) * 3, 1e-9);
    }

    [Test]
    [Arguments(0.5, 1.5, 1, 1.5, 4)]
    [Arguments(0.5, 1.5, 0, 4, 2)]
    public void A_rectangle_on_a_face_across_two_mirror_planes_is_drawn_once_on_each_side(double left, double right, double low, double high, int count)
    {
        BodyMesh box = Box(Symmetry.Of(new MirrorPlane(Axis.X, 0), new MirrorPlane(Axis.Y, 2)));

        var (drawn, rectangle) = WithRectangle(box, Facing(box, Forward), new Vec3(left, low, 5), new Vec3(right, high, 5));
        BodyMesh extruded = Applied(drawn.Extrude([rectangle], Forward));

        extruded.Volume().ShouldBe(box.Volume() + count * (right - left) * (high - low), 1e-9);
    }

    [Test]
    public void A_second_rectangle_can_be_drawn_beside_the_mirror_plane()
    {
        BodyMesh box = Box(new Vec3(-6, 0, 0), new Vec3(6, 4, 12));
        var (first, _) = WithRectangle(box, Facing(box, Up), new Vec3(1, 4, 1), new Vec3(5, 4, 5));
        Vec3 corner = new(2, 4, 4), opposite = new(4, 4, 9);

        BodyMesh both = Applied(first.Draw(FacesFacing(first, Up).First(), Shape.Rectangle(corner, new(4, 4, 4), opposite, new(2, 4, 9))));

        ShouldBeSound(both);
        DeckArea(both).ShouldBe(12 * 12, 1e-9);
        foreach (Vec3 p in new[] { corner, opposite }) both.VertexAt(Mirrored(p)).ShouldNotBeNull();
    }

    [Test]
    public void A_rectangle_beside_the_mirror_plane_that_runs_off_the_face_is_refused()
    {
        BodyMesh box = Box();

        box.Draw(Facing(box, Up), Shape.Rectangle(new(1, 4, 1), new(3, 4, 1), new(3, 4, 3), new(1, 4, 3))).Refusal.ShouldBe(Refusal.OffFlatArea);
    }

    [Test]
    public void Shapes_across_the_mirror_plane_must_be_symmetric()
    {
        BodyMesh box = Box();
        int top = Facing(box, Up);

        box.Draw(top, Shape.Line([new Vec3(-1, 4, 1), new Vec3(0.5, 4, 3)])).Refusal.ShouldBe(Refusal.ShapeNotSymmetric);
        WithRectangle(box, top, new Vec3(-1, 4, 1), new Vec3(1, 4, 4)).Drawn.Faces.Count.ShouldBe(10);
    }
}
