using System;

namespace HullShaper.Core;

public readonly struct Edge : IEquatable<Edge>
{
    public Edge(int a, int b)
    {
        Low = Math.Min(a, b);
        High = Math.Max(a, b);
    }

    public int Low { get; }
    public int High { get; }

    public bool Equals(Edge other) => Low == other.Low && High == other.High;
    public override bool Equals(object? obj) => obj is Edge other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Low, High);
    public override string ToString() => $"{Low}-{High}";
}
