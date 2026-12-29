using System;
using System.Collections.Generic;

namespace HullShaper.Core;

/// <summary>Box of cells between two corner cells, including both.</summary>
public readonly struct CellBox
{
    private readonly int _sizeX, _sizeY, _sizeZ;

    public CellBox(Cell min, Cell max)
    {
        Min = min;
        Max = max;
        _sizeX = Math.Max(0, max.X - min.X + 1);
        _sizeY = Math.Max(0, max.Y - min.Y + 1);
        _sizeZ = Math.Max(0, max.Z - min.Z + 1);
    }

    public static CellBox Empty { get; } = new(new Cell(0, 0, 0), new Cell(-1, -1, -1));

    public Cell Min { get; }
    public Cell Max { get; }
    public int Count => _sizeX * _sizeY * _sizeZ;

    // In the order of their indexes.
    public IEnumerable<Cell> Cells
    {
        get
        {
            for (int x = Min.X; x <= Max.X; x++)
                for (int y = Min.Y; y <= Max.Y; y++)
                    for (int z = Min.Z; z <= Max.Z; z++) yield return new Cell(x, y, z);
        }
    }

    public int SizeAlong(Axis axis) => axis switch { Axis.X => _sizeX, Axis.Y => _sizeY, _ => _sizeZ };

    public bool Contains(Cell c) => c.X >= Min.X && c.X <= Max.X && c.Y >= Min.Y && c.Y <= Max.Y && c.Z >= Min.Z && c.Z <= Max.Z;

    public int IndexOf(Cell c) => ((c.X - Min.X) * _sizeY + (c.Y - Min.Y)) * _sizeZ + (c.Z - Min.Z);

    public Cell CellAt(int index) => new(Min.X + index / (_sizeY * _sizeZ), Min.Y + index / _sizeZ % _sizeY, Min.Z + index % _sizeZ);

    public int StrideAlong(Axis axis) => axis switch { Axis.X => _sizeY * _sizeZ, Axis.Y => _sizeZ, _ => 1 };

    public int? NextTo(int index, Axis axis, bool up)
    {
        int stride = StrideAlong(axis), size = SizeAlong(axis), along = index / stride % size;
        if (up) return along < size - 1 ? index + stride : null;
        return along > 0 ? index - stride : null;
    }
}
