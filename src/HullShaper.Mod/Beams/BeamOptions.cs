using System;
using HullShaper.Core;

namespace HullShaper.Mod;

/// <summary>Options that the player picks for the beams that fill bodies or an imported model.</summary>
internal sealed class BeamOptions
{
    public const double LeastFill = 0.05;
    public const int ThickestShell = 6;

    private double _fillThreshold = 0.5;

    public BeamMaterial Material { get; set; } = BeamMaterial.All[1];

    /// <summary>Fraction of a block's space that has to be filled for the block to be placed.</summary>
    public double FillThreshold
    {
        get => _fillThreshold;
        set => _fillThreshold = Math.Clamp(value, LeastFill, 1);
    }

    /// <summary>In blocks. Null fills solid.</summary>
    public int? ShellThickness { get; set; }

    public Axis Direction { get; set; } = Axis.Z;

    public BeamSettings Settings => new(FillThreshold, ShellThickness, Direction);

    /// <summary>A step past <see cref="ThickestShell"/> is solid.</summary>
    public void StepThickness(int by)
    {
        int next = Math.Max(1, (ShellThickness ?? ThickestShell + 1) + by);
        ShellThickness = next > ThickestShell ? null : next;
    }
}
