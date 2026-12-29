using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Side of a beam that borders an empty cell, on one of the beam's cells.</summary>
/// <param name="Side">+1 for the side up the axis from the cell, or -1 for the side down it.</param>
/// <param name="LightShade">Neighbouring beams alternate between two shades, so the joints between them show.</param>
public readonly record struct BeamSide(Cell Cell, Axis Axis, int Side, bool LightShade);

public static class BeamSurface
{
    public static List<BeamSide> Of(BeamLayout layout)
    {
        var sides = new List<BeamSide>();
        if (layout.Beams.Count == 0) return sides;
        CellSet cells = CellsOf(layout);
        Axis direction = layout.Direction;
        Cell? previousLine = null;
        int order = 0;
        // A layout lists the beams of a line together, in order along it.
        foreach (Beam beam in layout.Beams)
        {
            Cell line = beam.Start.With(direction, 0);
            order = line == previousLine ? order + 1 : 0;
            previousLine = line;
            bool light = ((order + line.X + line.Y + line.Z) & 1) == 0;
            for (int i = 0; i < beam.Length; i++)
            {
                Cell cell = layout.CellOf(beam, i);
                foreach (Axis axis in Axes.All)
                    for (int side = -1; side <= 1; side += 2)
                        if (!cells.Contains(cell.Step(axis, side))) sides.Add(new BeamSide(cell, axis, side, light));
            }
        }
        return sides;
    }

    private static CellSet CellsOf(BeamLayout layout)
    {
        List<Cell> filled = [.. layout.Beams.SelectMany(beam => Enumerable.Range(0, beam.Length), layout.CellOf)];
        var min = new Cell(filled.Min(c => c.X), filled.Min(c => c.Y), filled.Min(c => c.Z));
        var max = new Cell(filled.Max(c => c.X), filled.Max(c => c.Y), filled.Max(c => c.Z));
        var cells = new CellSet(new CellBox(min, max));
        foreach (Cell cell in filled) cells.Add(cell);
        return cells;
    }
}
