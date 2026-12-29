using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using BrilliantSkies.Core.Logger;
using HullShaper.Core;

namespace HullShaper.Mod;

/// <summary>
/// Imports a model file as beams, on a worker thread so that the game keeps running. Changing an option cancels work that
/// it makes out of date, and only the steps that depend on it are done again. The last beams stay as the preview until
/// the new ones are ready.
/// </summary>
internal sealed class ModelImporter : IDisposable
{
    private const double StartingLength = 100;
    // Shorter work ends before the player could read what it is.
    private static readonly TimeSpan ProgressDelay = TimeSpan.FromSeconds(0.25);

    private bool _started;
    private Job? _job;
    private Imported? _imported;
    private Request? _finished;

    public IReadOnlyList<string> Files { get; private set; } = [];

    public string? File { get; private set; }

    public ImportOptions? Options { get; private set; }

    /// <summary>The longest length that the model can be filled at.</summary>
    public int? LongestLength { get; private set; }

    /// <summary>Can be out of date while <see cref="IsBusy"/>.</summary>
    public BeamMesh? Beams => _imported?.Beams;

    public string Status { get; private set; } = "";

    public bool CanStart => File is not null && !_started;
    public bool IsBusy => _job is not null || (_started && (_finished is null || _finished.Options != Options));

    /// <summary>Null until the work has gone on long enough to show it.</summary>
    public WorkProgress? Progress => _started && _job is { } job && job.Clock.Elapsed > ProgressDelay ? job.Progress : null;

    public void Open()
    {
        Files = ModelFolder.CreateAndList();
        Choose(null);
    }

    public void Close()
    {
        Choose(null);
        Files = [];
    }

    /// <summary>Doesn't import the file yet. Drops the import of any other file.</summary>
    public void Choose(string? file)
    {
        if (file is not null && file == File) return;
        File = file;
        Status = file is null && Files.Count == 0 ? "Add .obj, .stl, .gltf or .glb files to the models folder" : "";
        Stop();
    }

    public void Start()
    {
        if (!CanStart) return;
        _started = true;
        Status = "";
    }

    public void Stop()
    {
        _job?.Cancel.Cancel();
        _started = false;
        _imported = null;
        _finished = null;
        Options = null;
        LongestLength = null;
    }

    /// <summary>Lengths that are too long for the model to be filled are shortened to the longest that isn't.</summary>
    public void SetOptions(ImportOptions options)
    {
        if (_imported is not { } imported) return;
        LongestLength = ModelFill.LongestLength(imported.Model, options, imported.Mirror);
        Options = LongestLength < options.Length ? options with { Length = LongestLength.Value } : options;
    }

    public void Update(MainConstruct construct, Symmetry mirror, BeamSettings settings)
    {
        if (_job is { Work.IsCompleted: true } done)
        {
            _job = null;
            if (!done.Cancel.IsCancellationRequested) Finish(done);
        }
        if (!_started || File is not { } file) return;

        var request = new Request(file, Options, mirror, settings, construct.UniqueId, construct.DesignChangeCounter);
        if (_job is { } job)
        {
            if (job.Request != request) job.Cancel.Cancel();
        }
        else if (request != _finished) _job = Job.Start(request, _imported, OccupiedCells.Of(construct));
    }

    private void Finish(Job job)
    {
        if (job.Work.Exception is { } failure)
        {
            Exception cause = failure.InnerException ?? failure;
            AdvLogger.LogException($"[HullShaper] importing {job.Request.File} failed", cause, LogOptions.None);
            Stop();
            Status = "Import failed: " + cause.Message;
            return;
        }
        Outcome<Imported> result = job.Work.Result;
        if (result.IsRefused)
        {
            Stop();
            Status = result.Refusal.Reason;
            return;
        }
        Imported imported = result.Value;
        _imported = imported;
        // The first import of a file chooses its options, which the player then changes.
        Options ??= imported.Options;
        LongestLength = ModelFill.LongestLength(imported.Model, Options, imported.Mirror);
        _finished = job.Request with { Options = imported.Options };
        Status = imported.Refusal?.Reason
            ?? (imported.Beams is { Layout.Beams.Count: 0 } ? "No blocks to place" : "");
    }

    public void Dispose() => _job?.Cancel.Cancel();

    /// <summary>Everything that the beams depend on.</summary>
    private sealed record Request(string File, ImportOptions? Options, Symmetry Mirror, BeamSettings Settings, int Construct, ulong DesignVersion);

    /// <param name="Fill">How much of each block the model fills. Null if the options don't allow it.</param>
    private sealed record Imported(string File, Model Model, ImportOptions Options, Symmetry Mirror, CellFill? Fill, BeamMesh? Beams, Refusal? Refusal);

    private sealed record Job(Request Request, Task<Outcome<Imported>> Work, WorkProgress Progress, CancellationTokenSource Cancel, Stopwatch Clock)
    {
        /// <param name="previous">The last import, whose steps are reused where the request leaves them as they were.</param>
        public static Job Start(Request request, Imported? previous, HashSet<Cell> occupied)
        {
            var progress = new WorkProgress();
            var cancel = new CancellationTokenSource();
            return new Job(request, Task.Run(() => Import(request, previous, occupied, progress, cancel.Token), cancel.Token), progress, cancel, Stopwatch.StartNew());
        }

        private static Outcome<Imported> Import(Request request, Imported? previous, HashSet<Cell> occupied, WorkProgress progress, CancellationToken cancel)
        {
            Outcome<Model> read = previous is not null && previous.File == request.File
                ? previous.Model
                : ModelFolder.Read(request.File, progress.Begin($"Reading {request.File}"), cancel);
            if (read.IsRefused) return read.Refusal;
            Model model = read.Value;

            ImportOptions options = request.Options ?? ImportOptions.Likely(model, request.File, StartingLength);
            Outcome<CellFill> filled = previous is { Fill: { } same } && previous.Model == model && previous.Options == options && previous.Mirror.Equals(request.Mirror)
                ? same
                : ModelFill.Of(model, options, request.Mirror, progress.Begin("Working out the blocks"), cancel);
            if (filled.IsRefused) return new Imported(request.File, model, options, request.Mirror, null, null, filled.Refusal);

            progress.Begin("Laying out beams");
            BeamLayout layout = BeamLayout.Of(filled.Value, request.Settings, occupied);
            cancel.ThrowIfCancellationRequested();
            return new Imported(request.File, model, options, request.Mirror, filled.Value, BeamMesh.Of(layout), null);
        }
    }
}
