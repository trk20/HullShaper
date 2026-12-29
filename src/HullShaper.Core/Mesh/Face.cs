using System.Collections.Generic;

namespace HullShaper.Core;

/// <summary>
/// Polygon given as a loop of vertex ids, clockwise seen from outside in the game's left-handed axes. Flat faces can hold
/// sketches: loose points and lines that don't split them yet.
/// </summary>
public sealed record Face
{
    internal Face(IReadOnlyList<int> loop) => Loop = loop;

    public IReadOnlyList<int> Loop { get; internal init; }
    public Fold Fold { get; internal init; }
    public IReadOnlyList<Shape> Sketch { get; internal init; } = [];
}

/// <param name="Flipped">For quads: true to fold between the second and fourth vertices, or false between the first and third.</param>
/// <param name="Rank">For larger faces: an index into the ways that the face can fold, from least bent to most.</param>
public readonly record struct Fold(bool Flipped, int Rank);
