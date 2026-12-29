using System;
using System.Linq;

namespace HullShaper.Core;

public enum SnapStep
{
    Blocks,
    Fine,
    Off,
}

internal static class SnapSteps
{
    private const double FineGrid = 0.25;

    /// <summary>In metres. 0 doesn't snap.</summary>
    public static double MoveStep(this SnapStep snapping) => snapping switch { SnapStep.Blocks => 1, SnapStep.Fine => FineGrid, _ => 0 };

    /// <summary>In degrees. 0 doesn't snap.</summary>
    public static double AngleStep(this SnapStep snapping) => snapping switch { SnapStep.Blocks => 15, SnapStep.Fine => 5, _ => 0 };

    public static double ToGrid(this SnapStep snapping, double coordinate, Axis axis, Symmetry symmetry)
    {
        if (snapping == SnapStep.Off) return coordinate;
        if (snapping == SnapStep.Fine) return Math.Round(coordinate / FineGrid) * FineGrid;
        // Blocks are centred on whole numbers, so their boundaries are at halves. The mirror plane can also go through the middle of a block.
        double boundary = Math.Round(coordinate - 0.5) + 0.5;
        return symmetry.Planes.Where(p => p.Axis == axis).Select(p => p.Offset).Append(boundary).OrderBy(c => Math.Abs(c - coordinate)).First();
    }
}
