using System;

namespace HullShaper.Core;

public sealed record SelectionBox(ScreenPoint From, ScreenPoint To)
{
    /// <summary>Boxes dragged from right to left also select faces that they only partly cover.</summary>
    public bool Crossing => To.X < From.X;

    public bool Contains(ScreenPoint p) =>
        p.X >= Math.Min(From.X, To.X) && p.X <= Math.Max(From.X, To.X) && p.Y >= Math.Min(From.Y, To.Y) && p.Y <= Math.Max(From.Y, To.Y);
}
