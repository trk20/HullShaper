using System;

namespace HullShaper.Core;

/// <summary>Transform from a model file's space to the construct's, with the bounds of the placed model.</summary>
internal sealed class ModelPlacement
{
    // The model is made smaller by this share, so that its outermost flat faces lie just inside the blocks they bound.
    private const double Inset = 1e-7;

    private readonly Vec3 _right, _up, _forward, _shift;
    private readonly double _scale;

    private ModelPlacement(Vec3 right, Vec3 up, Vec3 forward, double scale, Vec3 shift, Vec3 low, Vec3 high)
    {
        _right = right;
        _up = up;
        _forward = forward;
        _scale = scale;
        _shift = shift;
        Low = low;
        High = high;
    }

    public Vec3 Low { get; }
    public Vec3 High { get; }

    public Vec3 Apply(Vec3 p) => Turned(p, _right, _up, _forward) * _scale + _shift;

    public static Outcome<ModelPlacement> Of(Model model, ImportOptions options, Symmetry symmetry)
    {
        Vec3 forward = Direction(options.Forward), up = Direction(options.Up);
        if (Math.Abs(forward.Dot(up)) > 0.5) return new Refusal("Forward and up can't be the same axis");
        if (!(options.Length > 0)) return new Refusal("Length must be above zero");
        Vec3 right = up.Cross(forward);
        // The directions are along the axes, so opposite corners of the bounds stay opposite corners.
        Vec3 a = Turned(model.Low, right, up, forward), b = Turned(model.High, right, up, forward);
        double turnedLength = Math.Abs(b.Z - a.Z);
        if (turnedLength == 0) return new Refusal("The model is flat along this direction");

        double fullScale = options.Length / turnedLength, scale = fullScale * (1 - Inset);
        Vec3 fullSize = new Vec3(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y), turnedLength) * fullScale;
        Vec3 centre = Centre(fullSize, symmetry), halfSize = fullSize * (1 - Inset) / 2;
        return new ModelPlacement(right, up, forward, scale, centre - (a + b) / 2 * scale, centre - halfSize, centre + halfSize);
    }

    private static Vec3 Centre(Vec3 size, Symmetry symmetry)
    {
        Vec3 centre = Vec3.Zero;
        foreach (Axis axis in Axes.All)
        {
            // Starts on a block boundary, so a model with a whole number of metres fills a whole number of blocks.
            double low = Math.Round(-size[axis] / 2 + 0.5) - 0.5;
            centre = centre.With(axis, low + size[axis] / 2);
        }
        foreach (MirrorPlane plane in symmetry.Planes) centre = centre.With(plane.Axis, plane.Offset);
        return centre;
    }

    private static Vec3 Turned(Vec3 p, Vec3 right, Vec3 up, Vec3 forward) => new(p.Dot(right), p.Dot(up), p.Dot(forward));

    private static Vec3 Direction(ModelAxis axis) => axis switch
    {
        ModelAxis.PlusX => new Vec3(1, 0, 0),
        ModelAxis.MinusX => new Vec3(-1, 0, 0),
        ModelAxis.PlusY => new Vec3(0, 1, 0),
        ModelAxis.MinusY => new Vec3(0, -1, 0),
        ModelAxis.PlusZ => new Vec3(0, 0, 1),
        _ => new Vec3(0, 0, -1),
    };
}
