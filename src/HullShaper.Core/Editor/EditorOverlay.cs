using System.Collections.Generic;

namespace HullShaper.Core;

public enum OverlayRole
{
    Selected,
    MirrorImage,
    Hover,
    DrawTarget,
    DrawShape,
    DrawInvalid,
    AxisX,
    AxisY,
    AxisZ,
    Pivot,
    HandleHover,
    Dimension,
}

public enum PointStyle
{
    Round,
    Square,
}

public readonly record struct OverlayLine(Vec3 A, Vec3 B, OverlayRole Role, double WidthPixels);

public readonly record struct OverlayPoint(Vec3 At, OverlayRole Role, double SizePixels, PointStyle Style = PointStyle.Round);

/// <summary>See-through unless solid, as gizmo arrowheads are.</summary>
public readonly record struct OverlayTriangle(Vec3 A, Vec3 B, Vec3 C, OverlayRole Role, bool Solid = false);

/// <param name="Amount">Set if a number can be typed for what the text shows.</param>
public readonly record struct OverlayLabel(Vec3 At, string Text, Amount? Amount = null);

/// <summary>Amounts of an edit in progress, shown side by side.</summary>
/// <param name="Beside">Null puts the row beside the pointer.</param>
public sealed record AmountRow(IReadOnlyList<Amount> Amounts, Vec3? Beside);

/// <summary>Everything to draw over the bodies, in construct space.</summary>
public sealed class EditorOverlay
{
    public List<OverlayLine> Lines { get; } = [];
    public List<OverlayPoint> Points { get; } = [];
    public List<OverlayTriangle> Triangles { get; } = [];
    public List<OverlayLabel> Labels { get; } = [];
    public AmountRow? Amounts { get; set; }

    internal void AddFace(MeshState state, int face, OverlayRole role)
    {
        IReadOnlyDictionary<int, Vec3> vertices = state.Mesh.Vertices;
        foreach (Triangle t in state.Triangulation.Faces[face].Triangles)
            Triangles.Add(new(vertices[t.A], vertices[t.B], vertices[t.C], role));
    }
}
