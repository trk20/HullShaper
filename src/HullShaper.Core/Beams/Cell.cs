using System;
using System.Collections.Generic;

namespace HullShaper.Core;

/// <summary>Block-sized cell of the construct's grid, centred on whole-number coordinates.</summary>
public readonly record struct Cell(int X, int Y, int Z)
{
    public int this[Axis axis] => axis switch
    {
        Axis.X => X,
        Axis.Y => Y,
        _ => Z,
    };

    internal static Cell At(Vec3 p) => new((int)Math.Floor(p.X + 0.5), (int)Math.Floor(p.Y + 0.5), (int)Math.Floor(p.Z + 0.5));

    public Cell With(Axis axis, int value) => axis switch
    {
        Axis.X => this with { X = value },
        Axis.Y => this with { Y = value },
        _ => this with { Z = value },
    };

    public Cell Step(Axis axis, int by) => With(axis, this[axis] + by);

    public IEnumerable<Cell> Neighbours()
    {
        foreach (Axis axis in Axes.All)
        {
            yield return Step(axis, -1);
            yield return Step(axis, 1);
        }
    }
}
