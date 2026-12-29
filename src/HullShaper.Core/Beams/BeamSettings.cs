namespace HullShaper.Core;

/// <param name="FillThreshold">The fraction of a cell, from 0 to 1, that the shape must fill for the cell to take a block.</param>
/// <param name="ShellThickness">Thickness in blocks. Null fills the shape solid.</param>
public sealed record BeamSettings(double FillThreshold, int? ShellThickness, Axis Direction);
