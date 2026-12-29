using System;
using System.Linq;

namespace HullShaper.Core;

public enum ModelAxis
{
    PlusX,
    MinusX,
    PlusY,
    MinusY,
    PlusZ,
    MinusZ,
}

/// <summary>How an imported model sits on the vehicle. The length is from front to back, in metres.</summary>
public sealed record ImportOptions(ModelAxis Forward, ModelAxis Up, double Length)
{
    public static ImportOptions Likely(Model model, string fileName, double length)
    {
        // STL files mostly come from CAD and 3D printing, where z is up.
        ModelAxis up = fileName.EndsWith(".stl", StringComparison.OrdinalIgnoreCase) ? ModelAxis.PlusZ : ModelAxis.PlusY;
        Vec3 size = model.High - model.Low;
        Axis forward = Axes.All.Where(a => a != Along(up)).OrderByDescending(a => size[a]).First();
        return new ImportOptions(Plus(forward), up, length);
    }

    // Forward and up can't share an axis, so the old direction of one becomes the other's.
    public ImportOptions WithForward(ModelAxis forward) =>
        this with { Forward = forward, Up = Along(forward) == Along(Up) ? Forward : Up };

    public ImportOptions WithUp(ModelAxis up) =>
        this with { Up = up, Forward = Along(up) == Along(Forward) ? Up : Forward };

    private static Axis Along(ModelAxis axis) => (Axis)((int)axis / 2);

    private static ModelAxis Plus(Axis axis) => (ModelAxis)(2 * (int)axis);
}
