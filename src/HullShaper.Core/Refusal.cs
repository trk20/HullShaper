namespace HullShaper.Core;

/// <summary>Reason that something can't be done, written for the player.</summary>
public sealed record Refusal(string Reason)
{
    internal static readonly Refusal
        NothingSelected = new("Nothing selected"),
        FoldsCantBeDeleted = new("Fold lines can't be deleted"),
        NothingToExtrude = new("Select a face to extrude"),
        NoFoldLine = new("Select a fold line"),
        NoBentFace = new("Select a bent face or fold line"),
        NoOtherFold = new("No other way to fold this face"),
        NoSuchFace = new("No such face"),
        OffFlatArea = new("Must stay on one flat area"),
        TooSmall = new("Too small"),
        NotLoose = new("Only points and lines can be left loose"),
        NotFlat = new("Needs a flat face"),
        NeedsCorners = new("Bent face: pick two corners"),
        NotPositive = new("Must be more than 0"),
        AlreadyDrawn = new("Already drawn"),
        AlreadyVertex = new("Already a vertex"),
        AlreadyEdge = new("Already an edge"),
        CantSplitFace = new("Can't split the face around this"),
        CantSplitAlongMirror = new("Can't split this face along the mirror plane"),
        ShapeNotSymmetric = new("Must be symmetric across the mirror plane"),
        CrossesMirror = new("That would cross the mirror plane"),
        BreaksSymmetry = new("That would break the mirror symmetry"),
        CollapsesBody = new("That would collapse the body"),
        CollapsesFace = new("That would collapse a face"),
        OpensBody = new("That would open the body"),
        FoldsFaceBack = new("That would fold a face back onto its neighbour"),
        LeavesNoThickness = new("That would leave zero thickness"),
        TurnsInsideOut = new("That would turn the body inside out"),
        PassesThroughBody = new("That would take the body through itself"),
        LeavesFaceTouchingItself = new("That would leave a face touching itself"),
        LeavesHoleInFace = new("That would leave a face with a hole"),
        CantFillHole = new("Can't fill the hole that would leave");

    public override string ToString() => Reason;
}
