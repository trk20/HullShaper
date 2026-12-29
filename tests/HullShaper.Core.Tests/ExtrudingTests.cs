using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class ExtrudingTests
{
    [Test]
    public void Extruding_a_side_also_extrudes_its_mirror_image()
    {
        BodyMesh box = Box();

        BodyMesh extruded = Applied(box.Extrude([Facing(box, Starboard)], Starboard));

        extruded.Bounds().ShouldBe((new Vec3(-3, 0, 0), new Vec3(3, 4, 5)));
        extruded.Volume().ShouldBe(6 * 4 * 5, 1e-9);
    }

    [Test]
    [Arguments(-1.0)]
    [Arguments(1.0)]
    public void Extruding_a_rectangle_that_shares_a_side_with_the_outline_leaves_no_wall_back_to_back_with_the_face_beyond_it(double height)
    {
        BodyMesh box = Box();
        var (drawn, rectangle) = WithRectangle(box, Facing(box, Up), new Vec3(-1, 4, 3), new Vec3(1, 4, 5));

        BodyMesh extruded = Applied(drawn.Extrude([rectangle], new Vec3(0, height, 0)));

        extruded.Volume().ShouldBe(80 + 2 * 2 * height, 1e-9);
        // Extruding in notches the front face, and extruding out adds a wall above it.
        FacesFacing(extruded, Aft).ShouldAllBe(f => FacePlane.Of(extruded, f).Centroid.Z < 5);
        int[] front = [.. FacesFacing(extruded, Forward).Where(f => Corners(extruded, f).All(p => p.Z == 5))];
        front.Length.ShouldBe(height < 0 ? 1 : 2);
        front.Sum(f => FacePlane.Of(extruded, f).Area).ShouldBe(4 * 4 + 2 * height, 1e-9);
    }

    [Test]
    public void Pushing_a_whole_side_in_shortens_the_body_until_nothing_would_be_left()
    {
        BodyMesh box = Box();
        int front = Facing(box, Forward);

        Applied(box.Extrude([front], new Vec3(0, 0, -3))).Bounds().ShouldBe((new Vec3(-2, 0, 0), new Vec3(2, 4, 2)));
        box.Extrude([front], new Vec3(0, 0, -5)).Refusal.ShouldBe(Refusal.CollapsesBody);
        box.Extrude([front], new Vec3(0, 0, -6)).Refusal.ShouldBe(Refusal.CollapsesBody);
    }

    [Test]
    [Arguments(3.0, 80 - 4 * 3 * 3.0)]
    [Arguments(4.0, 4 * 4 * 2.0)]
    [Arguments(5.0, 4 * 4 * 2.0)]
    public void Pushing_part_of_the_deck_down_to_or_past_the_bottom_cuts_that_end_off(double depth, double volumeLeft)
    {
        BodyMesh box = Box();
        BodyMesh drawn = Applied(box.Draw(Facing(box, Up), Shape.Line([new Vec3(-2, 4, 2), new Vec3(2, 4, 2)])));

        BodyMesh cut = Applied(drawn.Extrude([Facing(drawn, Up, p => p.Z >= 2)], new Vec3(0, -depth, 0)));

        cut.Volume().ShouldBe(volumeLeft, 1e-9);
    }

    [Test]
    [Arguments(-1.0)]
    [Arguments(-2.0)]
    public void Extruding_a_rectangle_down_through_a_slab_cuts_a_hole_through_it(double depth)
    {
        BodyMesh slab = Box(new Vec3(-4, 0, 0), new Vec3(4, 1, 6));
        var (drawn, rectangle) = WithRectangle(slab, Facing(slab, Up), new Vec3(-1, 1, 1), new Vec3(1, 1, 5));

        Applied(drawn.Extrude([rectangle], new Vec3(0, -0.5, 0))).Volume().ShouldBe(slab.Volume() - 4, 1e-9);
        BodyMesh holed = Applied(drawn.Extrude([rectangle], new Vec3(0, depth, 0)));

        holed.Volume().ShouldBe(slab.Volume() - 8, 1e-9);
        FacesFacing(holed, Up).Concat(FacesFacing(holed, Down)).ShouldAllBe(f => !Covers(holed, f, 0, 3));
    }

    [Test]
    public void A_rectangle_on_the_side_and_its_mirror_image_meet_in_the_middle_as_a_tunnel_across()
    {
        BodyMesh box = Box();
        var (drawn, rectangle) = WithRectangle(box, Facing(box, Starboard), new Vec3(2, 1, 1), new Vec3(2, 3, 4));

        Applied(drawn.Extrude([rectangle], Port)).Volume().ShouldBe(box.Volume() - 12, 1e-9);
        BodyMesh tunnel = Applied(drawn.Extrude([rectangle], Port * 2));

        tunnel.Volume().ShouldBe(box.Volume() - 24, 1e-9);
        // No face is left across the tunnel.
        FacesFacing(tunnel, Starboard).Concat(FacesFacing(tunnel, Port)).ShouldAllBe(f => Corners(tunnel, f).Any(p => p.Y < 1 || p.Y > 3 || p.Z < 1 || p.Z > 4));
    }

    [Test]
    public void Extruding_a_rectangle_against_the_bottom_from_the_stern_through_to_the_bow_splits_the_bottom_into_two_hulls()
    {
        BodyMesh box = Box();
        var (drawn, rectangle) = WithRectangle(box, Facing(box, Aft), new Vec3(-1, 0, 0), new Vec3(1, 2, 0));

        BodyMesh catamaran = Applied(drawn.Extrude([rectangle], new Vec3(0, 0, 6)));

        catamaran.Volume().ShouldBe(box.Volume() - 20, 1e-9);
        int[] bottom = [.. FacesFacing(catamaran, Down).Where(f => Corners(catamaran, f).All(p => p.Y == 0))];
        bottom.Length.ShouldBe(2);
        bottom.ShouldAllBe(f => !Covers(catamaran, f, 0, 2.5));
    }

    [Test]
    [Arguments(5, 4)]
    [Arguments(7, 4)]
    [Arguments(12, 5)]
    public void An_extrusion_back_past_the_lines_between_sections_cuts_into_the_sections_behind(double depth, int deckFaces)
    {
        BodyMesh mesh = SampleBodies.SectionedBody();
        int inner = FaceWithCorners(mesh, RectangleCorners(new Vec3(-2.5, 0, 15), new Vec3(2.5, 3, 15)));

        BodyMesh notched = Applied(mesh.Extrude([inner], new Vec3(0, 0, -depth)));

        notched.Volume().ShouldBe((12 * 15 - 5 * depth) * 3, 1e-6);
        DeckArea(notched).ShouldBe(12 * 15 - 5 * depth, 1e-6);
        FacesFacing(notched, Up).Count().ShouldBe(deckFaces);
    }

    [Test]
    [Arguments(true, 5)]
    [Arguments(false, 4)]
    public void A_notch_beside_the_centreline_cuts_into_the_sections_behind_on_each_side_that_the_mirror_gives_it(bool mirrored, int deckFaces)
    {
        BodyMesh mesh = SampleBodies.Sections(mirrored ? Centreline : Symmetry.None);
        foreach (double x in new[] { 2, 4 })
        {
            int bow = FacesFacing(mesh, Forward).Single(f => Corners(mesh, f).Any(p => p.X == 6));
            mesh = Applied(mesh.Sketch(bow, Shape.Line([new Vec3(x, 0, 15), new Vec3(x, 3, 15)])));
        }

        BodyMesh notched = Applied(mesh.Extrude([Facing(mesh, Forward, p => p.X is >= 2 and <= 4)], new Vec3(0, 0, -7)));

        double notches = (mirrored ? 2 : 1) * 2 * 7;
        notched.Volume().ShouldBe((12 * 15 - notches) * 3, 1e-6);
        DeckArea(notched).ShouldBe(12 * 15 - notches, 1e-6);
        FacesFacing(notched, Up).Count().ShouldBe(deckFaces);
    }

    /// <summary>Seen along y.</summary>
    private static bool Covers(BodyMesh mesh, int face, double x, double z)
    {
        Vec3[] corners = [.. Corners(mesh, face)];
        bool isInside = false;
        for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
        {
            Vec3 a = corners[i], b = corners[j];
            if ((a.Z > z) != (b.Z > z) && x < (b.X - a.X) * (z - a.Z) / (b.Z - a.Z) + a.X) isInside = !isInside;
        }
        return isInside;
    }
}
