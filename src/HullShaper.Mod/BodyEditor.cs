using System;
using BrilliantSkies.Ftd.Avatar.Build;
using BrilliantSkies.PlayerProfiles;
using HullShaper.Core;
using UnityEngine;

namespace HullShaper.Mod;

internal sealed record ShownBody(MainConstruct Construct, BodyMesh Mesh, bool WithFaces);

/// <summary>
/// Body editor for build mode. 
/// Passes mouse and key input to the <see cref="EditorSession"/> of the vehicle being built on and runs the toolbar commands. 
/// The bodies use the build mirror's planes whenever they are symmetric about them.
/// </summary>
internal sealed class BodyEditor : IDisposable
{
    private const float RemoveConfirmSeconds = 4f;
    private const int NewBodyBlocks = 5;

    private readonly EditorKeys _keys;
    private readonly GameKeys _gameKeys;
    private readonly PointerInput _pointerInput;
    private readonly OverlayRenderer _overlay = new();
    private readonly Notices _notices = new(() => Time.unscaledTime);
    private bool _isBodyShown = true;
    private float? _removeArmedAt;
    private Vector2 _pointerAt;

    /// <param name="blockWork">Places and removes beams, which goes on while the editor isn't shown.</param>
    public BodyEditor(FrameSpreadWork blockWork, EditorKeys keys, GameKeys gameKeys)
    {
        _keys = keys;
        _gameKeys = gameKeys;
        Beams = new BeamTool(blockWork, _notices.Add);
        Panel = new BodyPanel(
            new PanelActions(
                Run,
                PickMaterial: material => Beams.Options.Material = material,
                SetFillThreshold: fraction => Beams.Options.FillThreshold = fraction,
                ChooseModel: file => Beams.OpenImporter?.Choose(file),
                SetImportOptions: options => Beams.OpenImporter?.SetOptions(options)),
            EditorKeys.NameOfKeyFor);
        _pointerInput = new PointerInput(Panel);
    }

    public IPointer Pointer { get; set; } = new Mouse();

    public BodyPanel Panel { get; }
    public BeamTool Beams { get; }
    public BuildFocus? Focus { get; private set; }
    public EditorSession? Session { get; private set; }

    public bool IsShown => Focus is { CursorShown: true };

    public bool MirrorIsRefused { get; private set; }

    private bool CanEditBody => _isBodyShown && Beams.OpenImporter is null;

    private bool IsRemoveArmed => _removeArmedAt is { } armed && Time.unscaledTime - armed < RemoveConfirmSeconds;

    public void Update()
    {
        Focus = BuildFocus.Current();
        if (!IsShown || Focus is not { } focus)
        {
            _keys.Update(session: null, _isBodyShown);
            if (Session is { Tool: EditorTool.Select, Amounts.Count: > 0 } dragged) dragged.Cancel();
            Panel.Hide();
            return;
        }
        BodyModule module = BodyModule.Of(focus.Construct);
        MatchSession(module);
        _keys.Update(_gameKeys.ReachBuildMode && Beams.OpenImporter is null ? Session : null, _isBodyShown);
        Beams.Update(module, focus.Mirror);
        UsePointer(module, focus);
        if (_keys.PressedHotkey() is { } command) Run(command);
        if (Session is not { IsTyping: true }) UseGameKeys();
        MatchSession(module);
        if (Session is { } session) _notices.AddFrom(session);
        Panel.Show(PanelFor(module));
    }

    public ShownBody? ShownBody()
    {
        if (!CanEditBody || Focus is not { } focus) return null;
        BodyModule module = BodyModule.Of(focus.Construct);
        if (module.Mesh is not { } saved) return null;
        BodyMesh mesh = Session is { } session && session.Document == module ? session.Mesh : saved;
        // The faces would Z-fight with the previewed beams.
        return new ShownBody(focus.Construct, mesh, WithFaces: Beams.PreviewOn(module) is null);
    }

    public void DrawOverlay()
    {
        if (!IsShown || Focus is not { } focus || Camera.main is not { } camera)
        {
            Panel.Amounts.Hide();
            return;
        }
        var view = new UnityView(camera, focus.Construct);
        Beams.Draw(BodyModule.Of(focus.Construct), view);
        if (!CanEditBody || Session is not { } session)
        {
            Panel.Amounts.Hide();
            return;
        }
        EditorOverlay overlay = session.BuildOverlay(view);
        _overlay.Draw(overlay, view);
        Panel.Amounts.Show(overlay, view, _pointerAt);
    }

    public void Dispose()
    {
        Panel.Dispose();
        _overlay.Dispose();
        Beams.Dispose();
    }

    private void MatchSession(BodyModule module)
    {
        if (module.Mesh is null) Session = null;
        else if (Session?.Document != module) Session = new EditorSession(module);
    }

    private void UsePointer(BodyModule module, BuildFocus focus)
    {
        PointerFrame pointer = Pointer.Read();
        _pointerAt = pointer.At;
        if (pointer.LeftWentDown || pointer.RightWentDown) Panel.CloseListsUnlessAt(pointer.At);
        if (Session is not { } session) return;
        if (!session.IsDragging) FollowMirror(module, focus.Mirror);
        if (CanEditBody && Camera.main is { } camera) _pointerInput.Apply(pointer, session, new UnityView(camera, focus.Construct));
    }

    /// <summary>The change isn't an undo step.</summary>
    private void FollowMirror(BodyModule module, Symmetry mirror)
    {
        if (module.Mesh is not { } current) return;
        EditResult result = current.WithSymmetry(mirror);
        MirrorIsRefused = !result.IsApplied;
        if (result.Mesh is { } mesh && !ReferenceEquals(mesh, current)) module.SetWithoutUndo(mesh);
    }

    private void UseGameKeys()
    {
        bool undo = _gameKeys.WentDownWhileIgnored(KeyInputsFtd.Undo), redo = _gameKeys.WentDownWhileIgnored(KeyInputsFtd.Redo);
        if (undo || redo) cBuild.GetSingleton()?.UndoOrRedo(undo, redo);
        if (CanEditBody && Session is { } session && _gameKeys.WentDownWhileIgnored(KeyInputsFtd.BreadboardDelete)) session.DeleteSelected();
    }

    private void Run(PanelCommand command)
    {
        if (Focus is not { } focus) return;
        BodyModule module = BodyModule.Of(focus.Construct);
        Session?.FinishDrag();
        if (command != PanelCommand.RemoveBody) _removeArmedAt = null;
        switch (command)
        {
            case PanelCommand.NewBody:
                AddBody(module, focus);
                break;
            case PanelCommand.RemoveBody:
                ConfirmThenRemove(module);
                break;
            case PanelCommand.ToggleBody:
                _isBodyShown = !_isBodyShown;
                if (!_isBodyShown) Session?.Cancel();
                break;
            case PanelCommand.Beams:
                Beams.ToggleBodyPreview();
                break;
            case PanelCommand.Import:
                Session?.Cancel();
                Beams.ToggleImport();
                break;
            case PanelCommand.OpenModelsFolder:
                Application.OpenURL(new Uri(ModelFolder.FullPath).AbsoluteUri);
                break;
            case PanelCommand.StartImport:
                Beams.OpenImporter?.Start();
                break;
            case PanelCommand.CancelImport:
                Beams.OpenImporter?.Stop();
                break;
            case PanelCommand.ShellThinner:
                Beams.Options.StepThickness(-1);
                break;
            case PanelCommand.ShellThicker:
                Beams.Options.StepThickness(1);
                break;
            case PanelCommand.BeamsAcross:
                Beams.Options.Direction = Axis.X;
                break;
            case PanelCommand.BeamsUp:
                Beams.Options.Direction = Axis.Y;
                break;
            case PanelCommand.BeamsForeAndAft:
                Beams.Options.Direction = Axis.Z;
                break;
            case PanelCommand.PlaceBeams:
                Beams.Place(module);
                break;
            case PanelCommand.CancelPlacing:
                Beams.CancelPlacing();
                break;
            case PanelCommand.MakePrefab:
                Beams.HoldAsPrefab(module);
                break;
            default:
                if (Session is { } session) UseTool(session, command);
                break;
        }
        MatchSession(module);
    }

    private void AddBody(BodyModule module, BuildFocus focus)
    {
        Session?.Cancel();
        var (mesh, cube) = (module.Mesh ?? BodyMesh.Empty(focus.Mirror)).WithCube(focus.Marker, NewBodyBlocks);
        module.Commit(mesh);
        MatchSession(module);
        Session?.StartScalingNewBody(cube);
        _isBodyShown = true;
    }

    private void ConfirmThenRemove(BodyModule module)
    {
        if (IsRemoveArmed) module.Remove();
        _removeArmedAt = IsRemoveArmed ? null : Time.unscaledTime;
    }

    /// <summary>Choosing a tool that is already in use goes back to moving the selection.</summary>
    private static void UseTool(EditorSession session, PanelCommand command)
    {
        switch (command)
        {
            case PanelCommand.FlipFold: session.FlipFolds(); break;
            case PanelCommand.MakeEdge: session.MakeEdges(); break;
            case PanelCommand.Extrude: session.ToggleExtrude(); break;
            case PanelCommand.Deform: session.SetGizmoMode(GizmoMode.Move); break;
            case var _ when command == ActiveTool(session): session.SetGizmoMode(GizmoMode.Move); break;
            case PanelCommand.Scale: session.SetGizmoMode(GizmoMode.Scale); break;
            case PanelCommand.Rotate: session.SetGizmoMode(GizmoMode.Rotate); break;
            case PanelCommand.Point: session.SetTool(EditorTool.Point); break;
            case PanelCommand.Line: session.SetTool(EditorTool.Line); break;
            case PanelCommand.Rectangle: session.SetTool(EditorTool.Rectangle); break;
            default: throw new ArgumentOutOfRangeException(nameof(command), command, "Not a tool");
        }
    }

    private static PanelCommand ActiveTool(EditorSession session) => session switch
    {
        { Tool: EditorTool.Point } => PanelCommand.Point,
        { Tool: EditorTool.Line } => PanelCommand.Line,
        { Tool: EditorTool.Rectangle } => PanelCommand.Rectangle,
        { ExtrudeArmed: true } => PanelCommand.Extrude,
        { GizmoMode: GizmoMode.Scale } => PanelCommand.Scale,
        { GizmoMode: GizmoMode.Rotate } => PanelCommand.Rotate,
        _ => PanelCommand.Deform,
    };

    private PanelModel PanelFor(BodyModule module)
    {
        var model = new PanelModel { Beams = Beams.BarFor(module), Progress = Beams.Progress };
        if (Beams.OpenImporter is { } importer)
        {
            return model with
            {
                Import = new ImportBarModel(importer.Files, importer.File, importer.Options, importer.LongestLength, importer.CanStart),
                Message = _notices.Current ?? importer.Status,
            };
        }
        if (Session is not { } session)
            return model with { Message = _notices.Current ?? (module.LoadProblem is { } problem ? $"The saved body can't be loaded: {problem}" : "") };
        return model with
        {
            HasBody = true,
            IsBodyShown = _isBodyShown,
            HasSeveralBodies = session.BodyCount > 1,
            ActiveTool = ActiveTool(session),
            IsRemoveArmed = IsRemoveArmed,
            Box = session.Box,
            Message = _notices.Current ?? PromptFor(session),
        };
    }

    private string PromptFor(EditorSession session) =>
        session.Prompt is { Length: > 0 } prompt ? prompt
        : ControlsPrompt.For(session) is { Length: > 0 } controls ? controls
        : MirrorIsRefused ? "Body isn't symmetric across the build mirror"
        : "";
}
