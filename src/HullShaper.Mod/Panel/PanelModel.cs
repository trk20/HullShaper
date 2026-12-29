using System;
using System.Collections.Generic;
using HullShaper.Core;

namespace HullShaper.Mod;

/// <summary>What the panel shows.</summary>
internal sealed record PanelModel
{
    public bool HasBody { get; init; }
    public bool IsBodyShown { get; init; }
    public bool HasSeveralBodies { get; init; }

    public PanelCommand? ActiveTool { get; init; }

    /// <summary>The tool's prompt, or a notice such as why an edit was refused.</summary>
    public string Message { get; init; } = "";

    /// <summary>Remove has been clicked once, and a second click removes the bodies.</summary>
    public bool IsRemoveArmed { get; init; }

    public SelectionBox? Box { get; init; }

    public BeamBarModel? Beams { get; init; }

    /// <summary>The buttons that work on bodies are hidden while the import bar is open.</summary>
    public ImportBarModel? Import { get; init; }

    public ProgressModel? Progress { get; init; }
}

internal sealed record BeamBarModel(BeamMaterial Material, double FillThreshold, int? ShellThickness, Axis Direction, bool CanPlace);

/// <param name="LongestLength">The longest length that the model can be filled at. Null if that isn't known.</param>
internal sealed record ImportBarModel(IReadOnlyList<string> Files, string? File, ImportOptions? Options, int? LongestLength, bool CanStart);

/// <param name="Fraction">From 0 to 1.</param>
/// <param name="Cancel">The command that cancels the work. Null if it can't be cancelled.</param>
internal sealed record ProgressModel(string Stage, double Fraction, PanelCommand? Cancel);

internal sealed record PanelActions(
    Action<PanelCommand> Run,
    Action<BeamMaterial> PickMaterial,
    Action<double> SetFillThreshold,
    Action<string> ChooseModel,
    Action<ImportOptions> SetImportOptions);
