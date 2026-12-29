using System.Collections.Generic;

namespace HullShaper.Core;

/// <summary>Vertices and faces are in id order, so that edits give the same result every time.</summary>
internal interface IMesh
{
    Symmetry Symmetry { get; }
    IReadOnlyDictionary<int, Vec3> Vertices { get; }
    IReadOnlyDictionary<int, Face> Faces { get; }
}
