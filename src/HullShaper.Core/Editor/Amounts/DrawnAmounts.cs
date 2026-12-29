using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Size of a line or rectangle being drawn from a first point on a flat face. A rectangle has a length along each axis
/// of the face, and a line has a length and an angle. The pointer sets whichever of them nothing is typed for.
/// </summary>
internal sealed class DrawnAmounts
{
    private const double SameAmount = 1e-3;

    private readonly bool _isLine;
    private readonly Vec3 _first;
    private readonly FacePlane _plane;
    private readonly IReadOnlyList<MirrorPlane> _selfPlanes;
    private readonly IReadOnlyList<Axis> _sides;
    private readonly Vec3 _ahead, _across;
    private readonly TypedAmounts _typed;

    /// <param name="selfPlanes">The mirror planes that map the flat area onto itself. Rectangles that touch or cross them are centred on them.</param>
    /// <param name="shape">Gives the points of the shape as it would be drawn. Empty if there is no shape.</param>
    public DrawnAmounts(EditorTool tool, Vec3 first, FacePlane plane, IReadOnlyList<MirrorPlane> selfPlanes, Func<IReadOnlyList<Vec3>> shape)
    {
        _isLine = tool == EditorTool.Line;
        _first = first;
        _plane = plane;
        _selfPlanes = selfPlanes;
        _sides = [.. Axes.All.Where(a => a != plane.DominantAxis)];
        // Angles are measured from forward: towards starboard on a horizontal face and upwards on a side. On faces that look
        // forward or aft they are from starboard, upwards.
        Vec3 along = Geometry3.Unit(plane.DominantAxis == Axis.Z ? Axis.X : Axis.Z);
        _ahead = InPlane(along);
        Vec3 across = plane.Normal.Cross(_ahead);
        _across = across.Dot(Geometry3.Unit(plane.DominantAxis == Axis.Y ? Axis.X : Axis.Y)) < 0 ? -across : across;
        _typed = new TypedAmounts(_isLine ? [AmountField.Length(0), AmountField.Angle(1)] : [.. _sides.Select((a, i) => AmountField.Size(a, i))], () => Measured(shape()));
    }

    public bool IsTyping => _typed.IsTyping;
    public Refusal? Refusal => _typed.Refusal;

    public IReadOnlyList<Amount> Shown => _typed.Shown;
    public string SelectedText => _typed.SelectedText;

    public void Edit(Action<TypedAmounts> edit) => edit(_typed);

    public IReadOnlyList<DrawPoint> Fitted(Vec3 pointed, SnapStep snapping) => _isLine ? FittedLine(pointed, snapping) : FittedRectangle(pointed);

    /// <summary>Refuses shapes that don't have the typed size. Making a line symmetric can change its length and angle.</summary>
    public Refusal? Unmet(IReadOnlyList<Vec3> shape)
    {
        IReadOnlyList<double> measured = Measured(shape);
        bool isMet = measured.Select((m, i) => _typed.Value(i) is not { } typed || IsSame(m, typed, isAngle: _isLine && i == 1)).All(x => x);
        return isMet ? null : Refusal.ShapeNotSymmetric;
    }

    public IReadOnlyCollection<MeasuredSide> OnSides(IReadOnlyCollection<MeasuredSide> sides, IReadOnlyList<Amount> amounts) =>
        // A line's length and angle are shown together at its end.
        _isLine ? [] : [.. sides.Select(s => s with { Amount = amounts[Math.Abs((s.B - s.A)[_sides[0]]) > Tolerances.Rounding ? 0 : 1] })];

    public Vec3? LineEnd(IReadOnlyList<Vec3> shape)
    {
        if (!_isLine || shape.Count < 2) return null;
        int start = Enumerable.Range(0, shape.Count).FirstOrDefault(i => shape[i] == _first);
        return start + 1 < shape.Count ? shape[start + 1] : shape[start - 1];
    }

    private static bool IsSame(double a, double b, bool isAngle) =>
        Math.Abs(isAngle ? Math.IEEERemainder(a - b, 360) : a - b) < SameAmount;

    private Vec3 InPlane(Vec3 direction)
    {
        Vec3 flat = direction - _plane.Normal * _plane.Normal.Dot(direction);
        return flat / flat.Length;
    }

    /// <summary>Lengths of a rectangle's sides in the order of the axes, or a line's length and angle.</summary>
    private IReadOnlyList<double> Measured(IReadOnlyList<Vec3> shape)
    {
        if (shape.Count < 2) return [0, 0];
        if (LineEnd(shape) is { } end) return [(end - _first).Length, AngleOf(end - _first)];
        return [.. _sides.Select(axis => shape.Zip(shape.Skip(1), (a, b) => b - a).Where(d => Math.Abs(d[axis]) > Tolerances.Rounding).Select(d => d.Length).FirstOrDefault())];
    }

    private double AngleOf(Vec3 line) => Math.Atan2(line.Dot(_across), line.Dot(_ahead)) * 180 / Math.PI;

    private IReadOnlyList<DrawPoint> FittedLine(Vec3 pointed, SnapStep snapping)
    {
        Vec3 line = pointed - _first;
        double? typedLength = _typed.Value(0), typedAngle = _typed.Value(1);
        if (typedLength is null && typedAngle is null) return [new(_first), new(pointed)];
        double angle = typedAngle ?? Snapped(AngleOf(line), snapping.AngleStep());
        double radians = angle * Math.PI / 180;
        Vec3 direction = _ahead * Math.Cos(radians) + _across * Math.Sin(radians);
        double length = typedLength ?? Math.Max(0, Snapped(line.Dot(direction), snapping.MoveStep()));
        return [new(_first), new((_first + direction * length).Rounded())];
    }

    private IReadOnlyList<DrawPoint> FittedRectangle(Vec3 pointed)
    {
        Vec3 from = _first, to = pointed;
        for (int i = 0; i < _sides.Count; i++)
        {
            if (_typed.Value(i) is not { } size) continue;
            Axis axis = _sides[i];
            double across = size / MetresPerUnit(axis);
            Vec3 end = to.With(axis, to[axis] >= from[axis] ? from[axis] + across : from[axis] - across);
            MirrorPlane? centre = _selfPlanes.Where(p => p.Axis == axis && !(p.HasOnOneSide(from, to) && p.HasOnOneSide(from, end))).Cast<MirrorPlane?>().FirstOrDefault();
            if (centre is { } plane) from = from.With(axis, plane.Offset - across / 2);
            to = centre is null ? end : to.With(axis, from[axis] + across);
        }
        return [new(_plane.Lift(_plane.Project(from))), new(_plane.Lift(_plane.Project(to)))];
    }

    /// <summary>Metres along the face for each metre along the axis. More than 1 where the face slopes.</summary>
    private double MetresPerUnit(Axis axis) => (_plane.Lift(_plane.Project(Vec3.Zero.With(axis, 1))) - _plane.Lift(_plane.Project(Vec3.Zero))).Length;

    private static double Snapped(double x, double step) => step > 0 ? Math.Round(x / step) * step : x;
}
