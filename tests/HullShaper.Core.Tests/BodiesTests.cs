using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public sealed class BodiesTests
{
    /// <summary>Two cubes of five blocks along z, and the faces of each.</summary>
    private static (BodyMesh Mesh, IReadOnlyList<int> First, IReadOnlyList<int> Second) Cubes(double distance, Symmetry? symmetry = null)
    {
        var (one, first) = BodyMesh.Empty(symmetry ?? Symmetry.None).WithCube(Vec3.Zero, 5);
        var (two, second) = one.WithCube(new Vec3(0, 0, distance), 5);
        return (two, first, second);
    }

    private static List<int> VerticesOf(BodyMesh mesh, IEnumerable<int> faces) => [.. faces.SelectMany(f => mesh.Faces[f].Loop).Distinct()];

    private static (Vec3 Min, Vec3 Max) BoundsOf(BodyMesh mesh, IEnumerable<int> faces)
    {
        List<Vec3> points = [.. VerticesOf(mesh, faces).Select(v => mesh.Vertices[v])];
        return (new(points.Min(p => p.X), points.Min(p => p.Y), points.Min(p => p.Z)), new(points.Max(p => p.X), points.Max(p => p.Y), points.Max(p => p.Z)));
    }

    private static int SideOf(BodyMesh mesh, IReadOnlyList<int> body, Vec3 outward) => FacesFacing(mesh, outward).Single(body.Contains);

    [Test]
    [Arguments(5)]
    [Arguments(3)]
    [Arguments(0)]
    public void A_body_moved_against_into_or_exactly_onto_another_stays_separate_and_can_be_moved_away_again(int distance)
    {
        var (apart, _, second) = Cubes(20, Centreline);

        BodyMesh met = Applied(apart.Move(VerticesOf(apart, second), new Vec3(0, 0, distance - 20)));

        met.Vertices.Count.ShouldBe(16);
        met.Faces.Count.ShouldBe(12);
        ShouldBeSound(met);
        Surface(Applied(met.Move(VerticesOf(met, second), new Vec3(0, 0, 20 - distance)))).ShouldBe(Surface(apart));
    }

    [Test]
    public void A_body_moved_past_another_does_not_stop_at_it()
    {
        var (mesh, _, second) = Cubes(10);

        BodyMesh moved = Applied(mesh.Move(VerticesOf(mesh, second), new Vec3(0, 0, -20)));

        BoundsOf(moved, second).Min.Z.ShouldBe(-12.5);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void Extruding_or_deforming_part_of_a_body_up_to_another_joins_them(bool extrudes)
    {
        var (mesh, first, _) = Cubes(10);
        int end = SideOf(mesh, first, Forward);

        BodyMesh joined = Applied(extrudes ? mesh.Extrude([end], new Vec3(0, 0, 8)) : mesh.Move(mesh.Faces[end].Loop, new Vec3(0, 0, 8)));

        joined.Volume().ShouldBe(5 * 5 * 15, 1e-9);
        // The cubes end at z = 2.5 and start again at z = 7.5, so an edge from one to the other shows that they are one body.
        joined.Faces.Values.SelectMany(f => Loops.Edges(f.Loop)).Select(e => (joined.Vertices[e.Low].Z, joined.Vertices[e.High].Z))
            .ShouldContain(z => Math.Min(z.Item1, z.Item2) < 3 && Math.Max(z.Item1, z.Item2) > 7);
        ShouldBeSound(Applied(joined.Move([joined.Vertices.Keys.First()], Down)));
    }

    [Test]
    public void Extruding_out_of_the_far_side_of_an_overlapping_body_leaves_both_bodies_whole()
    {
        var (mesh, first, second) = Cubes(3);
        int end = SideOf(mesh, first, Forward);

        BodyMesh extruded = Applied(mesh.Extrude([end], new Vec3(0, 0, 10)));

        extruded.Volume().ShouldBe(2 * 125 + 250, 1e-9);
        BoundsOf(extruded, second).ShouldBe(BoundsOf(mesh, second));
        ShouldBeSound(extruded);
    }

    [Test]
    public void Deleting_a_body_together_with_a_corner_of_another_leaves_a_body_that_can_still_be_edited()
    {
        var (mesh, first, second) = Cubes(20);
        int corner = mesh.Faces[second[0]].Loop[0];

        BodyMesh edited = Applied(mesh.Delete(new Selection(vertices: [corner], faces: first)));
        for (int i = 0; i < 5; i++) edited = Applied(edited.Extrude([Facing(edited, Forward)], new Vec3(0, 0, 1)));

        ShouldBeSound(edited);
    }

    [Test]
    public void Extruding_into_a_body_cuts_a_hole_through_that_body_only()
    {
        var (mesh, first, second) = Cubes(3);
        // The rectangle is where the cubes overlap.
        var (drawn, rectangle) = WithRectangle(mesh, SideOf(mesh, first, Starboard), new Vec3(2.5, -1, 1), new Vec3(2.5, 1, 2));

        BodyMesh cut = Applied(drawn.Extrude([rectangle], new Vec3(-6, 0, 0)));

        cut.Volume().ShouldBe(250 - 2 * 1 * 5, 1e-9);
        foreach (int face in second) cut.Faces[face].Loop.ShouldBe(mesh.Faces[face].Loop);
    }

    [Test]
    public void Drawing_a_corner_where_another_body_has_a_vertex_leaves_that_body_alone()
    {
        var (mesh, first, second) = Cubes(3);
        // The second cube's corner at (2.5, 2.5, 0.5) lies on the edge of the first cube's top.
        BodyMesh drawn = WithRectangle(mesh, SideOf(mesh, first, Up), new Vec3(0.5, 2.5, -1.5), new Vec3(2.5, 2.5, 0.5)).Drawn;

        foreach (int face in second) drawn.Faces[face].Loop.ShouldBe(mesh.Faces[face].Loop);
        ShouldBeSound(drawn);
        ShouldBeSound(Applied(drawn.Move(VerticesOf(drawn, second), new Vec3(0, 0, 20))));
    }

    [Test]
    public void Bodies_moved_together_keep_their_places_when_the_mirror_plane_stops_one_of_them()
    {
        var (one, first) = BodyMesh.Empty(Centreline).WithCube(new Vec3(5, 0, 0), 5);
        var (mesh, second) = one.WithCube(new Vec3(12, 0, 20), 5);

        BodyMesh moved = Applied(mesh.Move(VerticesOf(mesh, first.Concat(second)), new Vec3(-9, 0, 0)));

        // The first body is 2.5 from the plane, so it stops after that and joins its mirror image there.
        BoundsOf(moved, [SideOf(moved, first, Starboard)]).Min.X.ShouldBe(5);
        BoundsOf(moved, second).Min.X.ShouldBe(12 - 2.5 - 2.5);
    }

    [Test]
    public void Selecting_every_face_of_a_body_deletes_it_and_its_mirror_image_and_leaves_the_others()
    {
        var (one, first) = BodyMesh.Empty(Centreline).WithCube(new Vec3(10, 0, 0), 5);
        var (mesh, _) = one.WithCube(Vec3.Zero, 5);

        BodyMesh left = Applied(mesh.Delete(new Selection(faces: first)));

        left.Bounds().ShouldBe((new Vec3(-2.5, -2.5, -2.5), new Vec3(2.5, 2.5, 2.5)));
        Applied(left.Delete(new Selection(faces: left.Faces.Keys))).IsEmpty.ShouldBeTrue();
    }

    [Test]
    [Arguments(0.0, 6.0, 2, 17.0)]
    [Arguments(0.0, 2.0, 1, 5.0)]
    [Arguments(0.5, 2.0, 1, 6.0)]
    [Arguments(0.5, 3.0, 1, 6.0)]
    [Arguments(0.5, 4.0, 2, 12.0)]
    public void A_new_body_is_mirrored_or_centred_on_the_plane_if_it_would_meet_it(double plane, double x, int bodies, double width)
    {
        Symmetry symmetry = Symmetry.Of(new MirrorPlane(Axis.X, plane));

        var (mesh, faces) = BodyMesh.Empty(symmetry).WithCube(new Vec3(x, 3, 4), 5);

        faces.Count.ShouldBe(6);
        mesh.Faces.Count.ShouldBe(6 * bodies);
        var (min, max) = mesh.Bounds();
        (max.X - min.X).ShouldBe(width);
        foreach (double side in new[] { min.X, max.X, min.Y, max.Y, min.Z, max.Z }) Math.Abs(side % 1).ShouldBe(0.5);
        ShouldBeSound(mesh);
    }

    [Test]
    public void Coinciding_pairs_of_bodies_stay_symmetric()
    {
        var (one, first) = BodyMesh.Empty(Centreline).WithCube(new Vec3(8, 0, 0), 5);
        var (mesh, _) = one.WithCube(new Vec3(8, 0, 0), 5);
        ShouldBeSound(mesh);

        BodyMesh moved = Applied(mesh.Move(VerticesOf(mesh, first), new Vec3(4, 0, 0)));

        moved.Bounds().Max.X.ShouldBe(14.5);
        moved.Bounds().Min.X.ShouldBe(-14.5);
        ShouldBeSound(moved);
    }

    [Test]
    public void Double_clicking_selects_the_body_and_double_clicking_again_the_one_inside_it()
    {
        var (one, outer) = BodyMesh.Empty(Symmetry.None).WithCube(Vec3.Zero, 9);
        var (mesh, inner) = one.WithCube(Vec3.Zero, 3);
        var editor = new EditorDriver(mesh, new PerspectiveView(new Vec3(12, 16, -14), Vec3.Zero));

        editor.DoubleClick(Vec3.Zero);
        editor.Session.Selection.Faces.ShouldBe(outer, ignoreOrder: true);
        editor.DoubleClick(Vec3.Zero);
        editor.Session.Selection.Faces.ShouldBe(inner, ignoreOrder: true);
        editor.Overlay.Labels.Select(l => l.Text).Distinct().ShouldBe(["3 m"]);
        editor.DoubleClick(Vec3.Zero);
        editor.Session.Selection.Faces.ShouldBe(outer, ignoreOrder: true);
    }

    [Test]
    public void Selecting_a_face_after_placing_a_body_goes_back_to_deform_unless_the_player_chose_scale()
    {
        var (mesh, cube) = BodyMesh.Empty(Symmetry.None).WithCube(Vec3.Zero, 5);
        var editor = new EditorDriver(mesh, new PerspectiveView(new Vec3(9, 12, -12), Vec3.Zero));

        editor.Session.StartScalingNewBody(cube);
        editor.Click(new Vec3(2, 2.5, 2));
        editor.Session.Selection.Faces.Count().ShouldBe(1);
        editor.Session.GizmoMode.ShouldBe(GizmoMode.Move);

        editor.Session.SetGizmoMode(GizmoMode.Scale);
        editor.Click(new Vec3(2.5, -2, 2));
        editor.Session.GizmoMode.ShouldBe(GizmoMode.Scale);
    }

    [Test]
    [Arguments(SnapStep.Blocks, 1.0)]
    [Arguments(SnapStep.Fine, 0.25)]
    public void Scaling_moves_the_sides_of_a_body_by_whole_steps(SnapStep snapping, double step)
    {
        var (mesh, cube) = BodyMesh.Empty(Symmetry.None).WithCube(Vec3.Zero, 5);
        var editor = new EditorDriver(mesh, new PerspectiveView(new Vec3(9, 12, -12), Vec3.Zero));
        editor.Session.StartScalingNewBody(cube);

        editor.Press(editor.PixelsFrom(Vec3.Zero, Axis.Y, 90));
        foreach (double pulled in new[] { 100, 117, 140, 171, 200, 30, 2 })
        {
            editor.PointAt(editor.PixelsFrom(Vec3.Zero, Axis.Y, pulled), snapping);
            double top = editor.Mesh.Bounds().Max.Y;
            ((top - 2.5) / step % 1).ShouldBe(0, 1e-6);
            top.ShouldBeGreaterThan(0);
        }
    }
}
