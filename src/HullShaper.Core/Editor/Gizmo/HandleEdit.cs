using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Edit made with a handle. Its values are distances, a scale factor or an angle.</summary>
internal abstract class HandleEdit
{
    public abstract IReadOnlyList<double> Unchanged { get; }

    public abstract IReadOnlyList<AmountField> Fields { get; }

    /// <summary>Null if the pointer is somewhere that gives no values, such as off the handle's plane.</summary>
    public abstract IReadOnlyList<double>? ValuesAt(IView view, ScreenPoint pointer, SnapStep snapping);

    public abstract AppliedEdit Apply(IReadOnlyList<double> values);

    /// <summary>Rounds to a multiple of the step, or to a millimetre when the step is zero.</summary>
    protected static double Rounded(double value, double step)
    {
        double rounded = step > 0 ? Math.Round(Math.Round(value / step) * step, 6) : Math.Round(value, 3);
        // Adding 0.0 turns -0 into 0, which equals it but would be shown as "-0".
        return rounded + 0.0;
    }
}

/// <summary>Moves that stop early apply less than was asked for.</summary>
internal readonly record struct AppliedEdit(EditResult Result, IReadOnlyList<double> Values, Vec3 Offset);

/// <summary>Moves or extrudes along some of the axes.</summary>
/// <param name="pointOnHandle">Where a ray from the camera meets the handle's line or plane.</param>
internal sealed class MoveEdit(Grab grab, IReadOnlyList<Axis> axes, Func<Ray, Vec3?> pointOnHandle) : HandleEdit
{
    private readonly Vec3? _start = pointOnHandle(grab.Ray);

    public override IReadOnlyList<double> Unchanged { get; } = [.. axes.Select(_ => 0.0)];

    public override IReadOnlyList<AmountField> Fields { get; } = [.. axes.Select(AmountField.Distance)];

    public override IReadOnlyList<double>? ValuesAt(IView view, ScreenPoint pointer, SnapStep snapping)
    {
        if (_start is not { } start || pointOnHandle(view.RayThrough(pointer)) is not { } at) return null;
        return [.. DistancesAlong(at - start).Select(d => Rounded(d, snapping.MoveStep()))];
    }

    public override AppliedEdit Apply(IReadOnlyList<double> values)
    {
        EditedPart part = grab.Part;
        Vec3 asked = axes.Zip(values, (axis, distance) => grab.Gizmo.Along(axis) * distance).Aggregate(Vec3.Zero, (sum, d) => sum + d);
        Vec3 allowed = part.Mesh.ClampToMirrorPlanes(part.Vertices, asked);
        EditResult moved = allowed == Vec3.Zero ? EditResult.Applied(part.Mesh)
            : part.ExtrudedFaces is { } faces ? part.Mesh.Extrude(faces, allowed)
            : part.Mesh.Move(part.Vertices, allowed);
        Vec3 offset = allowed * moved.Reached;
        return new(moved, DistancesAlong(offset), offset);
    }

    private IReadOnlyList<double> DistancesAlong(Vec3 offset) => [.. axes.Select(a => offset.Dot(grab.Gizmo.Along(a)))];
}

internal abstract class ScaleEdit : HandleEdit
{
    private const double SmallestFactor = 0.01;

    public override IReadOnlyList<double> Unchanged { get; } = [1];

    /// <summary>
    /// Snaps a scale factor so that the side at <paramref name="reach"/> from the pivot moves by whole snap steps. Sides
    /// on block boundaries then stay on them. Flat selections have no side to snap, so their factor isn't snapped.
    /// </summary>
    protected static double Snapped(double factor, double reach, SnapStep snapping)
    {
        double step = snapping.MoveStep();
        if (step == 0 || reach < Tolerances.SamePoint) return Math.Max(SmallestFactor, Rounded(factor, 0));
        double scaled = reach + Math.Round(reach * (factor - 1) / step) * step;
        if (scaled < Tolerances.SamePoint) scaled += step * Math.Ceiling((Tolerances.SamePoint - scaled) / step);
        return scaled / reach;
    }

    protected static IEnumerable<AmountField> SizesAlong(Grab grab, IEnumerable<Axis> axes) =>
        // Axes that the selection is flat along have no size to change.
        axes.Select(a => (Axis: a, Size: grab.SizeAlong(a))).Where(s => s.Size > Tolerances.SamePoint).Select(s => AmountField.Size(s.Axis, 0, s.Size));

    protected static AppliedEdit Scale(Grab grab, Vec3 factors, IReadOnlyList<double> values) =>
        new(grab.Part.Mesh.Transform(grab.Part.Vertices, AffineTransform.Scale(grab.Gizmo.Pivot, factors)), values, Vec3.Zero);
}

internal sealed class AxisScaleEdit(Grab grab, Axis axis) : ScaleEdit
{
    private readonly double? _start = DistanceAlong(grab, axis, grab.Ray);

    public override IReadOnlyList<AmountField> Fields { get; } = [.. SizesAlong(grab, [axis]), AmountField.Factor(0)];

    public override IReadOnlyList<double>? ValuesAt(IView view, ScreenPoint pointer, SnapStep snapping)
    {
        if (_start is not { } start || start <= 0 || DistanceAlong(grab, axis, view.RayThrough(pointer)) is not { } distance) return null;
        return [Snapped(distance / start, grab.ReachAlong(grab.Gizmo.Along(axis)), snapping)];
    }

    public override AppliedEdit Apply(IReadOnlyList<double> values) => Scale(grab, new Vec3(1, 1, 1).With(axis, values[0]), values);

    private static double? DistanceAlong(Grab grab, Axis axis, Ray ray) => Geometry3.NearestOnLine(ray, grab.Gizmo.Pivot, grab.Gizmo.Along(axis));
}

internal sealed class UniformScaleEdit(Grab grab) : ScaleEdit
{
    // Dragging this far right or up doubles the size, and this far left or down halves it.
    private const double PixelsPerDoubling = 150;

    public override IReadOnlyList<AmountField> Fields { get; } = [AmountField.Factor(0), .. SizesAlong(grab, Axes.All)];

    public override IReadOnlyList<double> ValuesAt(IView view, ScreenPoint pointer, SnapStep snapping)
    {
        double pixels = pointer.X - grab.Pointer.X + pointer.Y - grab.Pointer.Y;
        return [Snapped(Math.Pow(2, pixels / PixelsPerDoubling), grab.LongestReach(), snapping)];
    }

    public override AppliedEdit Apply(IReadOnlyList<double> values) => Scale(grab, new Vec3(1, 1, 1) * values[0], values);
}

internal sealed class RotateEdit(Grab grab, Axis axis) : HandleEdit
{
    private readonly Vec3? _start = FromPivot(grab, axis, grab.Ray);

    public override IReadOnlyList<double> Unchanged { get; } = [0];

    public override IReadOnlyList<AmountField> Fields { get; } = [AmountField.Angle(0)];

    public override IReadOnlyList<double>? ValuesAt(IView view, ScreenPoint pointer, SnapStep snapping)
    {
        if (_start is not { } from || FromPivot(grab, axis, view.RayThrough(pointer)) is not { } to) return null;
        double angle = Math.Atan2(from.Cross(to)[axis], from.Dot(to)) * 180 / Math.PI;
        return [snapping == SnapStep.Off ? Rounded(angle, 0.1) : Rounded(angle, snapping.AngleStep())];
    }

    public override AppliedEdit Apply(IReadOnlyList<double> values)
    {
        AffineTransform turn = AffineTransform.Rotate(grab.Gizmo.Pivot, Geometry3.Unit(axis), values[0] * Math.PI / 180);
        return new(grab.Part.Mesh.Transform(grab.Part.Vertices, turn), values, Vec3.Zero);
    }

    private static Vec3? FromPivot(Grab grab, Axis axis, Ray ray) =>
        Geometry3.HitPlane(ray, Geometry3.Unit(axis), grab.Gizmo.Pivot) is { } hit ? hit - grab.Gizmo.Pivot : null;
}
