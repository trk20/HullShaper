using System;
using System.Collections.Generic;
using System.Threading;

namespace HullShaper.Core;

/// <summary>Blocks around a model, with quarter-metre subcells where the model's triangles pass through them.</summary>
internal sealed class ModelGrid
{
    // The outside is followed this many wall blocks deep. That is enough to reach the open side of any wall, and it
    // keeps a gap in the model from hollowing out the walls all along the inside.
    private const int WallDepth = 3;
    private const int TrianglesPerReport = 4096;

    // Values in _blocks. Wall blocks hold their index in the wall lists plus 1.
    private const int Untouched = 0, IsOutside = -1;

    private readonly CellBox _box;
    private readonly int[] _blocks;
    private readonly List<int> _wallBlocks = [];
    private readonly List<ulong> _walls = [], _outside = [];

    public ModelGrid(CellBox box)
    {
        _box = box;
        _blocks = new int[box.Count];
    }

    public void AddWalls(IReadOnlyList<ModelTriangle> triangles, ModelPlacement placement, IProgress<double> progress, CancellationToken cancel)
    {
        var corner = new Vec3(_box.Min.X - 0.5, _box.Min.Y - 0.5, _box.Min.Z - 0.5);
        Vec3 InSubcells(Vec3 p) => (placement.Apply(p) - corner) * Subcells.PerSide;
        Action<int, int, int> addWall = AddWall;
        for (int i = 0; i < triangles.Count; i++)
        {
            if (i % TrianglesPerReport == 0)
            {
                cancel.ThrowIfCancellationRequested();
                progress.Report((double)i / triangles.Count);
            }
            ModelTriangle t = triangles[i];
            TriangleCells.Visit(InSubcells(t.A), InSubcells(t.B), InSubcells(t.C), addWall);
        }
    }

    private void AddWall(int x, int y, int z)
    {
        int block = _box.IndexOf(new Cell(_box.Min.X + x / Subcells.PerSide, _box.Min.Y + y / Subcells.PerSide, _box.Min.Z + z / Subcells.PerSide));
        if (_blocks[block] == Untouched)
        {
            _wallBlocks.Add(block);
            _walls.Add(0);
            _outside.Add(0);
            _blocks[block] = _walls.Count;
        }
        _walls[_blocks[block] - 1] |= Subcells.At(x % Subcells.PerSide, y % Subcells.PerSide, z % Subcells.PerSide);
    }

    public void FindOutside()
    {
        // Flood fill that marks whole runs of blocks along z at once.
        int lineLength = _box.SizeAlong(Axis.Z);
        var starts = new Stack<int>();
        starts.Push(0);
        while (starts.Count > 0)
        {
            int start = starts.Pop();
            if (_blocks[start] != Untouched) continue;
            int lineStart = start - start % lineLength, lineEnd = lineStart + lineLength;
            int first = start, last = start;
            while (first > lineStart && _blocks[first - 1] == Untouched) first--;
            while (last < lineEnd - 1 && _blocks[last + 1] == Untouched) last++;
            for (int block = first; block <= last; block++) _blocks[block] = IsOutside;
            for (int direction = 0; direction < Subcells.DirectionsAcrossZ; direction++)
            {
                if (Neighbour(first, direction) is not { } beside) continue;
                int step = beside - first;
                for (int block = first; block <= last; block++)
                    if (_blocks[block + step] == Untouched && (block == first || _blocks[block + step - 1] != Untouched)) starts.Push(block + step);
            }
        }
    }

    public void FindOutsideOfWalls()
    {
        var reached = new HashSet<int>();
        for (int wall = 0; wall < _walls.Count; wall++)
            for (int direction = 0; direction < Subcells.Directions; direction++)
                if (Neighbour(_wallBlocks[wall], direction) is { } from && _blocks[from] == IsOutside)
                    Enter(wall, Subcells.Entering(Subcells.All, direction ^ 1), reached);
        for (int depth = 0; depth < WallDepth; depth++)
        {
            var next = new HashSet<int>();
            foreach (int wall in reached)
            {
                _outside[wall] = Subcells.Spread(_outside[wall], ~_walls[wall]);
                for (int direction = 0; direction < Subcells.Directions; direction++)
                    if (Neighbour(_wallBlocks[wall], direction) is { } to && _blocks[to] > 0)
                        Enter(_blocks[to] - 1, Subcells.Entering(_outside[wall], direction), next);
            }
            reached = next;
        }
    }

    private void Enter(int wall, ulong entering, HashSet<int> reached)
    {
        ulong added = entering & ~_walls[wall] & ~_outside[wall];
        if (added == 0) return;
        _outside[wall] |= added;
        reached.Add(wall);
    }

    public double[] Fractions()
    {
        var fractions = new double[_blocks.Length];
        for (int block = 0; block < _blocks.Length; block++)
            if (_blocks[block] == Untouched) fractions[block] = 1;
        for (int wall = 0; wall < _walls.Count; wall++)
        {
            ulong outside = _outside[wall], besideOutside = 0;
            for (int direction = 0; direction < Subcells.Directions; direction++)
            {
                besideOutside |= Subcells.Stepped(outside, direction);
                if (Neighbour(_wallBlocks[wall], direction) is { } beside) besideOutside |= Subcells.Entering(OutsideOf(beside), direction ^ 1);
            }
            // A wall subcell next to the outside counts as half full, because the surface runs through it.
            fractions[_wallBlocks[wall]] = 1 - (Subcells.Size(outside) + Subcells.Size(_walls[wall] & besideOutside) / 2.0) / Subcells.Count;
        }
        return fractions;
    }

    private ulong OutsideOf(int block) => _blocks[block] switch
    {
        IsOutside => Subcells.All,
        Untouched => 0,
        var wall => _outside[wall - 1],
    };

    private int? Neighbour(int block, int direction) => _box.NextTo(block, (Axis)(direction / 2), up: direction % 2 == 0);
}
