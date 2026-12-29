using System;

namespace HullShaper.Core;

/// <summary>Fraction of each cell that a shape fills.</summary>
public sealed class CellFill
{
    private readonly double[] _fractions;

    /// <param name="fractions">In the order of the cells' indexes.</param>
    internal CellFill(CellBox box, double[] fractions, Symmetry symmetry)
    {
        if (fractions.Length != box.Count) throw new ArgumentException("There must be a fraction for each cell.", nameof(fractions));
        Box = box;
        Symmetry = symmetry;
        _fractions = [.. fractions];
        foreach (MirrorPlane plane in symmetry.Planes) MatchAcross(plane);
    }

    public CellBox Box { get; }

    public Symmetry Symmetry { get; }

    public double this[Cell cell] => Box.Contains(cell) ? _fractions[Box.IndexOf(cell)] : 0;

    // The two sides can differ, because imported models don't have to be symmetric and the rays through a body are shifted off centre.
    private void MatchAcross(MirrorPlane plane)
    {
        if (plane.CellSum is not { } sum) return;
        foreach (Cell cell in Box.Cells)
        {
            Cell image = cell.With(plane.Axis, sum - cell[plane.Axis]);
            double larger = Math.Max(this[cell], this[image]);
            _fractions[Box.IndexOf(cell)] = larger;
            if (Box.Contains(image)) _fractions[Box.IndexOf(image)] = larger;
        }
    }
}
