using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Move, scale or rotate handles at a pivot, the same size on the screen at any distance. Handles that would take the
/// pivot out of a mirror plane that it is held in are left out.
/// </summary>
/// <param name="mirrorAxes">Normals of the mirror planes that the pivot is held in.</param>
/// <param name="outward">Direction out of the body. Handles point to its side of each axis, so that they don't start inside the body.</param>
internal sealed class Gizmo(GizmoMode mode, Vec3 pivot, IReadOnlyCollection<Axis> mirrorAxes, Vec3 outward)
{
    private const double LengthPixels = 110, HandleRadius = 8;

    public Vec3 Pivot { get; } = pivot;

    public IReadOnlyList<Axis> FreeAxes { get; } = [.. Axes.All.Where(a => !mirrorAxes.Contains(a))];

    private IEnumerable<Handle> Handles => mode switch
    {
        GizmoMode.Move => MoveHandles,
        GizmoMode.Scale => Axes.All.Select(a => new ScaleHandle(a)).Append<Handle>(new UniformScaleHandle()),
        _ => RotationAxes.Select(a => new RingHandle(a)),
    };

    private IEnumerable<Handle> MoveHandles
    {
        get
        {
            foreach (Axis axis in FreeAxes) yield return new ArrowHandle(axis);
            foreach (Axis normal in Axes.All)
                if (FreeAxes.Count(a => a != normal) == 2) yield return new SquareHandle(normal);
            if (FreeAxes.Count > 0) yield return new FreeHandle();
        }
    }

    private IEnumerable<Axis> RotationAxes => mirrorAxes.Count switch
    {
        0 => Axes.All,
        1 => mirrorAxes,
        _ => [],
    };

    public Gizmo MovedBy(Vec3 offset) => new(mode, Pivot + offset, mirrorAxes, outward);

    /// <summary>Unit vector to the side of the axis that the handles point to.</summary>
    public Vec3 Along(Axis axis) => Geometry3.Unit(axis) * (outward[axis] < -Tolerances.Rounding ? -1 : 1);

    public double Length(IView view) => LengthPixels * view.PixelSize(Pivot);

    public Vec3 OnAxis(Axis axis, double fraction, IView view) => Pivot + Along(axis) * (fraction * Length(view));

    /// <summary>Screen positions along the handles, close enough together to tell what would cover them.</summary>
    public IReadOnlyList<ScreenPoint> PointsOnHandles(IView view) =>
        [.. Handles.SelectMany(h => h.Points(this, view)).Select(view.ToScreen).OfType<ScreenPoint>()];

    public Handle? HandleAt(IView view, ScreenPoint pointer)
    {
        Handle? best = null;
        double bestDistance = HandleRadius;
        foreach (Handle handle in Handles)
        {
            if (handle.DistanceTo(pointer, this, view) is not { } distance || distance >= bestDistance) continue;
            best = handle;
            bestDistance = distance;
        }
        return best;
    }

    public void Draw(EditorOverlay overlay, IView view, Handle? highlighted)
    {
        foreach (Handle handle in Handles) handle.Draw(overlay, this, view, isHighlighted: handle == highlighted);
    }
}
