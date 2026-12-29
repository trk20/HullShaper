namespace HullShaper.Core;

/// <summary>
/// Sets of a block's 64 subcells, 4 along each side, as the bits of a ulong. A step along an axis is a shift of the whole
/// set.
/// </summary>
internal static class Subcells
{
    public const int PerSide = 4;
    public const int Count = PerSide * PerSide * PerSide;
    public const ulong All = ulong.MaxValue;

    /// <summary>The directions are +x, -x, +y, -y, +z and -z, so <c>direction ^ 1</c> is the opposite one.</summary>
    public const int Directions = 6;

    /// <summary>The first directions, which are the ones that aren't along z.</summary>
    public const int DirectionsAcrossZ = 4;

    private const ulong LowY = 0x000F_000F_000F_000F, HighY = 0xF000_F000_F000_F000;
    private const ulong LowZ = 0x1111_1111_1111_1111, HighZ = 0x8888_8888_8888_8888;

    public static ulong At(int x, int y, int z) => 1UL << (16 * x + 4 * y + z);

    public static ulong Stepped(ulong set, int direction) => direction switch
    {
        0 => set << 16,
        1 => set >> 16,
        2 => (set & ~HighY) << 4,
        3 => (set & ~LowY) >> 4,
        4 => (set & ~HighZ) << 1,
        _ => (set & ~LowZ) >> 1,
    };

    /// <summary>The part of the set that leaves the block when moved a subcell in a direction, as subcells of the block it enters.</summary>
    public static ulong Entering(ulong set, int direction) => direction switch
    {
        0 => set >> 48,
        1 => set << 48,
        2 => (set & HighY) >> 12,
        3 => (set & LowY) << 12,
        4 => (set & HighZ) >> 3,
        _ => (set & LowZ) << 3,
    };

    public static ulong Spread(ulong set, ulong open)
    {
        while (true)
        {
            ulong next = set;
            for (int direction = 0; direction < Directions; direction++) next |= Stepped(next, direction) & open;
            if (next == set) return set;
            set = next;
        }
    }

    public static int Size(ulong set)
    {
        // netstandard2.1 has no BitOperations.PopCount.
        set -= set >> 1 & 0x5555_5555_5555_5555;
        set = (set & 0x3333_3333_3333_3333) + (set >> 2 & 0x3333_3333_3333_3333);
        return (int)((set + (set >> 4) & 0x0F0F_0F0F_0F0F_0F0F) * 0x0101_0101_0101_0101 >> 56);
    }
}
