using System;
using BrilliantSkies.Ftd.Avatar.Build;
using HullShaper.Core;

namespace HullShaper.Mod;

/// <summary>
/// Fills the vehicle's bodies or an imported model with beams. It previews them, then places them on the vehicle or holds
/// them as a prefab.
/// </summary>
internal sealed class BeamTool(FrameSpreadWork blockWork, Action<string> notify) : IDisposable
{
    private enum Source
    {
        None,
        Body,
        Model,
    }

    private readonly BeamRenderer _renderer = new();
    private readonly ModelImporter _importer = new();
    private Source _source;
    private BodyBeams? _bodyBeams;

    public BeamOptions Options { get; } = new();

    public ModelImporter? OpenImporter => _source == Source.Model ? _importer : null;

    public ProgressModel? Progress =>
        blockWork.Progress is { } placing ? new ProgressModel(placing.Stage, placing.Fraction, placing.CanCancel ? PanelCommand.CancelPlacing : null)
        : OpenImporter?.Progress is { } import ? new ProgressModel(import.Stage, import.Fraction, PanelCommand.CancelImport)
        : null;

    public void ToggleBodyPreview() => _source = _source == Source.Body ? Source.None : Source.Body;

    public void ToggleImport()
    {
        bool opens = _source != Source.Model;
        EndPreview();
        if (!opens) return;
        _importer.Open();
        _source = Source.Model;
    }

    public void Update(BodyModule module, Symmetry mirror)
    {
        if (_source == Source.Body && module.Mesh is null) _source = Source.None;
        OpenImporter?.Update(module.Construct, mirror, Options.Settings);
    }

    public BeamMesh? PreviewOn(BodyModule module)
    {
        if (_source == Source.Model) return _importer.Beams;
        if (_source == Source.None || module.Mesh is not { } body) return null;
        ulong designVersion = module.Construct.DesignChangeCounter;
        if (_bodyBeams is not { } last || !ReferenceEquals(last.Body, body) || last.Settings != Options.Settings || last.DesignVersion != designVersion)
            _bodyBeams = last = new BodyBeams(body, Options.Settings, designVersion, BeamMesh.Of(BeamLayout.Of(body, Options.Settings, OccupiedCells.Of(module.Construct))));
        return last.Beams;
    }

    public void Draw(BodyModule module, UnityView view)
    {
        if (PreviewOn(module) is { } beams) _renderer.Draw(beams, Options.Material.Colour, view.ConstructToWorld);
    }

    public BeamBarModel? BarFor(BodyModule module) => PreviewOn(module) is null
        ? null
        : new BeamBarModel(Options.Material, Options.FillThreshold, Options.ShellThickness, Options.Direction, CanPlace: BeamsToPlace(module) is { Beams.Count: > 0 });

    public void Place(BodyModule module)
    {
        if (BeamsToPlace(module) is not { } beams) return;
        BodyMesh? filled = _source == Source.Body ? module.Mesh : null;
        if (BeamPlacement.Place(module.Construct, beams, Options.Material, blockWork, result => FinishPlacing(module, filled, result)) is { } refusal) notify(refusal.Reason);
        else EndPreview();
    }

    /// <summary>Also takes off the beams that were placed so far.</summary>
    public void CancelPlacing() => blockWork.Cancel();

    public void HoldAsPrefab(BodyModule module)
    {
        if (BeamsToPlace(module) is not { } beams || cBuild.GetSingleton() is not { } build) return;
        if (BeamPlacement.HoldAsPrefab(build, module.Construct, beams, Options.Material) is { } refusal)
        {
            notify(refusal.Reason);
            return;
        }
        notify($"Holding {beams.Beams.Count:#,0} {BeamPlacement.Describe(Options.Material)} as a prefab");
        EndPreview();
    }

    public void Dispose()
    {
        _renderer.Dispose();
        _importer.Dispose();
    }

    private void EndPreview()
    {
        _source = Source.None;
        _importer.Close();
    }

    /// <summary>
    /// Null while the previewed beams are about to be replaced, because the player has just changed an option or because blocks
    /// are still being placed or removed.
    /// </summary>
    private BeamLayout? BeamsToPlace(BodyModule module) =>
        blockWork.Progress is not null || OpenImporter is { IsBusy: true } ? null : PreviewOn(module)?.Layout;

    /// <summary>
    /// Tells the player how many beams were placed, and removes the bodies that they fill, as an undo step of its own. The
    /// bodies stay if any beams were left out, if the player has edited them since, if this is a redo, or if the removal
    /// couldn't be undone.
    /// </summary>
    /// <param name="filled">Null if the beams fill an imported model.</param>
    private void FinishPlacing(BodyModule module, BodyMesh? filled, PlacingResult result)
    {
        if (filled is not null && ReferenceEquals(module.Mesh, filled) && result is { IsComplete: true, IsRepeat: false } && module.CanUndoChanges) module.Remove();
        notify(result.RanOut ? $"Out of material: placed {result.Placed:#,0} of {result.Wanted:#,0} {result.Description}"
            : result.Blocked > 0 ? $"Placed {result.Placed:#,0} of {result.Wanted:#,0} {result.Description}: other blocks are in the way"
            : $"Placed {result.Placed:#,0} {result.Description}");
    }

    private sealed record BodyBeams(BodyMesh Body, BeamSettings Settings, ulong DesignVersion, BeamMesh Beams);
}
