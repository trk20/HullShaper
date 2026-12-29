using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class DeletingTests
{
    [Test]
    public void A_drawn_rectangle_and_its_mirror_image_come_back_off()
    {
        BodyMesh box = Box();
        var (drawn, rectangle) = WithRectangle(box, Facing(box, Starboard), new Vec3(2, 1, 1), new Vec3(2, 3, 4));
        drawn.Vertices.Count.ShouldBe(16);

        Surface(Applied(drawn.Delete(new Selection(faces: [rectangle])))).ShouldBe(Surface(box));
    }

    [Test]
    public void Deleting_an_extrusions_cap_takes_the_extrusion_back_off()
    {
        BodyMesh box = Box();
        BodyMesh extruded = Applied(box.Extrude([Facing(box, Up)], new Vec3(0, 2, 0)));
        extruded.Volume().ShouldBe(box.Volume() + 4 * 5 * 2, 1e-9);

        Surface(Applied(extruded.Delete(new Selection(faces: [Facing(extruded, Up)])))).ShouldBe(Surface(box));
    }

    [Test]
    public void Deleting_a_raised_point_makes_the_face_flat_again()
    {
        BodyMesh box = Box();
        BodyMesh drawn = Applied(box.Draw(Facing(box, Up), Shape.Point(new Vec3(0, 4, 2.5))));
        int point = VertexAt(drawn, new Vec3(0, 4, 2.5));
        BodyMesh raised = Applied(drawn.Move([point], Up));

        Surface(Applied(raised.Delete(new Selection(vertices: [point])))).ShouldBe(Surface(box));
    }

    [Test]
    public void Deleting_the_edge_that_a_line_drew_joins_the_faces_beside_it()
    {
        Vec3 port = new(-2, 4, 2), starboard = new(2, 4, 2);
        BodyMesh box = Box();
        BodyMesh drawn = Applied(box.Draw(Facing(box, Up), Shape.Line([port, starboard])));
        FacesFacing(drawn, Up).Count().ShouldBe(2);

        BodyMesh deleted = Applied(drawn.Delete(new Selection(edges: [EdgeBetween(drawn, port, starboard)])));

        Surface(deleted).ShouldBe(Surface(box));
    }

    [Test]
    public void Deleting_a_rectangle_that_was_drawn_over_a_line_leaves_the_line_whole()
    {
        BodyMesh box = Box();
        BodyMesh lined = Applied(box.Draw(Facing(box, Up), Shape.Line([new Vec3(-2, 4, 2), new Vec3(2, 4, 2)])));
        Vec3[] corners = RectangleCorners(new Vec3(-1, 4, 1), new Vec3(1, 4, 3));
        BodyMesh drawn = Applied(lined.Draw(FacesFacing(lined, Up).First(), Shape.Rectangle(corners[0], corners[1], corners[2], corners[3])));

        BodyMesh deleted = Applied(drawn.Delete(new Selection(faces: FacesFacing(drawn, Up).Where(f => Corners(drawn, f).All(p => Math.Abs(p.X) <= 1)))));

        Surface(deleted).ShouldBe(Surface(lined));
    }

    [Test]
    public void A_delete_that_would_fold_a_face_back_onto_its_neighbour_is_refused()
    {
        BodyMesh bow = SampleBodies.TaperedBow();

        bow.Delete(new Selection(vertices: [VertexAt(bow, new Vec3(1.5, 1, 8))])).Refusal.ShouldBe(Refusal.FoldsFaceBack);
    }

    [Test]
    [MethodDataSource(typeof(SampleBodies), nameof(SampleBodies.Names))]
    public void Deleting_any_single_vertex_edge_or_face_leaves_a_sound_body_or_is_refused(string name)
    {
        BodyMesh mesh = SampleBodies.Named(name);
        List<Selection> each =
        [
            .. mesh.Vertices.Keys.Select(v => new Selection(vertices: [v])),
            .. mesh.Faces.Values.SelectMany(f => Loops.Edges(f.Loop)).Distinct().Select(e => new Selection(edges: [e])),
            .. mesh.Faces.Keys.Select(f => new Selection(faces: [f])),
        ];

        List<BodyMesh> left = [.. each.Select(mesh.Delete).Where(r => r.IsApplied).Select(r => r.Mesh!)];

        left.Count.ShouldBeGreaterThan(each.Count / 2);
        foreach (BodyMesh changed in left) ShouldBeSound(changed);
    }
}
