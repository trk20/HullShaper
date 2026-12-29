using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class EditorSessionTests
{
    private static readonly Vec3 Centre = new(0, 2, 2.5), Corner = new(2, 4, 0), Side = new(2, 2, 2.5);

    /// <summary>Editor for the box, seen from above beyond its +x, -z corner, so the +x side, the top and the back are in view.</summary>
    private static EditorDriver Editor(BodyMesh? mesh = null) => new(mesh ?? Box(), new PerspectiveView(eye: new Vec3(6, 9, -6), target: Centre));

    [Test]
    public void Clicking_a_vertex_selects_it_and_highlights_its_mirror_image()
    {
        EditorDriver editor = Editor();
        int corner = VertexAt(editor.Mesh, Corner);

        editor.Click(Corner);

        editor.Session.Selection.Items.ShouldBe([new VertexPick(corner)]);
        editor.Overlay.Points.ShouldContain(p => p.Role == OverlayRole.MirrorImage && (p.At - new Vec3(-2, 4, 0)).Length < 1e-9);
    }

    [Test]
    public void A_vertex_hidden_behind_the_body_is_not_picked()
    {
        EditorDriver editor = Editor();
        int hidden = VertexAt(editor.Mesh, new Vec3(-2, 0, 5));

        editor.Click(new Vec3(-2, 0, 5));

        editor.Session.Selection.Items.ShouldNotContain(new VertexPick(hidden));
    }

    [Test]
    public void Dragging_an_arrow_moves_the_selection_and_its_mirror_as_one_edit()
    {
        EditorDriver editor = Editor();
        editor.Click(Corner);

        editor.DragArrow(Corner, Axis.Y, 1);

        editor.Mesh.Bounds().Max.Y.ShouldBe(5);
        VertexAt(editor.Mesh, new Vec3(2, 5, 0));
        VertexAt(editor.Mesh, new Vec3(-2, 5, 0));
        editor.Document.UndoSteps.ShouldBe(1);
    }

    [Test]
    public void Drags_snap_to_whole_blocks_or_to_quarters_or_not_at_all()
    {
        EditorDriver editor = Editor();
        editor.Click(Corner);

        editor.DragArrow(Corner, Axis.Y, 0.9);
        editor.Mesh.Bounds().Max.Y.ShouldBe(5);

        editor.DragArrow(new Vec3(2, 5, 0), Axis.Y, 0.8, SnapStep.Fine);
        editor.Mesh.Bounds().Max.Y.ShouldBe(5.75);

        editor.DragArrow(new Vec3(2, 5.75, 0), Axis.Y, 0.9, SnapStep.Off);
        editor.Mesh.Bounds().Max.Y.ShouldBe(6.65, 0.002);
    }

    [Test]
    public void Undoing_the_edit_under_a_drag_drops_the_drag()
    {
        EditorDriver editor = Editor();
        editor.Click(Corner);
        editor.DragArrow(Corner, Axis.Y, 1);

        editor.HoldArrow(new Vec3(2, 5, 0), Axis.Y, 1);
        editor.Document.Undo();
        editor.PointAt(new Vec3(2, 7, 0));
        editor.Release();

        editor.Session.IsDragging.ShouldBeFalse();
        editor.Mesh.Bounds().Max.Y.ShouldBe(4);
        editor.Document.UndoSteps.ShouldBe(0);
    }

    [Test]
    public void Undoing_the_edit_under_a_line_being_drawn_drops_the_line()
    {
        EditorDriver editor = Editor();
        editor.Session.SetTool(EditorTool.Rectangle);
        editor.Click(new Vec3(2, 1, 1));
        editor.Click(new Vec3(2, 3, 4));
        editor.Session.SetTool(EditorTool.Line);
        editor.Click(new Vec3(2, 2, 2));
        editor.Amounts.ShouldNotBeEmpty();

        editor.Document.Undo();
        editor.Session.ApplyAmounts();
        editor.PointAt(new Vec3(2, 2, 3));
        _ = editor.Overlay;

        editor.Amounts.ShouldBeEmpty();
        editor.Document.UndoSteps.ShouldBe(0);
        Surface(editor.Mesh).ShouldBe(Surface(Box()));
    }

    [Test]
    public void Cancelling_a_drag_puts_the_mesh_back()
    {
        BodyMesh box = Box();
        EditorDriver editor = Editor(box);
        editor.Click(Corner);

        editor.HoldArrow(Corner, Axis.Y, 1);
        editor.Mesh.Bounds().Max.Y.ShouldBe(5);
        editor.Session.Cancel();
        editor.Release();

        editor.Mesh.ShouldBeSameAs(box);
    }

    [Test]
    public void An_armed_extrude_pulls_out_the_selected_face_and_its_mirror()
    {
        EditorDriver editor = Editor();
        editor.Click(Side);
        editor.Session.Selection.Items.ShouldHaveSingleItem().ShouldBeOfType<FacePick>();

        editor.Session.ToggleExtrude();
        editor.DragArrow(Side, Axis.X, 1);

        editor.Mesh.Volume().ShouldBe(120, 1e-9);
        editor.Mesh.Bounds().Min.X.ShouldBe(-3);
        editor.Session.ExtrudeArmed.ShouldBeFalse();
    }

    [Test]
    public void An_armed_extrude_also_starts_from_the_centre_handle()
    {
        EditorDriver editor = Editor();
        editor.Click(Side);

        editor.Session.ToggleExtrude();
        editor.Drag(Side, Side + new Vec3(2, 0, 0));

        editor.Session.ExtrudeArmed.ShouldBeFalse();
        editor.Mesh.Faces.Count.ShouldBe(14);
    }

    [Test]
    public void Extrude_without_a_face_waits_for_one_and_goes_back_to_deform_afterwards()
    {
        EditorDriver editor = Editor();

        editor.Session.ToggleExtrude();
        editor.Session.Prompt.ShouldContain("Select a face");
        // With no face yet there is no gizmo, so a drag from where it would be leaves the body where it is.
        editor.DragArrow(Centre, Axis.Z, 1);
        editor.Mesh.Bounds().Max.Z.ShouldBe(5);

        editor.Session.Cancel();
        editor.Session.ToggleExtrude();
        editor.Click(new Vec3(2, 3.9, 0.1));
        editor.Session.Selection.Items.ShouldBe([new FacePick(Facing(editor.Mesh, Starboard))]);
        editor.Session.ExtrudeArmed.ShouldBeTrue();
        editor.DragArrow(Side, Axis.X, 1);

        editor.Mesh.Volume().ShouldBe(120, 1e-9);
        editor.Session.ExtrudeArmed.ShouldBeFalse();
        editor.Session.GizmoMode.ShouldBe(GizmoMode.Move);
    }

    [Test]
    public void Deselecting_goes_back_to_deform_and_selecting_something_else_does_not()
    {
        EditorDriver editor = Editor();
        editor.Click(Corner);
        editor.Session.SetGizmoMode(GizmoMode.Rotate);

        editor.Click(new Vec3(2, 4, 5));
        editor.Session.GizmoMode.ShouldBe(GizmoMode.Rotate);
        editor.Click(new Vec3(-10, 4, 10));
        editor.Session.Selection.IsEmpty.ShouldBeTrue();
        editor.Session.GizmoMode.ShouldBe(GizmoMode.Move);

        editor.Click(Side);
        editor.Session.ToggleExtrude();
        editor.Click(new Vec3(-10, 4, 10));
        editor.Session.ExtrudeArmed.ShouldBeFalse();
    }

    [Test]
    public void A_rectangle_across_the_mirror_plane_snaps_to_block_boundaries_and_is_centred_on_the_plane()
    {
        EditorDriver editor = Editor();
        editor.Session.SetTool(EditorTool.Rectangle);

        editor.Click(new Vec3(-0.5, 4, 1.5));
        editor.Click(new Vec3(1.2, 4, 3.5));

        editor.Mesh.Faces.Count.ShouldBe(10);
        VertexAt(editor.Mesh, new Vec3(-1.5, 4, 1.5));
        VertexAt(editor.Mesh, new Vec3(1.5, 4, 3.5));
        editor.Session.Tool.ShouldBe(EditorTool.Rectangle);
    }

    [Test]
    public void A_rectangle_beside_the_mirror_plane_is_drawn_on_both_sides_of_it()
    {
        EditorDriver editor = Editor();
        editor.Session.SetTool(EditorTool.Rectangle);

        editor.Click(new Vec3(0.5, 4, 1.5));
        editor.Click(new Vec3(1.5, 4, 3.5));

        Vec3[] corners = RectangleCorners(new Vec3(0.5, 4, 1.5), new Vec3(1.5, 4, 3.5));
        FaceWithCorners(editor.Mesh, corners);
        FaceWithCorners(editor.Mesh, [.. corners.Select(Mirrored)]);
    }

    [Test]
    public void A_point_near_a_mirror_plane_through_the_middle_of_a_block_snaps_onto_the_plane()
    {
        EditorDriver editor = Editor();
        editor.Session.SetTool(EditorTool.Point);

        editor.Click(new Vec3(0.2, 4, 1.4));

        editor.Mesh.Faces.Values.SelectMany(f => f.Sketch).ShouldHaveSingleItem().Points.ShouldBe([new Vec3(0, 4, 1.5)]);
    }

    [Test]
    public void A_point_placed_off_centre_stays_loose_until_its_arrow_pulls_the_face_out()
    {
        EditorDriver editor = Editor();
        editor.Session.SetTool(EditorTool.Point);

        editor.Click(new Vec3(1.4, 4, 2.4));
        editor.Mesh.Faces.Count.ShouldBe(6);
        editor.Mesh.Faces.Values.SelectMany(f => f.Sketch).Count().ShouldBe(2);

        editor.Session.SetTool(EditorTool.Select);
        editor.Click(new Vec3(1.5, 4, 2.5));
        editor.Session.Selection.Items.ShouldBe([new SketchPointPick(new Vec3(1.5, 4, 2.5))]);
        editor.DragArrow(new Vec3(1.5, 4, 2.5), Axis.Y, 1);

        editor.Document.UndoSteps.ShouldBe(2);
        editor.Mesh.Volume().ShouldBeGreaterThan(80);
        editor.Mesh.VertexAt(new Vec3(-1.5, 5, 2.5)).ShouldNotBeNull();
        editor.Mesh.Faces.Values.SelectMany(f => f.Sketch).ShouldBeEmpty();

        // The point stays selected, so a second drag carries on with it and doesn't move the whole body.
        editor.Session.Selection.Items.ShouldBe([new VertexPick(VertexAt(editor.Mesh, new Vec3(1.5, 5, 2.5)))]);
        editor.DragArrow(new Vec3(1.5, 5, 2.5), Axis.Y, 1);
        editor.Mesh.VertexAt(new Vec3(1.5, 6, 2.5)).ShouldNotBeNull();
        editor.Mesh.Bounds().Min.Y.ShouldBe(0);
    }

    [Test]
    public void Pulling_out_a_loose_line_that_crosses_an_edge_moves_the_whole_line_with_its_crossing()
    {
        BodyMesh box = Box();
        BodyMesh split = Applied(box.Draw(Facing(box, Starboard), Shape.Line([new Vec3(2, 2, 0), new Vec3(2, 2, 5)])));
        int upperSide = Facing(split, Starboard, p => p.Y >= 2);
        EditorDriver editor = Editor(Applied(split.Sketch(upperSide, Shape.Line([new Vec3(2, 3, 2.5), new Vec3(2, 1, 2.5)]))));

        editor.Click(new Vec3(2, 2.5, 2.5));
        editor.Session.Selection.Items.ShouldBe([new SketchLinePick(new Vec3(2, 3, 2.5), new Vec3(2, 1, 2.5))]);
        editor.DragArrow(Side, Axis.X, 1);

        foreach (double y in new[] { 1.0, 2, 3 }) editor.Mesh.VertexAt(new Vec3(3, y, 2.5)).ShouldNotBeNull();
        editor.Mesh.VertexAt(Side).ShouldBeNull();
        editor.Session.Selection.Edges.Count().ShouldBe(2);
    }

    [Test]
    public void Lines_drawn_without_snapping_meet_at_their_loose_ends_and_close_a_shape_to_extrude()
    {
        EditorDriver editor = Editor();
        editor.Session.SetTool(EditorTool.Line);
        Vec3[] corners = [new(2, 1.13, 1.21), new(2, 3.07, 1.36), new(2, 2.12, 3.84)];
        foreach (var (from, to) in corners.Select((p, i) => (p, corners[(i + 1) % 3])))
        {
            // Off by a few centimetres, which is a few pixels here.
            editor.Click(from + new Vec3(0, 0.02, 0.01), SnapStep.Off);
            editor.Click(to + new Vec3(0, -0.01, 0.02), SnapStep.Off);
        }
        editor.Mesh.Faces.Values.SelectMany(f => f.Sketch).ShouldBeEmpty();

        editor.Session.SetTool(EditorTool.Select);
        Vec3 middle = (corners[0] + corners[1] + corners[2]) / 3;
        editor.Click(middle);
        editor.Session.Selection.Faces.ShouldHaveSingleItem();
        editor.Session.ToggleExtrude();
        editor.DragArrow(middle, Axis.X, 1);

        double area = (corners[1] - corners[0]).Cross(corners[2] - corners[0]).Length / 2;
        editor.Mesh.Volume().ShouldBe(80 + 2 * area, 0.3);
    }

    [Test]
    public void The_arrows_of_a_selected_face_point_out_of_the_body()
    {
        EditorDriver editor = Editor();
        editor.Click(new Vec3(1, 2, 0));
        editor.Session.Selection.Items.ShouldBe([new FacePick(Facing(editor.Mesh, Aft))]);

        editor.DragArrow(new Vec3(0, 2, 0), Axis.Z, -1, side: -1);

        editor.Mesh.Volume().ShouldBe(96, 1e-9);
        editor.Mesh.VertexAt(new Vec3(2, 4, -1)).ShouldNotBeNull();
    }

    [Test]
    [Arguments(150, 0, 2.0)]
    [Arguments(0, 150, 2.0)]
    [Arguments(-150, 0, 0.5)]
    [Arguments(0, -150, 0.5)]
    public void The_uniform_scale_handle_grows_the_body_when_dragged_right_or_up_and_shrinks_it_left_or_down(double right, double up, double factor)
    {
        EditorDriver editor = Editor();
        editor.Session.SetGizmoMode(GizmoMode.Scale);
        ScreenPoint centre = editor.OnScreen(Centre);

        editor.Drag(centre, new ScreenPoint(centre.X + right, centre.Y + up), SnapStep.Off);

        var (min, max) = editor.Mesh.Bounds();
        (max - min).ShouldBe(Size(Box()) * factor);
        ((min + max) / 2).ShouldBe(Centre);
    }

    [Test]
    public void Pulling_an_axis_scale_handle_towards_the_centre_shortens_the_body_by_whole_blocks()
    {
        EditorDriver editor = Editor();
        editor.Session.SetGizmoMode(GizmoMode.Scale);

        editor.Drag(editor.PixelsFrom(Centre, Axis.Y, 100), editor.PixelsFrom(Centre, Axis.Y, 50));

        editor.Mesh.Bounds().ShouldBe((new Vec3(-2, 1, 0), new Vec3(2, 3, 5)));
    }

    [Test]
    public void A_short_drag_that_starts_near_the_centre_of_the_uniform_scale_handle_barely_changes_the_size()
    {
        EditorDriver editor = Editor();
        editor.Session.SetGizmoMode(GizmoMode.Scale);
        ScreenPoint centre = editor.OnScreen(Centre);

        editor.Drag(new ScreenPoint(centre.X + 2, centre.Y), new ScreenPoint(centre.X + 12, centre.Y));

        editor.Mesh.Volume().ShouldBe(80);
    }

    [Test]
    public void With_nothing_selected_the_move_gizmo_moves_the_whole_body_but_not_off_the_mirror_plane()
    {
        EditorDriver editor = Editor();

        editor.DragArrow(Centre, Axis.X, 1);
        editor.Mesh.Bounds().ShouldBe((new Vec3(-2, 0, 0), new Vec3(2, 4, 5)));

        editor.DragArrow(Centre, Axis.Z, 1);
        editor.Mesh.Bounds().ShouldBe((new Vec3(-2, 0, 1), new Vec3(2, 4, 6)));
    }

    [Test]
    public void A_box_dragged_left_to_right_selects_what_it_covers_and_one_dragged_right_to_left_also_what_it_touches()
    {
        EditorDriver editor = Editor();
        ScreenPoint corner = editor.OnScreen(Corner);
        int vertex = VertexAt(editor.Mesh, Corner);

        editor.Drag(new ScreenPoint(corner.X - 10, corner.Y - 10), new ScreenPoint(corner.X + 10, corner.Y + 10));
        editor.Session.Selection.Items.ShouldBe([new VertexPick(vertex)]);
        editor.Session.Cancel();

        editor.Drag(new ScreenPoint(corner.X + 10, corner.Y + 10), new ScreenPoint(corner.X - 10, corner.Y - 10));
        editor.Session.Selection.Vertices.ShouldBe([vertex]);
        editor.Session.Selection.Faces.Count().ShouldBe(3);

        editor.Drag(new ScreenPoint(-10000, -10000), new ScreenPoint(10000, 10000));
        editor.Session.Selection.Vertices.Count().ShouldBe(8);
        editor.Session.Selection.Faces.Count().ShouldBe(6);
    }

    [Test]
    public void A_line_between_two_corners_of_a_bent_face_makes_an_edge_there()
    {
        BodyMesh box = Box();
        BodyMesh bent = Applied(box.Move([VertexAt(box, new Vec3(2, 4, 5))], Port));
        EditorDriver editor = Editor(bent);
        editor.Session.SetTool(EditorTool.Line);

        editor.Click(Corner);
        editor.Click(new Vec3(2, 0, 5));

        editor.Mesh.Faces.Count.ShouldBe(bent.Faces.Count + 2);
        FaceWithCorners(editor.Mesh, Corner, new Vec3(2, 0, 0), new Vec3(2, 0, 5));
    }

    [Test]
    public void The_centre_handle_moves_a_corner_outwards_under_three_mirror_planes()
    {
        Symmetry planes = Symmetry.Of(new MirrorPlane(Axis.X, 0), new MirrorPlane(Axis.Y, 2), new MirrorPlane(Axis.Z, 2.5));
        EditorDriver editor = Editor(Box(planes));
        editor.Click(Corner);
        editor.Click(Corner);
        editor.TypeInEach("1", "2", "3");
        editor.Session.ApplyAmounts();

        editor.Mesh.Bounds().ShouldBe((new Vec3(-3, -2, -3), new Vec3(3, 6, 8)));
    }
}
