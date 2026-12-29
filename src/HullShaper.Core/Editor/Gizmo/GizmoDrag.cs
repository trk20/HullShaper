using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Edit made with a gizmo handle, by dragging it or typing its amounts. Every update starts again from the mesh as it was
/// when the drag started, so rounding doesn't build up. Refused edits leave the last accepted preview.
/// </summary>
internal sealed class GizmoDrag : IEditInProgress
{
    // Typed numbers can be any size, and drawing the block grid on a body kilometres long would hang the game.
    private const double FurthestTyped = 1000;
    internal static readonly Refusal TooFar = new($"Must stay within {FurthestTyped:0} m");

    private readonly Gizmo _gizmo;
    private readonly BodyMesh _edited;
    private readonly HandleEdit _edit;
    private readonly Vec3 _grip;
    private readonly TypedAmounts _typed;
    private IReadOnlyList<double> _fromPointer, _requested, _applied;
    private Refusal? _editRefusal;

    /// <param name="grab">Its part's mesh is the start mesh with the sketches that the drag moves turned into vertices and edges.</param>
    public GizmoDrag(BodyMesh start, Handle handle, Grab grab, EditorSelection selectionAfter)
    {
        Start = start;
        Preview = start;
        Handle = handle;
        SelectionAfter = selectionAfter;
        Moved = grab.Gizmo;
        _gizmo = grab.Gizmo;
        _edited = grab.Part.Mesh;
        _edit = handle.Grabbed(grab);
        _grip = Geometry3.HitPlane(grab.Ray, grab.TowardsPivot, _gizmo.Pivot) is { } grip ? (grip - _gizmo.Pivot) / _gizmo.Length(grab.View) : Vec3.Zero;
        _fromPointer = _requested = _applied = _edit.Unchanged;
        _typed = new TypedAmounts(_edit.Fields, () => _applied);
    }

    public BodyMesh Start { get; }
    public BodyMesh Preview { get; private set; }
    public Handle Handle { get; }
    public EditorSelection SelectionAfter { get; }

    /// <summary>Follows the vertices during a move.</summary>
    public Gizmo Moved { get; private set; }

    /// <summary>The amounts that were applied, which can be less than the pointer asked for. Fields that are being typed in show the typed text.</summary>
    public IReadOnlyList<Amount> Amounts => _typed.Shown;

    public bool IsTyping => _typed.IsTyping;
    public string SelectedText => _typed.SelectedText;
    public Refusal? Refusal { get; private set; }

    public Vec3 GripAt(IView view) => Moved.Pivot + _grip * Moved.Length(view);

    public void PointTo(IView view, ScreenPoint pointer, SnapStep snapping)
    {
        if (_edit.ValuesAt(view, pointer, snapping) is not { } values) return;
        _fromPointer = values;
        Update();
    }

    public void EditAmounts(Action<TypedAmounts> edit)
    {
        edit(_typed);
        Update();
    }

    private void Update()
    {
        Refusal = _typed.Refusal;
        if (Refusal is not null) return;
        double[] values = [.. _fromPointer.Select((value, i) => _typed.Value(i) ?? value)];
        if (!values.SequenceEqual(_requested)) Request(values);
        Refusal = _editRefusal;
    }

    private void Request(IReadOnlyList<double> values)
    {
        _requested = values;
        AppliedEdit applied = values.SequenceEqual(_edit.Unchanged) ? new(EditResult.Applied(_edited), values, Vec3.Zero) : _edit.Apply(values);
        _editRefusal = applied.Result.Refusal ?? (IsTyping && IsTooFar(applied.Result.Mesh!) ? TooFar : null);
        if (_editRefusal is not null) return;
        // Sketches stay sketches if the drag changes nothing.
        Preview = ReferenceEquals(applied.Result.Mesh, _edited) ? Start : applied.Result.Mesh!;
        _applied = applied.Values;
        Moved = _gizmo.MovedBy(applied.Offset);
    }

    private static bool IsTooFar(BodyMesh mesh)
    {
        var (min, max) = mesh.Bounds();
        return Axes.All.Any(a => min[a] < -FurthestTyped || max[a] > FurthestTyped);
    }
}
