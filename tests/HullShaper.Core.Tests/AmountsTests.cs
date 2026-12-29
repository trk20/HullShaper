using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class AmountsTests
{
    private const char Backspace = '\b';

    private static readonly Vec3 Centre = new(0, 2, 2.5), Corner = new(2, 4, 0), Side = new(2, 2, 2.5);

    /// <summary>Editor seen from above beyond the box's +x, -z corner, so its +x side, its top and its back are in view.</summary>
    private static EditorDriver Editor(BodyMesh mesh) => new(mesh, new PerspectiveView(eye: new Vec3(6, 9, -6), target: Centre));

    private static EditorDriver WithCornerSelected()
    {
        EditorDriver editor = Editor(Box());
        editor.Click(Corner);
        return editor;
    }

    private static EditorDriver ScalingWholeBox()
    {
        EditorDriver editor = Editor(Box());
        editor.Session.StartScalingNewBody([.. editor.Mesh.Faces.Keys]);
        return editor;
    }

    private static EditorDriver Drawing(EditorTool tool, BodyMesh mesh)
    {
        EditorDriver editor = Editor(mesh);
        editor.Session.SetTool(tool);
        return editor;
    }

    /// <summary>Box 8 wide, 4 high and 8 long.</summary>
    private static BodyMesh BigBox(Symmetry symmetry) => Box(new Vec3(-4, 0, 0), new Vec3(4, 4, 8), symmetry);

    [Test]
    public void A_distance_typed_for_a_clicked_arrow_moves_the_selection_by_it()
    {
        EditorDriver editor = WithCornerSelected();
        editor.Click(editor.OnArrow(Corner, Axis.Y));
        editor.Amounts.ShouldBe(["Y 0 m"]);

        editor.Type("1.37");
        editor.Mesh.Bounds().Max.Y.ShouldBe(5.37, 1e-9);
        editor.Document.UndoSteps.ShouldBe(0);
        editor.Session.ApplyAmounts();

        VertexAt(editor.Mesh, new Vec3(2, 5.37, 0));
        VertexAt(editor.Mesh, new Vec3(-2, 5.37, 0));
        editor.Document.UndoSteps.ShouldBe(1);
        editor.Amounts.ShouldBeEmpty();
    }

    [Test]
    public void A_number_typed_during_a_drag_replaces_the_pointers_distance_and_stays_open_when_the_handle_is_let_go()
    {
        EditorDriver editor = WithCornerSelected();
        editor.HoldArrow(Corner, Axis.Y, 2);
        editor.Type("0.5");
        editor.PointAt(editor.OnArrow(Corner, Axis.Y) + new Vec3(0, 3, 0));
        editor.Release();

        editor.Mesh.Bounds().Max.Y.ShouldBe(4.5, 1e-9);
        editor.Document.UndoSteps.ShouldBe(0);

        // An emptied field takes the pointer's distance.
        editor.Type($"{Backspace}{Backspace}{Backspace}");
        editor.Amounts.ShouldBe(["Y  m"]);
        editor.Session.ApplyAmounts();
        editor.Mesh.Bounds().Max.Y.ShouldBe(7);
    }

    [Test]
    public void A_number_typed_after_a_drag_changes_the_drag_in_the_same_undo_step()
    {
        EditorDriver editor = WithCornerSelected();
        editor.DragArrow(Corner, Axis.Y, 2);
        editor.Amounts.ShouldBe(["Y 2 m"]);
        editor.Document.Current.Bounds().Max.Y.ShouldBe(6);

        editor.Type("3.5");
        editor.Session.ApplyAmounts();

        editor.Document.Current.Bounds().Max.Y.ShouldBe(7.5, 1e-9);
        editor.Document.UndoSteps.ShouldBe(1);
        editor.Document.Undo();
        editor.Mesh.Bounds().Max.Y.ShouldBe(4);
    }

    [Test]
    public void Moving_the_caret_first_adds_to_the_dragged_number_instead_of_replacing_it()
    {
        EditorDriver editor = WithCornerSelected();
        editor.DragArrow(Corner, Axis.Y, 3);

        editor.Press(TextKey.Right);
        editor.Type(".125");
        editor.Amounts.ShouldBe(["Y 3.125 m"]);
        editor.Session.ApplyAmounts();

        editor.Mesh.Bounds().Max.Y.ShouldBe(7.125, 1e-9);
    }

    [Test]
    public void The_text_is_edited_at_the_caret()
    {
        EditorDriver editor = WithCornerSelected();
        editor.Click(editor.OnArrow(Corner, Axis.Y));
        editor.Type("125");

        editor.Press(TextKey.Left, TextKey.Left);
        editor.Type(".");
        Text().ShouldBe("1.25");
        editor.Press(TextKey.Home, TextKey.Delete);
        editor.Type("3");
        Text().ShouldBe("3.25");
        editor.Session.PlaceCaret(field: 0, position: 3, extend: false);
        editor.Type($"{Backspace}7");
        Text().ShouldBe("3.75");
        editor.Session.PlaceCaret(field: 0, position: 1, extend: false);
        editor.Session.PlaceCaret(field: 0, position: 4, extend: true);
        editor.Session.SelectedText.ShouldBe(".75");
        editor.Type("0");
        Text().ShouldBe("30");
        editor.Press(TextKey.SelectAll);
        editor.Type("2");
        Text().ShouldBe("2");
        editor.Mesh.Bounds().Max.Y.ShouldBe(6);

        string Text() => editor.Session.Amounts.Single().Text;
    }

    [Test]
    public void Only_characters_that_keep_the_text_a_number_are_typed()
    {
        EditorDriver editor = WithCornerSelected();
        editor.Click(editor.OnArrow(Corner, Axis.Y));
        editor.Type("1.x5.2");
        editor.Amounts.ShouldBe(["Y 1.52 m"]);
        editor.Type("-");
        editor.Amounts.ShouldBe(["Y 1.52 m"]);
        editor.Press(TextKey.Home);
        editor.Type("-");
        editor.Amounts.ShouldBe(["Y -1.52 m"]);
    }

    [Test]
    public void Placing_the_caret_in_a_rounded_number_changes_nothing()
    {
        EditorDriver editor = ScalingWholeBox();
        editor.Click(editor.OnArrow(Centre, Axis.Z));
        editor.Type("7.0001");
        editor.Session.PlaceCaret(field: 1, position: 2, extend: false);
        editor.Amounts.ShouldBe(["Z 7.0001 m", "× 1.4"]);
        editor.Session.ApplyAmounts();

        Size(editor.Mesh).Z.ShouldBe(7.0001, 1e-9);
    }

    [Test]
    public void Cancelling_after_a_drag_drops_what_was_typed_and_keeps_the_drag()
    {
        EditorDriver editor = WithCornerSelected();
        editor.DragArrow(Corner, Axis.Y, 2);
        editor.Type("9");
        editor.Session.Cancel();

        editor.Mesh.Bounds().Max.Y.ShouldBe(6);
        editor.Session.Selection.IsEmpty.ShouldBeFalse();
        editor.Amounts.ShouldBeEmpty();
        editor.Document.UndoSteps.ShouldBe(1);
    }

    [Test]
    public void Undoing_a_drag_closes_its_amounts()
    {
        EditorDriver editor = WithCornerSelected();
        editor.DragArrow(Corner, Axis.Y, 2);
        editor.Document.Undo();

        editor.Amounts.ShouldBeEmpty();
        editor.Mesh.Bounds().Max.Y.ShouldBe(4);
    }

    [Test]
    public void Positive_distances_go_the_way_that_the_arrow_points()
    {
        var side = new Vec3(-2, 2, 2.5);
        var editor = new EditorDriver(Box(), new PerspectiveView(eye: new Vec3(-7, 6, 9), target: Centre));
        editor.Click(side);
        editor.Click(editor.OnArrow(side, Axis.X, side: -1));

        editor.Type("3");
        editor.Session.ApplyAmounts();

        editor.Mesh.Bounds().Min.X.ShouldBe(-5);
        editor.Mesh.Bounds().Max.X.ShouldBe(5);
    }

    [Test]
    public void Tab_moves_between_the_axes_of_a_free_move()
    {
        EditorDriver editor = WithCornerSelected();
        editor.Click(Corner);

        editor.TypeInEach("1", "2");
        editor.Session.NextAmount(backwards: true);
        editor.Type("1.5");
        editor.Session.ApplyAmounts();

        // The corner faces +x, +y and -z, so positive distances go that way.
        VertexAt(editor.Mesh, new Vec3(3.5, 6, 0));
    }

    [Test]
    [Arguments("8", 8.0)]
    [Arguments("2.5", 2.5)]
    public void Scaling_along_an_axis_takes_a_size_in_metres(string typed, double length)
    {
        EditorDriver editor = ScalingWholeBox();
        editor.Click(editor.OnArrow(Centre, Axis.Z));
        editor.Amounts.ShouldBe(["Z 5 m", "× 1"]);

        editor.Type(typed);
        editor.Session.ApplyAmounts();

        Size(editor.Mesh).ShouldBe(new Vec3(4, 4, length));
    }

    [Test]
    public void Scaling_every_axis_takes_a_factor_or_the_size_along_an_axis()
    {
        EditorDriver editor = ScalingWholeBox();
        editor.Click(Centre);
        editor.Type("2");
        editor.Amounts.ShouldBe(["× 2", "X 8 m", "Y 8 m", "Z 10 m"]);

        // The factor and the sizes give the same scale, so the last that is typed is used.
        editor.Session.NextAmount(backwards: true);
        editor.Type("15");
        editor.Amounts.ShouldBe(["× 3", "X 12 m", "Y 12 m", "Z 15 m"]);
        editor.Session.ApplyAmounts();

        Size(editor.Mesh).ShouldBe(new Vec3(12, 12, 15));
    }

    [Test]
    public void Rotating_takes_an_angle()
    {
        EditorDriver editor = ScalingWholeBox();
        editor.Session.SetGizmoMode(GizmoMode.Rotate);
        editor.Click(FrontOfRing(editor, OverlayRole.AxisX));
        editor.Amounts.ShouldBe(["0°"]);

        editor.Type("-90");
        editor.Session.ApplyAmounts();

        Size(editor.Mesh).X.ShouldBe(4, 1e-6);
        Size(editor.Mesh).Y.ShouldBe(5, 1e-6);
        Size(editor.Mesh).Z.ShouldBe(4, 1e-6);
    }

    [Test]
    public void A_scale_of_zero_is_refused_and_leaves_the_box_open()
    {
        EditorDriver editor = ScalingWholeBox();
        editor.Click(editor.OnArrow(Centre, Axis.Z));
        editor.Type("0");
        editor.Session.ApplyAmounts();

        editor.Session.Notice!.Text.ShouldBe(Refusal.NotPositive.Reason);
        editor.Amounts.ShouldBe(["Z 0 m", "× 1"]);
        editor.Document.UndoSteps.ShouldBe(0);

        editor.Type(".5");
        editor.Session.ApplyAmounts();
        Size(editor.Mesh).Z.ShouldBe(0.5, 1e-9);
    }

    [Test]
    public void A_typed_size_in_the_kilometres_is_refused()
    {
        EditorDriver editor = ScalingWholeBox();
        editor.Click(editor.OnArrow(Centre, Axis.Z));
        editor.Type("99999999");
        editor.Session.ApplyAmounts();

        editor.Session.Notice!.Text.ShouldBe(GizmoDrag.TooFar.Reason);
        editor.Document.UndoSteps.ShouldBe(0);
    }

    [Test]
    public void Cancelling_puts_the_mesh_and_the_selection_back()
    {
        EditorDriver editor = WithCornerSelected();
        BodyMesh before = editor.Mesh;
        EditorSelection selection = editor.Session.Selection;
        editor.Click(editor.OnArrow(Corner, Axis.Y));
        editor.Type("3");
        editor.Session.Cancel();

        editor.Mesh.ShouldBeSameAs(before);
        editor.Session.Selection.Items.ShouldBe(selection.Items);
        editor.Amounts.ShouldBeEmpty();
        editor.Document.UndoSteps.ShouldBe(0);
    }

    [Test]
    public void Clicking_somewhere_else_applies_what_was_typed()
    {
        EditorDriver editor = WithCornerSelected();
        editor.Click(editor.OnArrow(Corner, Axis.Y));
        editor.Type("1");
        editor.Click(Side);

        editor.Mesh.Bounds().Max.Y.ShouldBe(5);
        editor.Session.Selection.Items.ShouldHaveSingleItem().ShouldBeOfType<FacePick>();
        editor.Document.UndoSteps.ShouldBe(1);
    }

    [Test]
    public void A_drag_shows_the_distance_that_the_mirror_let_it_move()
    {
        EditorDriver editor = WithCornerSelected();
        editor.HoldArrow(Corner, Axis.X, -5);

        // The corner is 2 m from the mirror plane, and can't cross it.
        VertexAt(editor.Mesh, new Vec3(0, 4, 0));
        editor.Amounts.ShouldBe(["X -2 m"]);
    }

    [Test]
    public void A_drag_shows_the_distance_that_it_moved_before_it_joined_another_body()
    {
        var (mesh, _) = BodyMesh.Empty(Symmetry.None).WithCube(Vec3.Zero, 5);
        (mesh, _) = mesh.WithCube(new Vec3(0, 0, 12), 5);
        var editor = new EditorDriver(mesh, new PerspectiveView(eye: new Vec3(9, 9, 12), target: new Vec3(0, 0, 4)));
        var front = new Vec3(0, 0, 2.5);
        editor.Click(front);
        editor.HoldArrow(front, Axis.Z, 9);

        // The gap between the cubes is 7 m.
        editor.Amounts.ShouldBe(["Z 7 m"]);
        editor.Release();
        editor.Session.BodyCount.ShouldBe(1);

        // The dragged face is gone, so closing its amounts can't select it again.
        editor.Session.Cancel();
        editor.Session.Selection.Faces.ShouldAllBe(f => editor.Mesh.Faces.ContainsKey(f));
        editor.Overlay.Lines.ShouldNotBeEmpty();
    }

    [Test]
    public void A_rectangle_takes_a_typed_length_and_the_other_from_the_pointer()
    {
        EditorDriver editor = Drawing(EditorTool.Rectangle, BigBox(Symmetry.None));
        editor.Click(new Vec3(2.5, 4, 1.5));
        editor.PointAt(new Vec3(-0.5, 4, 3.5));
        editor.Amounts.ShouldBe(["X 3 m", "Z 2 m"]);

        editor.Session.NextAmount(backwards: false);
        editor.Type("4.25");
        editor.PointAt(new Vec3(-1.5, 4, 2.5));
        editor.Amounts.ShouldBe(["X 4 m", "Z 4.25 m"]);
        editor.Session.ApplyAmounts();

        VertexAt(editor.Mesh, new Vec3(2.5, 4, 1.5));
        VertexAt(editor.Mesh, new Vec3(-1.5, 4, 5.75));
        editor.Session.Tool.ShouldBe(EditorTool.Rectangle);
        editor.Amounts.ShouldBeEmpty();
    }

    [Test]
    public void The_typed_width_of_a_rectangle_across_the_mirror_is_its_full_width()
    {
        EditorDriver editor = Drawing(EditorTool.Rectangle, BigBox(Centreline));
        editor.Click(new Vec3(3.5, 4, 1.5));
        editor.PointAt(new Vec3(-1.5, 4, 3.5));
        editor.Type("3");
        editor.Session.ApplyAmounts();

        VertexAt(editor.Mesh, new Vec3(-1.5, 4, 1.5));
        VertexAt(editor.Mesh, new Vec3(1.5, 4, 3.5));
    }

    [Test]
    [Arguments("2", 1.5, 3.5)]
    [Arguments("5", -2.5, 2.5)]
    public void A_rectangle_beside_the_mirror_keeps_its_place_until_its_typed_width_reaches_across(string width, double from, double to)
    {
        EditorDriver editor = Drawing(EditorTool.Rectangle, BigBox(Centreline));
        editor.Click(new Vec3(3.5, 4, 1.5));
        editor.PointAt(new Vec3(2.5, 4, 3.5));
        editor.Type(width);
        editor.Session.ApplyAmounts();

        Vec3[] corners = RectangleCorners(new Vec3(from, 4, 1.5), new Vec3(to, 4, 3.5));
        FaceWithCorners(editor.Mesh, corners);
        FaceWithCorners(editor.Mesh, [.. corners.Select(Mirrored)]);
    }

    [Test]
    public void The_typed_length_of_a_rectangle_on_a_slope_is_measured_along_the_slope()
    {
        BodyMesh box = BigBox(Symmetry.None);
        BodyMesh ramp = Applied(box.Move([VertexAt(box, new Vec3(-4, 4, 8)), VertexAt(box, new Vec3(4, 4, 8))], new Vec3(0, 6, 0)));
        EditorDriver editor = Drawing(EditorTool.Rectangle, ramp);
        editor.Click(new Vec3(2.5, 4.375, 0.5));
        editor.PointAt(new Vec3(1.5, 5.875, 2.5));
        editor.TypeInEach("2", "5");
        editor.Session.ApplyAmounts();

        // The deck rises 3 for every 4 forward, so 5 along it is 4 forward and 3 up.
        VertexAt(editor.Mesh, new Vec3(0.5, 7.375, 4.5));
    }

    [Test]
    public void A_line_takes_a_typed_length_and_angle()
    {
        EditorDriver editor = Drawing(EditorTool.Line, BigBox(Symmetry.None));
        editor.Click(new Vec3(-1.5, 4, 1.5));
        editor.TypeInEach("5", "30");
        editor.Session.ApplyAmounts();

        IReadOnlyList<Vec3> line = editor.Mesh.Faces.Values.SelectMany(f => f.Sketch).ShouldHaveSingleItem().Points;
        Vec3 drawn = line[1] - line[0];
        drawn.Length.ShouldBe(5, 1e-5);
        // Angles are from straight ahead.
        drawn.X.ShouldBe(2.5, 1e-5);
        drawn.Z.ShouldBe(5 * Math.Sqrt(3) / 2, 1e-5);
    }

    [Test]
    public void A_line_across_the_mirror_is_refused_when_symmetry_would_change_its_typed_length()
    {
        EditorDriver editor = Drawing(EditorTool.Line, BigBox(Centreline));
        editor.Click(new Vec3(2.5, 4, 2.5));
        editor.PointAt(new Vec3(-1.5, 4, 2.5));
        editor.Type("4");
        editor.Session.ApplyAmounts();
        editor.Session.Notice!.Text.ShouldBe(Refusal.ShapeNotSymmetric.Reason);
        editor.Document.UndoSteps.ShouldBe(0);

        editor.Type($"{Backspace}5");
        editor.Session.ApplyAmounts();
        editor.Document.UndoSteps.ShouldBe(1);
    }

    /// <summary>Point on a rotation ring that is closest to the camera, where no other ring crosses it.</summary>
    private static Vec3 FrontOfRing(EditorDriver editor, OverlayRole ring) =>
        editor.Overlay.Lines.Where(l => l.Role == ring).Select(l => (l.A + l.B) / 2).MinBy(p => (p - editor.CameraPosition).Length);
}
