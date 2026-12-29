using System;
using System.Collections.Generic;
using BrilliantSkies.Core.Logger;

namespace HullShaper.Mod;

/// <param name="Fraction">From 0 to 1.</param>
internal sealed record FrameSpreadProgress(string Stage, double Fraction, bool CanCancel);

/// <summary>Queue of long work on the main thread. Each frame does a step of it, so that the game keeps running.</summary>
internal sealed class FrameSpreadWork
{
    private readonly Queue<Item> _queue = new();
    private double _fraction;

    public FrameSpreadProgress? Progress =>
        _queue.TryPeek(out Item? item) ? new FrameSpreadProgress(item.Stage, _fraction, CanCancel: item.Cancel is not null) : null;

    /// <param name="steps">Does a step each time it is moved on, and gives the fraction of the work that is done.</param>
    /// <param name="cancel">Called if the player cancels. Null if the work can't be cancelled.</param>
    public void Add(string stage, IEnumerable<double> steps, Action? cancel) => _queue.Enqueue(new Item(stage, steps.GetEnumerator(), cancel));

    public void Cancel()
    {
        if (_queue.TryPeek(out Item? item)) item.Cancel?.Invoke();
    }

    public void Update()
    {
        if (!_queue.TryPeek(out Item? item)) return;
        bool more = false;
        try { more = item.Steps.MoveNext(); }
        catch (Exception ex) { AdvLogger.LogException($"[HullShaper] {item.Stage.ToLowerInvariant()} failed", ex, LogOptions.None); }
        _fraction = more ? item.Steps.Current : 0;
        if (more) return;
        item.Steps.Dispose();
        _queue.Dequeue();
    }

    private sealed record Item(string Stage, IEnumerator<double> Steps, Action? Cancel);
}
