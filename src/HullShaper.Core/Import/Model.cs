using System.Collections.Generic;

namespace HullShaper.Core;

public readonly record struct ModelTriangle(Vec3 A, Vec3 B, Vec3 C);

/// <summary>Triangles of a model read from a file, in the file's own units and axes.</summary>
public sealed class Model
{
    public Model(IReadOnlyList<ModelTriangle> triangles)
    {
        Triangles = triangles;
        var low = new Vec3(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
        Vec3 high = -low;
        foreach (ModelTriangle t in triangles)
        {
            low = Vec3.Lower(low, Vec3.Lowest(t.A, t.B, t.C));
            high = Vec3.Higher(high, Vec3.Highest(t.A, t.B, t.C));
        }
        Low = low;
        High = high;
    }

    public IReadOnlyList<ModelTriangle> Triangles { get; }

    public Vec3 Low { get; }
    public Vec3 High { get; }
}
