using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Side of a shape to label with its length. The label goes on the side of the line away from <paramref name="AwayFrom"/>.</summary>
/// <param name="Amount">Set if a number can be typed for the length.</param>
internal readonly record struct MeasuredSide(Vec3 A, Vec3 B, Vec3 AwayFrom, Amount? Amount = null);

internal static class Dimensions
{
    private const double OvershootPixels = 5, ShortestPixels = 40, ScreenMargin = 45, HandleClearance = 12;
    private const int MostSides = 8, Samples = 64;
    private const int PlacesEachSide = 23;
    private const double PlaceSpacing = 1.0 / 64;

    // How far to put labels from what they measure, trying the nearest first. Lengths have no line that leads to them, so they stay close.
    private static readonly double[] OverallPixels = [30, 60, 90, 120, 150, 180], LengthPixels = [20, 40];

    // Fractions along a line, from its middle outwards. They stop short of the ends, where a label would look like it belongs to another line.
    private static readonly double[] FromTheMiddle =
        [.. Enumerable.Range(-PlacesEachSide, 2 * PlacesEachSide + 1).Select(i => 0.5 + i * PlaceSpacing).OrderBy(along => Math.Abs(along - 0.5))];

    /// <summary>Add a dimension line along each axis of a box, beside an edge on the box's outline as the camera sees it.</summary>
    /// <param name="keepClear">Screen positions that labels must not cover, such as those of the gizmo's handles.</param>
    public static void AddOverall(EditorOverlay overlay, IView view, Vec3 min, Vec3 max, IReadOnlyList<ScreenPoint> keepClear)
    {
        Vec3 centre = (min + max) / 2;
        foreach (Axis axis in Axes.All)
        {
            if (OutlineEdge(view, min, max, axis) is not var (a, b, visible) || IsShort(view, a, b)) continue;
            if (SideAwayFrom(view, a, b, centre) is not { } side) continue;
            string text = Metres(max[axis] - min[axis]);
            double pixel = view.PixelSize(visible.Middle);
            Vec3 nearest = side * (OverallPixels[0] * pixel), overshoot = side * (OvershootPixels * pixel);
            var (at, offset) = ClearPlace(view, visible, side, OverallPixels, text, keepClear) ?? (visible.Middle + nearest, nearest);
            overlay.Lines.Add(new(a + offset, b + offset, OverlayRole.Dimension, 1.5));
            overlay.Lines.Add(new(a + overshoot, a + offset + overshoot, OverlayRole.Dimension, 1.5));
            overlay.Lines.Add(new(b + overshoot, b + offset + overshoot, OverlayRole.Dimension, 1.5));
            overlay.Labels.Add(new(at, text));
        }
    }

    /// <param name="keepClear">Screen positions that labels must not cover, such as those of the gizmo's handles.</param>
    public static void AddLengths(EditorOverlay overlay, IView view, IReadOnlyCollection<MeasuredSide> sides, IReadOnlyList<ScreenPoint> keepClear)
    {
        if (sides.Count > MostSides) return;
        foreach (var (a, b, awayFrom, amount) in sides)
        {
            if (IsShort(view, a, b) || PartOnScreen(view, a, b) is not { } visible || SideAwayFrom(view, a, b, awayFrom) is not { } side) continue;
            string text = amount is { } typed ? typed.Text + typed.Unit : Metres((b - a).Length);
            if (ClearPlace(view, visible, side, LengthPixels, text, keepClear) is var (at, _)) overlay.Labels.Add(new(at, text, amount));
        }
    }

    public static IEnumerable<MeasuredSide> SidesOf(IReadOnlyList<Vec3> outline, IView view)
    {
        Vec3 centre = Vec3.Mean(outline);
        var kept = new List<MeasuredSide>();
        foreach (var (a, b) in outline.Select((p, i) => (A: p, B: outline[(i + 1) % outline.Count])).OrderBy(s => ((s.A + s.B) / 2 - view.CameraPosition).Length))
            if (!kept.Any(k => AreParallelAndSameLength(k.B - k.A, b - a))) kept.Add(new MeasuredSide(a, b, centre));
        return kept;
    }

    private static bool AreParallelAndSameLength(Vec3 a, Vec3 b) => a.IsAt(b) || a.IsAt(-b);

    private static string Metres(double length) => length.ToString("0.##", CultureInfo.InvariantCulture) + " m";

    /// <summary>
    /// Edge of a box along an axis that is on its outline as the camera sees it. Prefers the lowest on the screen, or for
    /// vertical edges the furthest right.
    /// </summary>
    private static (Vec3 A, Vec3 B, Segment Visible)? OutlineEdge(IView view, Vec3 min, Vec3 max, Axis along)
    {
        (Vec3 A, Vec3 B, Segment Visible)? best = null;
        double bestRank = double.NegativeInfinity;
        var (u, v) = along.Others();
        foreach (bool atMaxU in new[] { false, true })
            foreach (bool atMaxV in new[] { false, true })
            {
                if (IsSeen(u, atMaxU) == IsSeen(v, atMaxV)) continue;
                Vec3 a = min.With(u, (atMaxU ? max : min)[u]).With(v, (atMaxV ? max : min)[v]), b = a.With(along, max[along]);
                if (PartOnScreen(view, a, b) is not { } visible || view.ToScreen(visible.Middle) is not { } at) continue;
                double rank = along == Axis.Y ? at.X : -at.Y;
                if (rank <= bestRank) continue;
                best = (a, b, visible);
                bestRank = rank;
            }
        return best;

        bool IsSeen(Axis side, bool atMax) => atMax ? view.CameraPosition[side] > max[side] : view.CameraPosition[side] < min[side];
    }

    private static bool IsShort(IView view, Vec3 a, Vec3 b) =>
        view.ToScreen(a) is { } sa && view.ToScreen(b) is { } sb && sa.DistanceTo(sb) < ShortestPixels;

    private static Segment? PartOnScreen(IView view, Vec3 a, Vec3 b)
    {
        int first = -1, last = -1;
        for (int i = 0; i <= Samples; i++)
        {
            if (view.ToScreen(At(i)) is not { } s) continue;
            if (!IsOnScreen(view, s, ScreenMargin, ScreenMargin)) continue;
            if (first < 0) first = i;
            last = i;
        }
        return first < 0 ? null : new(At(first), At(last));

        Vec3 At(int sample) => Geometry3.Lerp(a, b, (double)sample / Samples);
    }

    /// <summary>Takes the nearest place to the line, then to its middle, that covers none of the positions to keep clear.</summary>
    private static (Vec3 At, Vec3 Offset)? ClearPlace(IView view, Segment line, Vec3 side, IReadOnlyList<double> pixelsAway, string text, IReadOnlyList<ScreenPoint> keepClear)
    {
        var (halfWidth, halfHeight) = HalfSize(view, text);
        foreach (double pixels in pixelsAway)
        {
            Vec3 offset = side * (pixels * view.PixelSize(line.Middle));
            foreach (double along in FromTheMiddle)
            {
                Vec3 at = Geometry3.Lerp(line.A, line.B, along) + offset;
                if (view.ToScreen(at) is { } s && IsOnScreen(view, s, halfWidth, halfHeight) && !keepClear.Any(p => IsCovered(p, s))) return (at, offset);
            }
        }
        return null;

        bool IsCovered(ScreenPoint p, ScreenPoint label) =>
            Math.Abs(p.X - label.X) < halfWidth + HandleClearance && Math.Abs(p.Y - label.Y) < halfHeight + HandleClearance;
    }

    /// <summary>In pixels. The width is an estimate that is slightly too wide for digits.</summary>
    private static (double Width, double Height) HalfSize(IView view, string text)
    {
        double scale = view.ScreenHeight / 1080;
        return ((4.5 * text.Length + 6) * scale, 12 * scale);
    }

    private static bool IsOnScreen(IView view, ScreenPoint s, double marginX, double marginY) =>
        s.X >= marginX && s.Y >= marginY && s.X <= view.ScreenWidth - marginX && s.Y <= view.ScreenHeight - marginY;

    private static Vec3? SideAwayFrom(IView view, Vec3 a, Vec3 b, Vec3 point)
    {
        Vec3 side = (b - a).Cross(view.CameraPosition - a);
        if (side.Length < 1e-9) return null; // the line is seen end-on
        side /= side.Length;
        return (point - a).Dot(side) > 0 ? -side : side;
    }

    private readonly record struct Segment(Vec3 A, Vec3 B)
    {
        public Vec3 Middle => (A + B) / 2;
    }
}
