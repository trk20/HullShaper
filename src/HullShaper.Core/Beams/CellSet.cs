using System;
using System.Collections.Generic;

namespace HullShaper.Core;

internal sealed class CellSet(CellBox box)
{
    // A flag per cell keeps large solid shapes fast.
    private readonly bool[] _has = new bool[box.Count];

    public static CellSet Where(CellBox box, Func<Cell, bool> includes)
    {
        var set = new CellSet(box);
        int index = 0;
        foreach (Cell cell in box.Cells) set._has[index++] = includes(cell);
        return set;
    }

    public bool Contains(Cell cell) => box.Contains(cell) && _has[box.IndexOf(cell)];

    public void Add(Cell cell)
    {
        if (!box.Contains(cell)) throw new ArgumentOutOfRangeException(nameof(cell));
        _has[box.IndexOf(cell)] = true;
    }

    public void Remove(Cell cell)
    {
        if (box.Contains(cell)) _has[box.IndexOf(cell)] = false;
    }

    /// <summary>The other set must have the same box.</summary>
    public CellSet Except(CellSet other)
    {
        var rest = new CellSet(box);
        for (int i = 0; i < _has.Length; i++) rest._has[i] = _has[i] && !other._has[i];
        return rest;
    }

    /// <summary>The cells whose neighbours on both sides along the axis are also in the set.</summary>
    public CellSet ShrunkAlong(Axis axis)
    {
        var shrunk = new CellSet(box);
        for (int i = 0; i < _has.Length; i++)
            shrunk._has[i] = _has[i] && box.NextTo(i, axis, up: false) is { } below && _has[below] && box.NextTo(i, axis, up: true) is { } above && _has[above];
        return shrunk;
    }

    public List<List<Cell>> ConnectedPieces()
    {
        var pieces = new List<List<Cell>>();
        bool[] left = (bool[])_has.Clone();
        for (int start = 0; start < left.Length; start++)
        {
            if (!left[start]) continue;
            left[start] = false;
            // The list is also the queue: cells after the current one still have neighbours to look at.
            var piece = new List<int> { start };
            for (int i = 0; i < piece.Count; i++)
                foreach (Axis axis in Axes.All)
                {
                    TakeNextTo(piece[i], axis, up: false);
                    TakeNextTo(piece[i], axis, up: true);
                }
            pieces.Add(piece.ConvertAll(box.CellAt));

            void TakeNextTo(int index, Axis axis, bool up)
            {
                if (box.NextTo(index, axis, up) is not { } next || !left[next]) return;
                left[next] = false;
                piece.Add(next);
            }
        }
        return pieces;
    }

    public IEnumerable<(Cell First, int Length)> RunsAlong(Axis axis)
    {
        int size = box.SizeAlong(axis), stride = box.StrideAlong(axis);
        var lineStarts = new CellBox(box.Min, box.Max.With(axis, box.Min[axis]));
        foreach (Cell line in lineStarts.Cells)
        {
            int start = box.IndexOf(line), length = 0;
            for (int i = 0; i <= size; i++)
            {
                if (i < size && _has[start + i * stride]) length++;
                else if (length > 0)
                {
                    yield return (line.Step(axis, i - length), length);
                    length = 0;
                }
            }
        }
    }
}
