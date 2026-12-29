using System.Collections.Generic;

namespace HullShaper.Core;

public enum Axis
{
    X,
    Y,
    Z,
}

public static class Axes
{
    public static IReadOnlyList<Axis> All { get; } = [Axis.X, Axis.Y, Axis.Z];

    /// <summary>The other two axes, in the cyclic order X -> Y -> Z -> X.</summary>
    public static (Axis First, Axis Second) Others(this Axis axis) => axis switch
    {
        Axis.X => (Axis.Y, Axis.Z),
        Axis.Y => (Axis.Z, Axis.X),
        _ => (Axis.X, Axis.Y),
    };
}
