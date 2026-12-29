using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Part of a gizmo that can be dragged. Sizes along the gizmo are fractions of its length.</summary>
internal abstract record Handle
{
    protected const double ShaftStart = 0.2, ShaftWidth = 3;

    public abstract IEnumerable<Vec3> Points(Gizmo gizmo, IView view);

    /// <summary>In pixels. 0 inside filled handles, and null out of the pointer's reach.</summary>
    public abstract double? DistanceTo(ScreenPoint pointer, Gizmo gizmo, IView view);

    public abstract void Draw(EditorOverlay overlay, Gizmo gizmo, IView view, bool isHighlighted);

    public abstract HandleEdit Grabbed(Grab grab);

    protected static OverlayRole Role(Axis axis, bool isHighlighted) => (axis, isHighlighted) switch
    {
        (_, true) => OverlayRole.HandleHover,
        (Axis.X, _) => OverlayRole.AxisX,
        (Axis.Y, _) => OverlayRole.AxisY,
        _ => OverlayRole.AxisZ,
    };

    protected static IEnumerable<Vec3> PointsAlong(Axis axis, Gizmo gizmo, IView view)
    {
        const int Steps = 12;
        return Enumerable.Range(1, Steps).Select(i => gizmo.OnAxis(axis, (double)i / Steps, view));
    }

    protected static double? DistanceToShaft(Axis axis, ScreenPoint pointer, Gizmo gizmo, IView view) =>
        DistanceToLine(pointer, gizmo.OnAxis(axis, ShaftStart, view), gizmo.OnAxis(axis, 1, view), view);

    protected static double? DistanceToLine(ScreenPoint pointer, Vec3 a, Vec3 b, IView view) =>
        view.ToScreen(a) is { } from && view.ToScreen(b) is { } to ? pointer.ToSegment(from, to).Distance : null;

    protected static Vec3[] Circle(Vec3 centre, Axis axis, double radius, int points)
    {
        var (first, second) = axis.Others();
        return [.. Enumerable.Range(0, points).Select(i =>
        {
            double angle = 2 * Math.PI * i / points;
            return centre + (Geometry3.Unit(first) * Math.Cos(angle) + Geometry3.Unit(second) * Math.Sin(angle)) * radius;
        })];
    }
}

internal sealed record ArrowHandle(Axis Axis) : Handle
{
    private const double HeadStart = 0.76, HeadRadius = 0.07;
    private const int HeadSides = 12;

    public override IEnumerable<Vec3> Points(Gizmo gizmo, IView view) => PointsAlong(Axis, gizmo, view);

    public override double? DistanceTo(ScreenPoint pointer, Gizmo gizmo, IView view) => DistanceToShaft(Axis, pointer, gizmo, view);

    public override void Draw(EditorOverlay overlay, Gizmo gizmo, IView view, bool isHighlighted)
    {
        OverlayRole role = Role(Axis, isHighlighted);
        Vec3 head = gizmo.OnAxis(Axis, HeadStart, view), tip = gizmo.OnAxis(Axis, 1, view);
        overlay.Lines.Add(new(gizmo.OnAxis(Axis, ShaftStart, view), head, role, ShaftWidth));
        Vec3[] rim = Circle(head, Axis, HeadRadius * gizmo.Length(view), HeadSides);
        for (int i = 0; i < rim.Length; i++)
        {
            Vec3 a = rim[i], b = rim[(i + 1) % rim.Length];
            overlay.Triangles.Add(new(a, b, tip, role, Solid: true));
            overlay.Triangles.Add(new(b, a, head, role, Solid: true));
        }
    }

    public override HandleEdit Grabbed(Grab grab)
    {
        Vec3 pivot = grab.Gizmo.Pivot, along = grab.Gizmo.Along(Axis);
        return new MoveEdit(grab, [Axis], ray => Geometry3.NearestOnLine(ray, pivot, along) is { } distance ? pivot + along * distance : null);
    }
}

/// <summary>Square between two arrows that moves along both.</summary>
internal sealed record SquareHandle(Axis Normal) : Handle
{
    private const double Near = 0.22, Far = 0.38;

    public override IEnumerable<Vec3> Points(Gizmo gizmo, IView view) => Corners(gizmo, view);

    public override double? DistanceTo(ScreenPoint pointer, Gizmo gizmo, IView view)
    {
        List<ScreenPoint> corners = [.. Corners(gizmo, view).Select(view.ToScreen).OfType<ScreenPoint>()];
        return corners.Count == 4 && IsInside(corners, pointer) ? 0 : null;
    }

    public override void Draw(EditorOverlay overlay, Gizmo gizmo, IView view, bool isHighlighted)
    {
        OverlayRole role = Role(Normal, isHighlighted);
        Vec3[] corners = Corners(gizmo, view);
        overlay.Triangles.Add(new(corners[0], corners[1], corners[2], role));
        overlay.Triangles.Add(new(corners[0], corners[2], corners[3], role));
    }

    public override HandleEdit Grabbed(Grab grab) =>
        new MoveEdit(grab, [.. Axes.All.Where(a => a != Normal)], ray => Geometry3.HitPlane(ray, Geometry3.Unit(Normal), grab.Gizmo.Pivot));

    private Vec3[] Corners(Gizmo gizmo, IView view)
    {
        var (first, second) = Normal.Others();
        return [Corner(Near, Near), Corner(Far, Near), Corner(Far, Far), Corner(Near, Far)];

        Vec3 Corner(double along, double across) => gizmo.OnAxis(first, along, view) + gizmo.OnAxis(second, across, view) - gizmo.Pivot;
    }

    private static bool IsInside(List<ScreenPoint> polygon, ScreenPoint p)
    {
        IEnumerable<int> sides = polygon.Select((a, i) =>
        {
            ScreenPoint b = polygon[(i + 1) % polygon.Count];
            return Math.Sign((b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X));
        });
        return sides.Where(side => side != 0).Distinct().Count() <= 1;
    }
}

/// <summary>Handle in the middle of a gizmo.</summary>
internal abstract record PivotHandle : Handle
{
    private const double Radius = 10;

    protected abstract PointStyle Style { get; }

    public override IEnumerable<Vec3> Points(Gizmo gizmo, IView view) => [gizmo.Pivot];

    public override double? DistanceTo(ScreenPoint pointer, Gizmo gizmo, IView view) =>
        view.ToScreen(gizmo.Pivot) is { } pivot && pivot.DistanceTo(pointer) < Radius ? 0 : null;

    public override void Draw(EditorOverlay overlay, Gizmo gizmo, IView view, bool isHighlighted) =>
        overlay.Points.Add(new(gizmo.Pivot, isHighlighted ? OverlayRole.HandleHover : OverlayRole.Pivot, 2 * Radius, Style));
}

/// <summary>Handle that moves in the plane that faces the camera.</summary>
internal sealed record FreeHandle : PivotHandle
{
    protected override PointStyle Style => PointStyle.Round;

    public override HandleEdit Grabbed(Grab grab)
    {
        Vec3 normal = grab.TowardsPivot;
        return new MoveEdit(grab, grab.Gizmo.FreeAxes, ray => Geometry3.HitPlane(ray, normal, grab.Gizmo.Pivot));
    }
}

internal sealed record UniformScaleHandle : PivotHandle
{
    protected override PointStyle Style => PointStyle.Square;

    public override HandleEdit Grabbed(Grab grab) => new UniformScaleEdit(grab);
}

internal sealed record ScaleHandle(Axis Axis) : Handle
{
    private const double EndSize = 13;

    public override IEnumerable<Vec3> Points(Gizmo gizmo, IView view) => PointsAlong(Axis, gizmo, view);

    public override double? DistanceTo(ScreenPoint pointer, Gizmo gizmo, IView view) => DistanceToShaft(Axis, pointer, gizmo, view);

    public override void Draw(EditorOverlay overlay, Gizmo gizmo, IView view, bool isHighlighted)
    {
        OverlayRole role = Role(Axis, isHighlighted);
        Vec3 end = gizmo.OnAxis(Axis, 1, view);
        overlay.Lines.Add(new(gizmo.OnAxis(Axis, ShaftStart, view), end, role, ShaftWidth));
        overlay.Points.Add(new(end, role, EndSize, PointStyle.Square));
    }

    public override HandleEdit Grabbed(Grab grab) => new AxisScaleEdit(grab, Axis);
}

/// <summary>Ring that rotates the selection about its axis.</summary>
internal sealed record RingHandle(Axis Axis) : Handle
{
    private const double Radius = 0.85;
    private const int Segments = 48;

    public override IEnumerable<Vec3> Points(Gizmo gizmo, IView view) => Circle(gizmo.Pivot, Axis, Radius * gizmo.Length(view), Segments);

    public override double? DistanceTo(ScreenPoint pointer, Gizmo gizmo, IView view) =>
        Sides(gizmo, view).Select(s => DistanceToLine(pointer, s.A, s.B, view)).Min();

    public override void Draw(EditorOverlay overlay, Gizmo gizmo, IView view, bool isHighlighted)
    {
        foreach (var (a, b) in Sides(gizmo, view)) overlay.Lines.Add(new(a, b, Role(Axis, isHighlighted), ShaftWidth));
    }

    public override HandleEdit Grabbed(Grab grab) => new RotateEdit(grab, Axis);

    private IEnumerable<(Vec3 A, Vec3 B)> Sides(Gizmo gizmo, IView view)
    {
        List<Vec3> ring = [.. Points(gizmo, view)];
        return ring.Select((a, i) => (a, ring[(i + 1) % ring.Count]));
    }
}
