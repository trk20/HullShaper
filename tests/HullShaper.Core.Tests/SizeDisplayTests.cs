using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public sealed class SizeDisplayTests
{
    private static IReadOnlyList<GridLine> Grid(BodyMesh mesh) => SurfaceGrid.Of(mesh, MeshTriangulation.Of(mesh));

    [Test]
    public void Grid_lines_cover_every_block_boundary_on_the_surface()
    {
        BodyMesh mesh = Box(new Vec3(-3.5, -0.5, -0.5), new Vec3(3.5, 3.5, 11.5));
        List<GridLine> deck = [.. Grid(mesh).Where(l => l.Normal.Y > 0.99)];

        // The deck is 7 m by 12 m, so it has 6 inner boundaries along and 11 across.
        Inner(Axis.X, -3.5, 3.5).ShouldBe(6 * 12, 1e-6);
        Inner(Axis.Z, -0.5, 11.5).ShouldBe(11 * 7, 1e-6);

        double Inner(Axis across, double min, double max) =>
            deck.Where(l => l.A[across] == l.B[across] && l.A[across] > min && l.A[across] < max).Sum(l => (l.B - l.A).Length);
    }

    [Test]
    [Arguments(0.0, 12.5)]
    [Arguments(0.5, 12.0)]
    public void Major_grid_lines_are_five_apart_and_symmetric_about_a_mirror_through_blocks_or_between_them(double plane, double halfWidth)
    {
        BodyMesh mesh = Box(new Vec3(plane - halfWidth, -0.5, -0.5), new Vec3(plane + halfWidth, 3.5, 3.5), Symmetry.Of(new MirrorPlane(Axis.X, plane)));

        double[] major = [.. Grid(mesh).Where(l => l.IsMajor && l.Normal.Y > 0.99 && l.A.X == l.B.X).Select(l => l.A.X - plane).Distinct().Order()];

        major.Zip(major.Skip(1), (a, b) => b - a).ShouldAllBe(gap => gap == 5);
        double[] inside = [.. major.Where(x => Math.Abs(x) < halfWidth)];
        inside.ShouldBe(inside.Select(x => -x).Order());
    }

    [Test]
    public void Grid_spacing_on_a_slope_is_measured_along_the_slope()
    {
        BodyMesh box = Box(new Vec3(-2.5, -0.5, -0.5), new Vec3(2.5, 3.5, 3.5));
        int[] bow = [VertexAt(box, new Vec3(-2.5, 3.5, 3.5)), VertexAt(box, new Vec3(2.5, 3.5, 3.5))];
        BodyMesh ramp = Applied(box.Move(bow, new Vec3(0, 4, 0)));

        GridLine across = Grid(ramp).First(l => l.Normal is { Y: > 0.5, Z: < -0.5 } && l.A.Z == l.B.Z);

        across.ToNext.Length.ShouldBe(Math.Sqrt(2), 1e-9);
        across.ToNext.Z.ShouldBe(1, 1e-9);
    }

    [Test]
    public void Overall_dimensions_follow_a_drag_before_it_is_let_go()
    {
        var editor = new EditorDriver(Box(), new PerspectiveView(new Vec3(6, 9, -6), new Vec3(0, 2, 2.5)));
        var corner = new Vec3(2, 4, 0);
        OverallSizes().ShouldBe(["4 m", "4 m", "5 m"]);

        editor.Click(corner);
        editor.HoldArrow(corner, Axis.Y, 2);

        editor.Session.IsDragging.ShouldBeTrue();
        OverallSizes().ShouldBe(["4 m", "5 m", "6 m"]);

        IEnumerable<string> OverallSizes() => editor.Overlay.Labels.Select(l => l.Text).Order();
    }

    [Test]
    public void A_selected_rectangle_shows_its_two_side_lengths_as_well_as_the_overall_size()
    {
        var editor = new EditorDriver(Box(), new PerspectiveView(new Vec3(3, 20, -8), new Vec3(0, 4, 2.5)));
        int overall = editor.Overlay.Labels.Count;

        editor.Click(new Vec3(1, 4, 1.2));

        editor.Session.Selection.Faces.Count().ShouldBe(1);
        editor.Overlay.Labels.Skip(overall).Select(l => l.Text).Order().ShouldBe(["4 m", "5 m"]);
    }

    public static IEnumerable<(GizmoMode, string, double, double)> GizmosAndCameras() =>
        from mode in new[] { GizmoMode.Move, GizmoMode.Scale, GizmoMode.Rotate }
        from selected in new[] { "nothing", "a face", "an edge" }
        from distance in new[] { 12.0, 25, 50 }
        from turn in new[] { 0.2, 0.8, 1.4 }
        select (mode, selected, distance, turn);

    [Test]
    [MethodDataSource(nameof(GizmosAndCameras))]
    public void Size_labels_keep_clear_of_the_gizmo(GizmoMode mode, string selected, double distance, double turn)
    {
        var session = new EditorSession(new TestDocument(Box()));
        Vec3 centre = new(0, 2, 2.5);
        PerspectiveView view = From(distance), near = From(10);
        if (selected != "nothing") Click(selected == "a face" ? new Vec3(0.7, 4, 1.6) : new Vec3(2, 4, 2.5));
        session.SetGizmoMode(mode);

        EditorOverlay overlay = session.BuildOverlay(view);

        session.Selection.Items.Count().ShouldBe(selected == "nothing" ? 0 : 1);
        overlay.Labels.ShouldNotBeEmpty();
        ScreenPoint[] handles = [.. overlay.Lines.Where(l => IsHandle(l.Role)).SelectMany(l => Enumerable.Range(0, 21).Select(i => view.ToScreen(l.A + (l.B - l.A) * (i / 20.0))!.Value))];
        handles.ShouldNotBeEmpty();
        foreach (OverlayLabel label in overlay.Labels)
        {
            ScreenPoint at = view.ToScreen(label.At)!.Value;
            handles.ShouldNotContain(h => Math.Abs(h.X - at.X) < 4 * label.Text.Length && Math.Abs(h.Y - at.Y) < 10, label.Text);
        }

        PerspectiveView From(double metres) => new(centre + new Vec3(Math.Sin(turn), 0.5, -Math.Cos(turn)) * metres, centre);

        void Click(Vec3 p)
        {
            session.PointerPressed(near, near.ToScreen(p)!.Value, toggle: false);
            session.PointerReleased(near);
        }

        static bool IsHandle(OverlayRole role) => role is OverlayRole.AxisX or OverlayRole.AxisY or OverlayRole.AxisZ;
    }

    [Test]
    public void A_dimension_stays_on_the_screen_when_the_ends_of_the_body_are_off_it()
    {
        BodyMesh mesh = Box(new Vec3(-10.5, -0.5, -200.5), new Vec3(10.5, 9.5, 200.5));
        var view = new PerspectiveView(new Vec3(40, 15, 100), new Vec3(10.5, 4, 100));

        OverlayLabel length = new EditorDriver(mesh, view).Overlay.Labels.Single(l => l.Text == "401 m");

        ScreenPoint at = view.ToScreen(length.At)!.Value;
        at.X.ShouldBeInRange(0, view.ScreenWidth);
        at.Y.ShouldBeInRange(0, view.ScreenHeight);
    }
}
