using System;
using System.Collections.Generic;

namespace HullShaper.Core;

/// <summary>Triangle of vertex ids, wound the same way as <see cref="Face"/>, or of indices into a list of points.</summary>
public readonly struct Triangle(int a, int b, int c)
{
    public int A { get; } = a;
    public int B { get; } = b;
    public int C { get; } = c;

    public bool Contains(int v) => A == v || B == v || C == v;

    internal IEnumerable<Edge> Edges => [new(A, B), new(B, C), new(C, A)];

    /// <summary>The same for a triangle that two faces share, in either winding.</summary>
    internal (int, int, int) UnorderedKey()
    {
        int low = Math.Min(A, Math.Min(B, C)), high = Math.Max(A, Math.Max(B, C));
        return (low, A + B + C - low - high, high);
    }
}
