using System;

namespace HullShaper.Core;

/// <summary>Selected part of a text, from where selecting started to the caret. Empty when there is only a caret.</summary>
public readonly record struct TextSelection(int Anchor, int Caret)
{
    public int Start => Math.Min(Anchor, Caret);
    public int End => Math.Max(Anchor, Caret);
    public bool IsEmpty => Anchor == Caret;
}
