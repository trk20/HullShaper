using System;
using System.Threading;

namespace HullShaper.Core;

/// <summary>
/// Works out how much of each block a model fills. Blocks that can't be reached from outside without crossing a triangle
/// count as inside, so the model doesn't need a closed surface.
/// </summary>
public static class ModelFill
{
    public const int LongestOffered = 1000;

    internal static readonly Refusal TooWideOrTall = new("Too wide or tall to fill");

    // Limits the memory for a model to a few hundred megabytes.
    private const int MostBlocks = 16_000_000;

    public static Outcome<CellFill> Of(Model model, ImportOptions options, Symmetry symmetry, IProgress<double> progress, CancellationToken cancel)
    {
        Outcome<ModelPlacement> placed = ModelPlacement.Of(model, options, symmetry);
        if (placed.IsRefused) return placed.Refusal;
        ModelPlacement placement = placed.Value;
        if (PaddedBlockCount(placement) > MostBlocks)
            return LongestLength(model, options, symmetry) is { } longest ? new Refusal($"Too large: {longest} m at most") : TooWideOrTall;

        CellBox blocks = PaddedBlocks(placement);
        var grid = new ModelGrid(blocks);
        grid.AddWalls(model.Triangles, placement, new Portion(progress, 0, 0.7), cancel);
        grid.FindOutside();
        progress.Report(0.8);
        cancel.ThrowIfCancellationRequested();
        grid.FindOutsideOfWalls();
        progress.Report(0.9);
        cancel.ThrowIfCancellationRequested();
        var fill = new CellFill(blocks, grid.Fractions(), symmetry);
        progress.Report(1);
        return fill;
    }

    private static CellBox PaddedBlocks(ModelPlacement placement)
    {
        Cell low = Cell.At(placement.Low), high = Cell.At(placement.High);
        // The empty layer all round lets the outside reach every side of the model.
        return new CellBox(new Cell(low.X - 1, low.Y - 1, low.Z - 1), new Cell(high.X + 1, high.Y + 1, high.Z + 1));
    }

    /// <summary>A <see cref="Cell"/> can't hold the bounds of the largest placements, so this doesn't use <see cref="PaddedBlocks"/>.</summary>
    private static double PaddedBlockCount(ModelPlacement placement)
    {
        return Along(Axis.X) * Along(Axis.Y) * Along(Axis.Z);

        double Along(Axis axis) => Math.Floor(placement.High[axis] + 0.5) - Math.Floor(placement.Low[axis] + 0.5) + 3;
    }

    public static int? LongestLength(Model model, ImportOptions options, Symmetry symmetry)
    {
        for (int length = LongestOffered; length > 0; length--)
            if (ModelPlacement.Of(model, options with { Length = length }, symmetry).Value is { } placement && PaddedBlockCount(placement) <= MostBlocks)
                return length;
        return null;
    }

    private sealed class Portion(IProgress<double> whole, double from, double to) : IProgress<double>
    {
        public void Report(double value) => whole.Report(from + (to - from) * value);
    }
}
