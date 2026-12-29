using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class SketchSplittingTests
{
    [Test]
    public void Lines_that_close_a_shape_on_a_face_cut_it_out_as_a_single_face_that_can_be_extruded()
    {
        BodyMesh box = Box();
        Vec3[] corners = [new(2, 1, 1), new(2, 3, 1), new(2, 3, 4), new(2, 1, 4)];

        BodyMesh open = Lines(box, Starboard, [(corners[0], corners[1]), (corners[1], corners[2]), (corners[2], corners[3])]);
        Surface(open).ShouldBe(Surface(box));
        BodyMesh closed = Lines(open, Starboard, [(corners[3], corners[0])]);

        Loose(closed).ShouldBeEmpty();
        BodyMesh extruded = Applied(closed.Extrude([FaceWithCorners(closed, corners)], Starboard));
        extruded.Volume().ShouldBe(box.Volume() + 2 * 6, 1e-9);
    }

    [Test]
    public void A_shape_beside_the_mirror_plane_is_cut_out_with_its_reflection()
    {
        Vec3[] corners = [new(0.5, 4, 1), new(1.5, 4, 1), new(1, 4, 3)];

        BodyMesh closed = Lines(Box(), Up, Around(corners));

        Loose(closed).ShouldBeEmpty();
        FaceWithCorners(closed, corners);
        FaceWithCorners(closed, [.. corners.Select(Mirrored)]);
    }

    [Test]
    public void A_shape_centred_on_the_mirror_plane_stays_a_single_face()
    {
        Vec3 bow = new(0, 4, 4), side = new(1, 4, 2.5), stern = new(0, 4, 1);

        BodyMesh closed = Lines(Box(), Up, [(bow, side), (stern, side)]);

        Loose(closed).ShouldBeEmpty();
        FaceWithCorners(closed, bow, side, stern, new Vec3(-1, 4, 2.5));
    }

    [Test]
    public void Lines_that_close_a_shape_with_the_edge_of_a_face_split_the_face_into_just_the_two_sides()
    {
        BodyMesh box = Box();
        Vec3 onTop = new(2, 4, 2), corner = new(2, 2, 2), onSide = new(2, 2, 5);

        BodyMesh closed = Lines(box, Starboard, [(onTop, corner), (corner, onSide)]);

        Loose(closed).ShouldBeEmpty();
        FaceWithCorners(closed, onTop, corner, onSide, new Vec3(2, 4, 5));
        FaceWithCorners(closed, onTop, corner, onSide, new Vec3(2, 0, 5), new Vec3(2, 0, 0), new Vec3(2, 4, 0));
    }

    [Test]
    public void Ends_that_stick_out_of_a_closed_shape_stay_loose()
    {
        BodyMesh closed = Lines(Box(), Starboard,
        [
            (new Vec3(2, 1, 0.5), new Vec3(2, 1, 4.5)), (new Vec3(2, 3, 0.5), new Vec3(2, 3, 4.5)),
            (new Vec3(2, 0.5, 1), new Vec3(2, 3.5, 1)), (new Vec3(2, 0.5, 4), new Vec3(2, 3.5, 4)),
        ]);

        FaceWithCorners(closed, new Vec3(2, 1, 1), new Vec3(2, 3, 1), new Vec3(2, 3, 4), new Vec3(2, 1, 4));
        IReadOnlyList<Vec3>[] ends = [.. Loose(closed).Where(l => l[0].X > 0)];
        ends.Length.ShouldBe(8);
        ends.ShouldAllBe(l => Math.Abs((l[0] - l[1]).Length - 0.5) < 1e-9);
    }

    [Test]
    public void A_concave_shape_is_cut_out_as_a_single_face()
    {
        Vec3[] corners = [new(2, 1, 1), new(2, 3, 1), new(2, 3, 2), new(2, 2, 2), new(2, 2, 4), new(2, 1, 4)];

        BodyMesh closed = Lines(Box(), Starboard, Around(corners));

        Loose(closed).ShouldBeEmpty();
        FaceWithCorners(closed, corners);
        closed.Volume().ShouldBe(80, 1e-9);
    }

    [Test]
    public void A_loose_line_that_a_new_split_cuts_from_edge_to_edge_splits_its_face_too()
    {
        Vec3 onTop = new(2, 4, 2.5), middle = new(2, 2, 2.5);
        BodyMesh sketched = Lines(Box(), Starboard, [(onTop, middle)]);
        Loose(sketched).Count().ShouldBe(2);

        BodyMesh split = Applied(sketched.Draw(Facing(sketched, Starboard), Shape.Line([new Vec3(2, 2, 0), new Vec3(2, 2, 5)])));

        Loose(split).ShouldBeEmpty();
        FaceWithCorners(split, onTop, middle, new Vec3(2, 2, 5), new Vec3(2, 4, 5));
    }

    [Test]
    public void Lines_that_cross_enclose_every_part_between_them()
    {
        // Three uprights joined at the bottom. The line across the top closes both parts at once.
        Vec3 At(double y, double z) => new(2, y, z);

        BodyMesh closed = Lines(Box(), Starboard, [(At(1, 1), At(3, 1)), (At(1, 2.5), At(3, 2.5)), (At(1, 4), At(3, 4)), (At(1, 1), At(1, 4)), (At(3, 1), At(3, 4))]);

        Loose(closed).ShouldBeEmpty();
        FaceWithCorners(closed, At(1, 1), At(3, 1), At(3, 2.5), At(1, 2.5));
        FaceWithCorners(closed, At(1, 2.5), At(3, 2.5), At(3, 4), At(1, 4));
    }

    [Test]
    public void Edges_added_around_a_closed_shape_leave_the_loose_lines_beside_it_whole()
    {
        Vec3 At(double y, double z) => new(2, y, z);
        (Vec3, Vec3) loose = (At(3, 2.5), At(3, 4));

        BodyMesh first = Lines(Box(), Starboard, [(At(1, 2.5), At(1, 4)), loose, .. Around([At(1, 1), At(3, 1), At(3, 2.5), At(1, 2.5)])]);
        BodyMesh both = Lines(first, Starboard, [(At(3, 4), At(1, 4))]);

        Loose(both).ShouldBeEmpty();
        FaceWithCorners(both, At(1, 2.5), At(3, 2.5), At(3, 4), At(1, 4));
    }

    [Test]
    public void A_shape_can_be_drawn_line_by_line_even_when_its_loose_ends_face_away_from_the_corners()
    {
        Vec3[] corners = [new(6, 5.5, 8), new(6, 3.25, 10.5), new(6, 2.5, 5.5), new(6, 2.25, 3.75), new(6, 5.25, 5)];
        BodyMesh box = Box(new Vec3(-6, 0, 0), new Vec3(6, 8, 12));

        FaceWithCorners(Lines(box, Starboard, Around(corners)), corners);
    }

    [Test]
    public void Pulling_a_loose_line_out_works_with_another_loose_line_in_the_way()
    {
        Vec3 a = new(4, 8, 4), b = new(2, 8, 6);
        BodyMesh box = Box(new Vec3(-6, 0, 0), new Vec3(6, 8, 12));
        BodyMesh sketched = Lines(box, Up, [(a, b), (new Vec3(1, 8, 8), new Vec3(1, 8, 9))]);

        BodyMesh resolved = Applied(sketched.ResolveSketches([a]));
        BodyMesh pulled = Applied(resolved.Move([VertexAt(resolved, a), VertexAt(resolved, b)], Up));

        pulled.Volume().ShouldBeGreaterThan(box.Volume());
        foreach (Vec3 p in new[] { a + Up, b + Up }) pulled.VertexAt(Mirrored(p)).ShouldNotBeNull();
    }

    /// <summary>Draws lines one at a time on the side that faces a direction.</summary>
    private static BodyMesh Lines(BodyMesh mesh, Vec3 side, IEnumerable<(Vec3 A, Vec3 B)> lines)
    {
        foreach (var (a, b) in lines) mesh = Applied(mesh.Sketch(FacesFacing(mesh, side).First(), Shape.Line([a, b])));
        return mesh;
    }

    private static IEnumerable<(Vec3 A, Vec3 B)> Around(Vec3[] corners) => corners.Select((p, i) => (p, corners[(i + 1) % corners.Length]));

    private static IEnumerable<IReadOnlyList<Vec3>> Loose(BodyMesh mesh) => mesh.Faces.Values.SelectMany(f => f.Sketch).Select(s => s.Points);
}
