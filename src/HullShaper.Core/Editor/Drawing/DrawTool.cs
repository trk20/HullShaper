using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Tool that draws a point, line or rectangle on a flat area, or a line between two corners of a bent face. Clicks attach
/// to vertices, midpoints and lines near the pointer, and otherwise snap to the grid. The preview is made by applying the
/// edit, so it shows exactly what a click would do.
/// </summary>
internal sealed class DrawTool(EditorTool tool) : IEditInProgress
{
    private readonly List<DrawPoint> _placed = [];
    private DrawTarget? _target;
    private DrawPoint? _atPointer;
    private Refusal? _pointerRefusal;
    private DrawnShape? _shape;
    private DrawnAmounts? _amounts;
    private SnapStep _snapping;

    public EditorTool Tool { get; } = tool;
    public bool HasPoints => _placed.Count > 0;

    public Refusal? Refusal => _pointerRefusal ?? _amounts?.Refusal ?? (_shape is { Result: { } result } shape ? _amounts?.Unmet(shape.Points) ?? result.Refusal : null);

    public IReadOnlyList<Amount> Amounts => _amounts?.Shown ?? [];

    public bool IsTyping => _amounts is { IsTyping: true };
    public string SelectedText => _amounts?.SelectedText ?? "";

    public void EditAmounts(Action<TypedAmounts> edit)
    {
        _amounts?.Edit(edit);
        Preview();
    }

    /// <summary>False once the mesh has changed under the shape, as it does on an undo.</summary>
    public bool IsOn(BodyMesh mesh) => _target is null || ReferenceEquals(_target.State.Mesh, mesh);

    public void DropPoints()
    {
        _amounts = null;
        _placed.Clear();
        _target = null;
        _atPointer = null;
        _shape = null;
    }

    public void PointTo(MeshState state, IView view, ScreenPoint pointer, SnapStep snapping)
    {
        // Typed sizes keep the shape, even while the pointer is off the face's plane.
        if (!IsTyping) _atPointer = null;
        _pointerRefusal = null;
        _snapping = snapping;
        if (HasPoints) PointAtNext(view, pointer);
        else PointAtFirst(state, view, pointer);
        Preview();
    }

    private void PointAtFirst(MeshState state, IView view, ScreenPoint pointer)
    {
        if (state.Picker.FaceUnder(view, pointer) is not var (face, onFace))
        {
            _target = null;
            return;
        }
        if (_target?.Face != face || !IsOn(state.Mesh)) _target = new DrawTarget(state, face);
        if (!_target.IsBent) _atPointer = _target.PointAt(view, pointer, onFace, _snapping);
        else if (Tool != EditorTool.Line) _pointerRefusal = Refusal.NotFlat;
        else
        {
            _atPointer = _target.CornerAt(view, pointer);
            if (_atPointer is null) _pointerRefusal = Refusal.NeedsCorners;
        }
    }

    private void PointAtNext(IView view, ScreenPoint pointer)
    {
        if (_target is not { } target) return;
        if (target.IsBent) _atPointer = target.CornerAt(view, pointer);
        else if (Geometry3.HitPlane(view.RayThrough(pointer), target.Plane.Normal, target.Plane.Centroid) is { } onPlane)
            _atPointer = target.PointAt(view, pointer, onPlane, _snapping);
    }

    private void Preview()
    {
        if (_atPointer is not { } atPointer || _target is not { } target)
        {
            _shape = null;
            return;
        }
        IReadOnlyList<DrawPoint> points = _amounts is { IsTyping: true } typed ? typed.Fitted(atPointer.At, _snapping) : [.. _placed, atPointer];
        _shape = DrawnShape.Of(target, Tool, points, _shape);
    }

    /// <returns>Null if the shape needs another point.</returns>
    public Outcome<BodyMesh>? Place()
    {
        if (_pointerRefusal is { } notHere) return notHere;
        if (_shape is not { } shape || _atPointer is not { } atPointer || _target is not { } target) return null;
        if (shape.Result is not { } result)
        {
            _placed.Add(atPointer);
            if (!target.IsBent) _amounts = new DrawnAmounts(Tool, atPointer.At, target.Plane, target.SelfPlanes, () => _shape?.Points ?? []);
            return null;
        }
        if (Refusal is { } refusal) return refusal;
        DropPoints();
        return result.Mesh!;
    }

    public void Draw(EditorOverlay overlay, IView view)
    {
        if (_target is not { } target) return;
        OverlayRole tint = _pointerRefusal is null ? OverlayRole.DrawTarget : OverlayRole.DrawInvalid;
        foreach (int face in target.Area) overlay.AddFace(target.State, face, tint);
        if (_shape is not { } shape) return;
        AddLabels(overlay, shape, view);
        OverlayRole role = Refusal is null ? OverlayRole.DrawShape : OverlayRole.DrawInvalid;
        AddOutline(p => p);
        foreach (Reflection r in target.State.Mirror.Reflections) AddOutline(r.Apply);

        void AddOutline(Func<Vec3, Vec3> map)
        {
            foreach (var (a, b) in shape.Segments) overlay.Lines.Add(new(map(a), map(b), role, 2.5));
            foreach (Vec3 p in shape.Points) overlay.Points.Add(new(map(p), role, 9));
        }
    }

    private void AddLabels(EditorOverlay overlay, DrawnShape shape, IView view)
    {
        IReadOnlyList<Amount> amounts = Amounts;
        IReadOnlyCollection<MeasuredSide> sides = SidesOf(shape, view);
        Dimensions.AddLengths(overlay, view, _amounts is { } drawn ? drawn.OnSides(sides, amounts) : sides, keepClear: []);
        List<Amount> withoutSide = [.. amounts.Where(a => !overlay.Labels.Any(l => l.Amount == a))];
        if (withoutSide.Count > 0) overlay.Amounts = new AmountRow(withoutSide, Beside: _amounts?.LineEnd(shape.Points));
    }

    private static IReadOnlyCollection<MeasuredSide> SidesOf(DrawnShape shape, IView view)
    {
        if (shape.IsClosed) return [.. Dimensions.SidesOf(shape.Points, view)];
        // Labels go on the side away from this point, so they end up below the line.
        Vec3 farAbove = view.CameraPosition + new Vec3(0, 1e6, 0);
        return [.. shape.Segments.Select(s => new MeasuredSide(s.A, s.B, farAbove))];
    }
}
