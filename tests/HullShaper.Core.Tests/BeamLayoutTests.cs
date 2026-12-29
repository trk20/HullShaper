using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class BeamLayoutTests
{
    private static readonly HashSet<Cell> NoBlocks = [];

    /// <summary>Box whose faces lie on cell boundaries: cells x -2..2, y 0..3, z 0..4.</summary>
    private static BodyMesh CellBox() => Box(new Vec3(-2.5, -0.5, -0.5), new Vec3(2.5, 3.5, 4.5));

    private static List<Cell> Cells(BeamLayout layout) =>
        [.. layout.Beams.SelectMany(b => Enumerable.Range(0, b.Length).Select(i => layout.CellOf(b, i)))];

    private static void EachCellOnce(BeamLayout layout) => Cells(layout).Distinct().Count().ShouldBe(layout.CellCount);

    private static void MirroredAcrossX(BeamLayout layout)
    {
        var beams = layout.Beams.Select(b => (Low: layout.CellOf(b, 0), High: layout.CellOf(b, b.Length - 1))).ToHashSet();
        foreach (var (low, high) in beams)
        {
            Cell mirroredLow = low with { X = -low.X }, mirroredHigh = high with { X = -high.X };
            (beams.Contains((mirroredLow, mirroredHigh)) || beams.Contains((mirroredHigh, mirroredLow))).ShouldBeTrue($"{low}..{high} has no mirror image");
        }
    }

    [Test]
    [Arguments(Axis.X)]
    [Arguments(Axis.Y)]
    [Arguments(Axis.Z)]
    public void A_box_on_the_cell_grid_is_filled_cell_for_cell_by_beams_along_the_chosen_axis(Axis axis)
    {
        BeamLayout layout = BeamLayout.Of(CellBox(), new BeamSettings(0.5, null, axis), NoBlocks);

        Cells(layout).ToHashSet().SetEquals(
            from x in Enumerable.Range(-2, 5) from y in Enumerable.Range(0, 4) from z in Enumerable.Range(0, 5) select new Cell(x, y, z)).ShouldBeTrue();
        EachCellOnce(layout);
        layout.Beams.ShouldAllBe(b => b.Length >= 1 && b.Length <= BeamLayout.LongestBeam);
        MirroredAcrossX(layout);
    }

    [Test]
    public void Runs_split_into_the_longest_beams_and_mirror_across_the_plane()
    {
        BodyMesh wide = Box(new Vec3(-5.5, -0.5, -0.5), new Vec3(5.5, 0.5, 0.5));

        BeamLayout across = BeamLayout.Of(wide, new BeamSettings(0.5, null, Axis.X), NoBlocks);
        across.Beams.Select(b => b.Length).ShouldBe([4, 3, 4]);

        BeamLayout along = BeamLayout.Of(Box(new Vec3(-0.5, -0.5, -0.5), new Vec3(0.5, 0.5, 8.5)), new BeamSettings(0.5, null, Axis.Z), NoBlocks);
        along.Beams.Select(b => b.Length).ShouldBe([4, 3, 2]);
    }

    [Test]
    public void Cells_the_body_only_partly_fills_count_from_the_threshold()
    {
        // The box's sides at x = ±2 cut the outer cells in half.
        BodyMesh box = Box(new Vec3(-2, -0.5, -0.5), new Vec3(2, 3.5, 4.5));

        BeamLayout.Of(box, new BeamSettings(0.4, null, Axis.Z), NoBlocks).CellCount.ShouldBe(5 * 4 * 5);
        BeamLayout.Of(box, new BeamSettings(0.6, null, Axis.Z), NoBlocks).CellCount.ShouldBe(3 * 4 * 5);
    }

    [Test]
    public void The_filled_fractions_add_up_to_the_bodys_volume()
    {
        BodyMesh box = Box(new Vec3(-3, 0, 0), new Vec3(3, 4, 10));
        BodyMesh bow = Applied(box.Move([VertexAt(box, new Vec3(3, 4, 10)), VertexAt(box, new Vec3(3, 0, 10))], new Vec3(-2.25, 0, 0)));
        BodyMesh sloped = Applied(bow.Move([VertexAt(bow, new Vec3(3, 0, 0))], new Vec3(-1, 1.5, 0)));
        CellFill fill = BodyFill.Of(sloped);

        double total = fill.Box.Cells.Sum(cell => fill[cell]);

        total.ShouldBe(sloped.Volume(), sloped.Volume() * 0.01);
    }

    [Test]
    public void A_shell_keeps_only_the_cells_within_its_thickness_of_the_outside()
    {
        BeamLayout shell = BeamLayout.Of(CellBox(), new BeamSettings(0.5, 1, Axis.Z), NoBlocks);

        shell.CellCount.ShouldBe(5 * 4 * 5 - 3 * 2 * 3);
        Cells(shell).ShouldNotContain(new Cell(0, 1, 2));
        EachCellOnce(shell);
    }

    [Test]
    public void A_shell_has_no_gaps_along_a_diagonal_surface()
    {
        BodyMesh box = Box(new Vec3(-6.5, -0.5, -0.5), new Vec3(6.5, 12.5, 0.5));
        // Pulling the bottom corners in makes the sides slope at 45 degrees.
        BodyMesh vee = Applied(box.Move([VertexAt(box, new Vec3(6.5, -0.5, 0.5)), VertexAt(box, new Vec3(6.5, -0.5, -0.5))], new Vec3(-6, 0, 0)));

        HashSet<Cell> shell = [.. Cells(BeamLayout.Of(vee, new BeamSettings(0.5, 1, Axis.Y), NoBlocks))];

        // Every filled cell that touches the outside across a face is in the shell, so the shell is sealed.
        HashSet<Cell> solid = [.. Cells(BeamLayout.Of(vee, new BeamSettings(0.5, null, Axis.Y), NoBlocks))];
        foreach (Cell cell in solid)
            if (new[] { cell.Step(Axis.X, 1), cell.Step(Axis.X, -1), cell.Step(Axis.Y, 1), cell.Step(Axis.Y, -1) }.Any(n => !solid.Contains(n)))
                shell.ShouldContain(cell);
        // Each row of the shell is joined to the next by a face, as a sealed wall must be.
        foreach (Cell cell in shell.Where(c => c.X > 0 && c.Y > 0))
            new[] { cell.Step(Axis.Y, -1), cell.Step(Axis.X, -1), cell.Step(Axis.X, 1) }.Any(shell.Contains).ShouldBeTrue($"{cell} touches the rest of the shell only along an edge");
    }

    [Test]
    public void Cells_that_already_hold_blocks_are_left_out_and_beams_stop_at_them()
    {
        HashSet<Cell> blocks = [new Cell(0, 1, 2), new Cell(1, 1, 2)];

        BeamLayout layout = BeamLayout.Of(CellBox(), new BeamSettings(0.5, null, Axis.Z), blocks);

        layout.CellCount.ShouldBe(100 - 2);
        Cells(layout).ShouldNotContain(new Cell(0, 1, 2));
        Cells(layout).ShouldNotContain(new Cell(1, 1, 2));
        EachCellOnce(layout);
    }

    [Test]
    [MethodDataSource(typeof(SampleBodies), nameof(SampleBodies.Names))]
    public void Bodies_of_any_shape_get_mirrored_beams_that_fill_each_cell_once(string name)
    {
        BodyMesh mesh = SampleBodies.Named(name);
        foreach (Axis axis in new[] { Axis.X, Axis.Z })
        {
            BeamLayout layout = BeamLayout.Of(mesh, new BeamSettings(0.5, 1, axis), NoBlocks);
            layout.CellCount.ShouldBeGreaterThan(0);
            EachCellOnce(layout);
            MirroredAcrossX(layout);
        }
    }
}
