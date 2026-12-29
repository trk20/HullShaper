using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Run of cells from the start cell up the layout's axis.</summary>
public readonly record struct Beam(Cell Start, int Length);

/// <summary>Beams along an axis that fill a shape, or a shell of it.</summary>
public sealed class BeamLayout
{
    public const int LongestBeam = 4;

    // The game drops blocks that aren't joined to the rest of the vehicle, so pieces smaller than this share of the largest are left out.
    private const double SmallestPieceShare = 0.01;

    private BeamLayout(Axis direction, IReadOnlyList<Beam> beams)
    {
        Direction = direction;
        Beams = beams;
    }

    public Axis Direction { get; }
    public IReadOnlyList<Beam> Beams { get; }
    public int CellCount => Beams.Sum(b => b.Length);

    public static BeamLayout Of(BodyMesh mesh, BeamSettings settings, ISet<Cell> occupied) => Of(BodyFill.Of(mesh), settings, occupied);

    public static BeamLayout Of(CellFill fill, BeamSettings settings, ISet<Cell> occupied)
    {
        CellSet cells = CellSet.Where(fill.Box, cell => fill[cell] >= settings.FillThreshold - Tolerances.Rounding);
        if (settings.ShellThickness is { } thickness) cells = Shell(cells, thickness);
        RemoveStrays(cells, occupied);
        foreach (Cell cell in occupied) cells.Remove(cell);
        return new BeamLayout(settings.Direction, Pack(cells, settings.Direction, fill.Symmetry));
    }

    public Cell CellOf(Beam beam, int step) => beam.Start.Step(Direction, step);

    private static CellSet Shell(CellSet cells, int thickness)
    {
        // Shrinking along each axis in turn also takes off cells that only touch the outside diagonally, so the shell has no gaps on slopes.
        CellSet core = cells;
        for (int i = 0; i < thickness; i++)
            foreach (Axis axis in Axes.All) core = core.ShrunkAlong(axis);
        return cells.Except(core);
    }

    private static void RemoveStrays(CellSet cells, ISet<Cell> occupied)
    {
        List<List<Cell>> pieces = cells.ConnectedPieces();
        if (pieces.Count < 2) return;
        double smallest = pieces.Max(p => p.Count) * SmallestPieceShare;
        foreach (List<Cell> stray in pieces.Where(p => p.Count < smallest && !p.Any(IsHeld)))
            foreach (Cell cell in stray) cells.Remove(cell);

        bool IsHeld(Cell cell) => occupied.Contains(cell) || cell.Neighbours().Any(occupied.Contains);
    }

    private static List<Beam> Pack(CellSet cells, Axis axis, Symmetry symmetry)
    {
        int? mirrorSum = symmetry.Planes.Where(p => p.Axis == axis).Select(p => p.CellSum).FirstOrDefault();
        return
        [
            .. cells.RunsAlong(axis).SelectMany(
                run => Split(new Span(run.First[axis], run.Length), mirrorSum),
                (run, part) => new Beam(run.First.With(axis, part.First), part.Length)),
        ];
    }

    /// <param name="mirrorSum">The sum of a cell's and its mirror image's coordinates.</param>
    private static IEnumerable<Span> Split(Span run, int? mirrorSum)
    {
        if (mirrorSum is not { } sum || run.First + run.Last > sum) return EndToEnd(run.First, Lengths(run.Length));
        if (run.First + run.Last == sum) return SplitEvenly(run);
        // Runs below the plane are split as their mirror images above it are, then reflected back.
        return EndToEnd(run.Mirrored(sum).First, Lengths(run.Length)).Select(b => b.Mirrored(sum));
    }

    private static IEnumerable<Span> EndToEnd(int first, IEnumerable<int> lengths)
    {
        foreach (int length in lengths)
        {
            yield return new Span(first, length);
            first += length;
        }
    }

    private static List<int> Lengths(int run)
    {
        var lengths = new List<int>();
        for (; run > 5; run -= LongestBeam) lengths.Add(LongestBeam);
        // 4 + 1 would need a 1 m block.
        if (run == 5) lengths.AddRange([3, 2]);
        else if (run > 0) lengths.Add(run);
        return lengths;
    }

    private static IEnumerable<Span> SplitEvenly(Span run)
    {
        // The middle beam lies across the mirror plane. Splits with the fewest beams come first, then those with the fewest 1 m blocks.
        var (middle, half) = Enumerable.Range(0, LongestBeam + 1).Reverse()
            .Where(m => m <= run.Length && (run.Length - m) % 2 == 0)
            .Select(m => (Middle: m, Half: Lengths((run.Length - m) / 2)))
            .OrderBy(c => (c.Middle > 0 ? 1 : 0) + 2 * c.Half.Count)
            .ThenBy(c => (c.Middle == 1 ? 1 : 0) + 2 * c.Half.Count(l => l == 1))
            .First();
        int middleStart = run.First + (run.Length - middle) / 2;
        List<Span> upper = [.. EndToEnd(middleStart + middle, half)];
        return
        [
            .. upper.Select(b => b.Mirrored(run.First + run.Last)).Reverse(),
            .. middle > 0 ? [new Span(middleStart, middle)] : Array.Empty<Span>(),
            .. upper,
        ];
    }

    /// <summary>Cells in a row, by their coordinates along the axis.</summary>
    private readonly record struct Span(int First, int Length)
    {
        public int Last => First + Length - 1;

        public Span Mirrored(int mirrorSum) => new(mirrorSum - Last, Length);
    }
}
