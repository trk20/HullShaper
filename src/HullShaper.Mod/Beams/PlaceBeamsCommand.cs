using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BrilliantSkies.Core.Types;
using BrilliantSkies.Ftd.Avatar.Build;
using BrilliantSkies.Ftd.Avatar.Build.UndoRedo;
using BrilliantSkies.Modding.Types;
using HullShaper.Core;
using UnityEngine;

namespace HullShaper.Mod;

/// <param name="Description">What was placed, such as "metal beams".</param>
/// <param name="Blocked">Beams that were left out because something had taken their space.</param>
/// <param name="IsRepeat">Set if the same beams have been placed to the end before, so this is a redo.</param>
internal sealed record PlacingResult(int Placed, int Wanted, int Blocked, string Description, bool RanOut, bool IsRepeat)
{
    public bool IsComplete => Placed == Wanted;
}

/// <summary>
/// Step in a construct's undo list that places beams. Placing and undoing are spread over frames, and undoing while the
/// beams are still being placed stops there and takes off the ones placed so far.
/// </summary>
internal sealed class PlaceBeamsCommand : Command, ICauseOfDisconnection
{
    private static readonly TimeSpan StepTime = TimeSpan.FromMilliseconds(100);
    // The game goes through all of the construct's blocks each time, so smaller steps would take longer overall.
    private const int RemovedPerStep = 6000;

    private readonly MainConstruct _main;
    private readonly BeamLayout _layout;
    private readonly IReadOnlyList<ItemDefinition> _items;
    private readonly Quaternion _along;
    private readonly string _description;
    private readonly FrameSpreadWork _work;
    private readonly Action<PlacingResult> _finished;
    private readonly List<Vector3i> _placed = [];
    private bool _undone, _finishedBefore;

    /// <param name="items">The block or beam for each length, starting at 1 m.</param>
    /// <param name="along">Rotation that turns a beam to run along the layout's direction.</param>
    /// <param name="description">What is placed, such as "metal beams".</param>
    /// <param name="finished">Called when placing ends, unless it is cancelled or undone first.</param>
    public PlaceBeamsCommand(MainConstruct main, BeamLayout layout, IReadOnlyList<ItemDefinition> items, Quaternion along, string description,
        FrameSpreadWork work, Action<PlacingResult> finished)
    {
        construct = new SafeConstruct(main);
        _main = main;
        _layout = layout;
        _items = items;
        _along = along;
        _description = description;
        _work = work;
        _finished = finished;
    }

    public override string Name => "Place beams";

    public override void Execute()
    {
        _undone = false;
        _work.Add($"Placing {_description}", Placing(), cancel: CancelPlacing);
        base.Execute();
    }

    public override void Undo()
    {
        _undone = true;
        _work.Add($"Removing {_description}", Removing(), cancel: null);
        base.Undo();
    }

    public override string GetDescription() => $"Place {_layout.Beams.Count:#,0} {_description}";

    protected override void ApplyClient() { }

    protected override void ApplyHost() => Container.ExecuteAndRegister(this);

    private void CancelPlacing()
    {
        if (_undone) return;
        if (Container.GetCurrentCommand() == this) _main.undoRedo.Undo();
        else Undo();
    }

    private IEnumerable<double> Placing()
    {
        if (_main.Destroyed) yield break;
        using var blocks = new BulkBlocks(_main);
        int blocked = 0;
        bool ranOut = false;
        var step = Stopwatch.StartNew();
        for (int i = 0; i < _layout.Beams.Count && !ranOut && !_undone; i++)
        {
            PlaceResult placed = Place(blocks, _layout.Beams[i]);
            if (placed == PlaceResult.Blocked) blocked++;
            ranOut = placed == PlaceResult.Unaffordable;
            if (step.Elapsed < StepTime) continue;
            yield return (double)i / _layout.Beams.Count;
            if (_main.Destroyed) yield break;
            step.Restart();
        }
        blocks.Finish();
        if (_undone) yield break;
        var result = new PlacingResult(_placed.Count, _layout.Beams.Count, blocked, _description, ranOut, IsRepeat: _finishedBefore);
        _finishedBefore = true;
        _finished(result);
    }

    private enum PlaceResult
    {
        Placed,
        Blocked,
        Unaffordable,
    }

    private PlaceResult Place(BulkBlocks blocks, Beam beam)
    {
        ItemDefinition item = _items[beam.Length - 1];
        var at = new Vector3i(beam.Start.X, beam.Start.Y, beam.Start.Z);
        if (!BuildChecks.LongBlockInterferenceChecker(_main, at, _along, item, checkStructuresForHeight: true)) return PlaceResult.Blocked;
        mBuild.Instance.SetTeam(_main.GetTeam(), _main.AllBasicsRestricted.LocalToGlobal(at));
        if (!mBuild.Instance.CheckResourceCost(item)) return PlaceResult.Unaffordable;
        mBuild.Instance.ChargeResourceCost(item);
        blocks.Add(item, at, _along, colour: 0);
        _placed.Add(at);
        return PlaceResult.Placed;
    }

    private IEnumerable<double> Removing()
    {
        if (_main.Destroyed) yield break;
        using var blocks = new BulkBlocks(_main);
        float refund = 0;
        for (int from = 0; from < _placed.Count; from += RemovedPerStep)
        {
            IList<Block> removable = RemovableBlocks(_placed.Skip(from).Take(RemovedPerStep));
            refund += removable.Where(b => b.IsAlive).Sum(b => b.GetBlockMaterialCost(ContentsCostType.Redistribute));
            blocks.Remove(removable);
            yield return Math.Min(1, (double)(from + RemovedPerStep) / _placed.Count);
            if (_main.Destroyed) yield break;
        }
        _placed.Clear();
        blocks.Finish();
        if (refund <= 0) yield break;
        mBuild.Instance.SetTeam(_main.GetTeam(), _main.SafePosition);
        mBuild.Instance.RefundResourceCost(refund);
    }

    private IList<Block> RemovableBlocks(IEnumerable<Vector3i> positions)
    {
        var blocks = new List<Block>();
        foreach (Vector3i at in positions)
            if (_main.AllBasicsRestricted.GetBlockViaLocalPosition(at) is { } block && block.CanIRemoveBlock()) blocks.Add(block);
        return blocks;
    }
}
