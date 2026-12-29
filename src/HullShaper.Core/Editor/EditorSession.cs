using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Editing state of a vehicle's bodies: the selection, the active tool, and the drag or shape in progress. Every completed edit
/// is committed to the <see cref="IMeshDocument"/> as a single undo step. The amounts of a drag stay open after the handle
/// is let go, and typing in them changes the same step.
/// </summary>
public sealed class EditorSession
{
    private const string SelectFacePrompt = "Select a face to extrude | Right Click: Cancel";
    private const double ClickRadius = 5;

    private MeshState _state;
    private BodyMesh _selectedOn;
    private EditorSelection _selection = EditorSelection.Empty;
    private Pick? _hover;
    private Handle? _hoveredHandle;
    private PointerPress? _press;
    private OpenDrag? _drag;
    private DrawTool? _draw;
    private bool _isScalingNewBody;
    private (ScreenPoint At, int Count)? _bodyClicks;

    public EditorSession(IMeshDocument document)
    {
        Document = document;
        _selectedOn = document.Current;
        _state = new MeshState(document.Current);
    }

    public IMeshDocument Document { get; }

    public BodyMesh Mesh => LiveDrag?.Edit.Preview ?? Document.Current;

    public EditorTool Tool => _draw?.Tool ?? EditorTool.Select;
    public GizmoMode GizmoMode { get; private set; }

    /// <summary>The next move drag extrudes the selected faces. Until then, only faces can be selected.</summary>
    public bool ExtrudeArmed { get; private set; }

    public EditorSelection Selection => _selection.Within(State);
    public Notice? Notice { get; private set; }

    public bool IsDragging => LiveDrag is { IsHeld: true };

    /// <summary>A body and its mirror image count separately.</summary>
    public int BodyCount => State.Bodies.Count;

    public SelectionBox? Box => _press?.Box;

    public IReadOnlyList<Amount> Amounts => EditInProgress?.Amounts ?? [];

    public bool IsTyping => EditInProgress is { IsTyping: true };

    public string SelectedText => EditInProgress?.SelectedText ?? "";

    public string Prompt => EditInProgress?.Refusal?.Reason ?? (ExtrudeArmed && Selection.IsEmpty ? SelectFacePrompt : "");

    public bool IsToolActive => _draw is not null || ExtrudeArmed;

    public bool IsSnapping => IsDragging || _draw is not null || _hoveredHandle is not null;

    /// <summary>Null once the mesh has changed under the drag, as it does when the edit before is undone.</summary>
    private OpenDrag? LiveDrag => _drag is { } drag && ReferenceEquals(drag.Committed ?? drag.Edit.Start, Document.Current) ? drag : null;

    private DrawTool? LiveDraw => _draw is { } draw && draw.IsOn(Document.Current) ? draw : null;

    private IEditInProgress? EditInProgress => LiveDrag?.Edit ?? (IEditInProgress?)LiveDraw;

    private MeshState State => ReferenceEquals(_state.Mesh, Mesh) ? _state : _state = new MeshState(Mesh);

    public void PointerMoved(IView view, ScreenPoint pointer, SnapStep snapping = SnapStep.Blocks)
    {
        DropStaleState();
        if (LiveDrag is { IsHeld: true } drag) drag.Edit.PointTo(view, pointer, snapping);
        else if (_press is { } press) press.PointTo(pointer);
        else if (_draw is { } draw) draw.PointTo(State, view, pointer, snapping);
        else
        {
            _hoveredHandle = CurrentGizmo()?.HandleAt(view, pointer);
            _hover = _hoveredHandle is null ? PickAt(view, pointer) : null;
        }
    }

    public void PointerPressed(IView view, ScreenPoint pointer, bool toggle, SnapStep snapping = SnapStep.Blocks)
    {
        FinishDrag();
        if (_draw is { } draw)
        {
            draw.PointTo(State, view, pointer, snapping);
            PlacePoint(draw);
        }
        else if (CurrentGizmo() is { } gizmo && gizmo.HandleAt(view, pointer) is { } handle) StartDrag(gizmo, handle, view, pointer);
        else _press = new PointerPress(pointer, toggle, PickAt(view, pointer));
    }

    public void PointerReleased(IView view)
    {
        DropStaleState();
        if (LiveDrag is { } drag)
        {
            if (drag.IsHeld && !drag.Edit.IsTyping) CommitDrag(drag);
            drag.IsHeld = false;
        }
        if (_press is not { } press) return;
        _press = null;
        if (press.Box is { } box)
        {
            IEnumerable<Pick> boxed = State.Picker.PicksIn(view, box).Where(p => !ExtrudeArmed || p is FacePick);
            Select(press.Toggles ? _selection.With(boxed) : EditorSelection.Of([.. boxed]));
        }
        else if (press.Pick is not { } pick) Select(press.Toggles ? _selection : EditorSelection.Empty);
        else Select(press.Toggles ? _selection.Toggled(pick) : EditorSelection.Of(pick));
    }

    /// <summary>
    /// Select the whole body under the pointer. Double clicking again in the same place selects the next body behind it,
    /// then starts over, so that a body inside another can be reached.
    /// </summary>
    public void PointerDoubleClicked(IView view, ScreenPoint pointer, bool add)
    {
        FinishDrag();
        _press = null;
        MeshState state = State;
        List<HashSet<int>> under = [.. state.Picker.FacesUnder(view, pointer).Select(f => state.BodyOfFace(f.Face)).Distinct()];
        if (under.Count == 0) return;
        int count = _bodyClicks is var (at, before) && at.DistanceTo(pointer) <= ClickRadius ? before + 1 : 0;
        _bodyClicks = (pointer, count);
        HashSet<int> body = under[count % under.Count];
        IEnumerable<Pick> faces = state.Mesh.Faces.Where(f => body.Contains(f.Value.Loop[0])).Select(f => new FacePick(f.Key));
        Select(add ? _selection.With(faces) : EditorSelection.Of([.. faces]));
    }

    public void StartScalingNewBody(IEnumerable<int> faces)
    {
        DropStaleState();
        SetGizmoMode(GizmoMode.Scale);
        _selection = EditorSelection.Of([.. faces.Select(f => new FacePick(f))]);
        _isScalingNewBody = true;
    }

    public void Type(char c) => EditAmounts(a => a.Type(c));

    public void Press(TextKey key, bool extend) => EditAmounts(a => a.Press(key, extend));

    public void NextAmount(bool backwards) => EditAmounts(a => a.Next(backwards));

    public void SelectAmount(int field) => EditAmounts(a => a.Select(field));

    public void PlaceCaret(int field, int position, bool extend) => EditAmounts(a => a.PlaceCaret(field, position, extend));

    private void EditAmounts(Action<TypedAmounts> edit) => EditInProgress?.EditAmounts(edit);

    public void ApplyAmounts()
    {
        if (LiveDrag is { Edit: { IsTyping: true, Refusal: { } refusal } }) Notify(refusal);
        else if (LiveDrag is not null) FinishDrag();
        else if (LiveDraw is { HasPoints: true } draw) PlacePoint(draw);
    }

    public void FinishDrag()
    {
        DropStaleState();
        if (LiveDrag is { Edit: { IsTyping: true, Refusal: { } refusal } }) Notify(refusal);
        else if (LiveDrag is { } drag) CommitDrag(drag);
        _drag = null;
    }

    /// <summary>
    /// Back out of the innermost thing in progress: a drag or box, a partly drawn shape, the drawing tool, an armed
    /// extrude, then the selection along with scaling or rotating.
    /// </summary>
    public void Cancel()
    {
        DropStaleState();
        if (_drag is not null) _drag = null;
        else if (_press is not null) _press = null;
        else if (_draw is { HasPoints: true } draw) draw.DropPoints();
        else if (IsToolActive) SetGizmoMode(GizmoMode.Move);
        else
        {
            SetGizmoMode(GizmoMode.Move);
            _selection = EditorSelection.Empty;
        }
    }

    public void SetTool(EditorTool tool)
    {
        _drag = null;
        _press = null;
        _draw = tool == EditorTool.Select ? null : new DrawTool(tool);
        ExtrudeArmed = false;
        _isScalingNewBody = false;
        _hover = null;
        _hoveredHandle = null;
    }

    public void SetGizmoMode(GizmoMode mode)
    {
        SetTool(EditorTool.Select);
        GizmoMode = mode;
    }

    public void ToggleExtrude()
    {
        DropStaleState();
        bool armed = !ExtrudeArmed;
        SetGizmoMode(GizmoMode.Move);
        ExtrudeArmed = armed;
        if (armed) _selection = EditorSelection.Of([.. _selection.Items.OfType<FacePick>()]);
    }

    public void DeleteSelected()
    {
        FinishDrag();
        if (_selection.IsEmpty)
        {
            Notify(Refusal.NothingSelected);
            return;
        }
        if (_selection.Items.All(p => p is FoldPick))
        {
            Notify(Refusal.FoldsCantBeDeleted);
            return;
        }
        EditResult result = Document.Current.Delete(new Selection(_selection.Vertices, _selection.Edges, _selection.Faces, _selection.Sketches));
        if (result.Mesh is { IsEmpty: true }) Document.Remove();
        else if (!TryCommit(result)) return;
        _selection = EditorSelection.Empty;
    }

    public void MakeEdges()
    {
        FinishDrag();
        TryCommit(Document.Current.MakeEdges(_selection.Folds.Select(f => new Chord(f.Edge, f.Face))));
    }

    public void FlipFolds()
    {
        FinishDrag();
        TryCommit(Document.Current.FlipFolds(_selection.Faces.Concat(_selection.Folds.Select(f => f.Face)).Distinct()));
    }

    public EditorOverlay BuildOverlay(IView view)
    {
        MeshState state = State;
        EditorSelection selection = Selection;
        var overlay = new EditorOverlay();
        Gizmo? gizmo = CurrentGizmo();
        SelectionOverlay.AddDimensions(overlay, view, state, selection, keepClear: gizmo?.PointsOnHandles(view) ?? []);
        SelectionOverlay.AddSelected(overlay, state, selection);
        if (!IsDragging && _hover is { } hover && hover.ExistsIn(state) && !selection.Contains(hover))
            SelectionOverlay.AddHighlight(overlay, state, hover, OverlayRole.Hover);
        LiveDraw?.Draw(overlay, view);
        gizmo?.Draw(overlay, view, LiveDrag is { IsHeld: true } held ? held.Edit.Handle : _hoveredHandle);
        if (LiveDrag is { } drag) overlay.Amounts = new AmountRow(drag.Edit.Amounts, Beside: drag.IsHeld ? null : drag.Edit.GripAt(view));
        return overlay;
    }

    private void StartDrag(Gizmo gizmo, Handle handle, IView view, ScreenPoint pointer)
    {
        List<int>? extruded = ExtrudeArmed ? [.. _selection.Faces] : null;
        ExtrudeArmed = false;
        // Sketches become vertices and edges once they are moved.
        BodyMesh start = Document.Current;
        EditResult resolved = start.ResolveSketches(_selection.Sketches);
        if (resolved.Mesh is not { } edited)
        {
            Notify(resolved.Refusal!);
            return;
        }
        EditorSelection resolvedSelection = _selection.ResolvedOn(edited);
        List<int> vertices = [.. _selection.AllVertices(start).Concat(resolvedSelection.AllVertices(edited)).Distinct()];
        if (vertices.Count == 0) vertices = [.. edited.Vertices.Keys];
        var grab = new Grab(gizmo, new EditedPart(edited, vertices, extruded), view, pointer);
        _drag = new OpenDrag(new GizmoDrag(start, handle, grab, resolvedSelection));
    }

    private void CommitDrag(OpenDrag drag)
    {
        BodyMesh edited = drag.Edit.Preview;
        if (ReferenceEquals(edited, Document.Current)) return;
        if (drag.Committed is null) Document.Commit(edited);
        else Document.Amend(edited);
        drag.Committed = edited;
        _selection = drag.Edit.SelectionAfter;
        DropStaleState();
    }

    private void PlacePoint(DrawTool draw)
    {
        if (draw.Place() is not { } placed) return;
        if (placed.IsRefused) Notify(placed.Refusal);
        else Document.Commit(placed.Value);
    }

    private bool TryCommit(EditResult result)
    {
        if (result.IsApplied) Document.Commit(result.Mesh);
        else Notify(result.Refusal);
        return result.IsApplied;
    }

    private void Select(EditorSelection selection)
    {
        // The player didn't choose to scale a new body, so selecting anything goes back to moving.
        if (_isScalingNewBody || (selection.IsEmpty && !_selection.IsEmpty)) SetGizmoMode(GizmoMode.Move);
        _selection = selection;
    }

    private Pick? PickAt(IView view, ScreenPoint pointer)
    {
        if (!ExtrudeArmed) return State.Picker.PickAt(view, pointer);
        return State.Picker.FaceUnder(view, pointer) is var (face, _) ? new FacePick(face) : null;
    }

    private Gizmo? CurrentGizmo()
    {
        if (LiveDrag is { } drag) return drag.Edit.Moved;
        if (_draw is not null || (ExtrudeArmed && Selection.IsEmpty)) return null;
        return SelectionGizmo.Of(State, Selection, GizmoMode);
    }

    /// <summary>
    /// Let go of what belonged to an earlier mesh, such as the mesh before an undo. New parts can reuse the ids of parts
    /// that are gone, so without this the wrong parts could end up selected.
    /// </summary>
    private void DropStaleState()
    {
        if (LiveDrag is null) _drag = null;
        if (ReferenceEquals(_selectedOn, Document.Current)) return;
        _selectedOn = Document.Current;
        _selection = _selection.Within(State);
        if (_hover is { } hover && !hover.ExistsIn(State)) _hover = null;
        _draw?.DropPoints();
    }

    private void Notify(Refusal refusal) => Notice = new Notice(refusal.Reason);

    /// <summary>Drag that stays open after the handle is let go, until its amounts are applied, cancelled or clicked away from.</summary>
    private sealed class OpenDrag(GizmoDrag edit)
    {
        public GizmoDrag Edit { get; } = edit;
        public bool IsHeld { get; set; } = true;

        /// <summary>The mesh that the drag was last committed as.</summary>
        public BodyMesh? Committed { get; set; }
    }

    /// <summary>Press of the pointer off the gizmo, which becomes a selection box if the pointer is dragged.</summary>
    private sealed class PointerPress(ScreenPoint at, bool toggles, Pick? pick)
    {
        public bool Toggles { get; } = toggles;
        public Pick? Pick { get; } = pick;
        public SelectionBox? Box { get; private set; }

        public void PointTo(ScreenPoint pointer)
        {
            if (Box is not null || at.DistanceTo(pointer) > ClickRadius) Box = new SelectionBox(at, pointer);
        }
    }
}
