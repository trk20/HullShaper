using System;
using System.Linq;
using HullShaper.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace HullShaper.Mod;

/// <summary>
/// Draws an editor overlay on top of everything: lines become camera-facing strips and points become camera-facing
/// discs or squares, sized in pixels. The mesh is rebuilt every frame because the sizes follow the camera.
/// </summary>
internal sealed class OverlayRenderer : IDisposable
{
    private const double DimensionOutline = 2.5;

    // Dimension lines run outside the bodies, where the sky or the glare on the sea can be as pale as they are.
    private static readonly Color DimensionOutlineColour = new(0.08f, 0.09f, 0.11f, 0.75f);

    private readonly Mesh _mesh = new() { name = "Body overlay", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
    private readonly MeshBuffer _buffer = new();
    private readonly Material _material = VertexColourMaterial.Create(DrawOrder.Overlay, Color.white, CompareFunction.Always);

    public void Draw(EditorOverlay overlay, UnityView view)
    {
        _buffer.Clear();
        foreach (OverlayTriangle t in overlay.Triangles) _buffer.AddTriangle(t.A, t.B, t.C, Colour(t.Role, filled: !t.Solid));
        foreach (OverlayLine line in overlay.Lines.Where(l => l.Role == OverlayRole.Dimension))
            _buffer.AddLine(view, line.A, line.B, line.WidthPixels + DimensionOutline, DimensionOutlineColour);
        foreach (OverlayLine line in overlay.Lines) _buffer.AddLine(view, line.A, line.B, line.WidthPixels, Colour(line.Role, filled: false));
        foreach (OverlayPoint point in overlay.Points)
        {
            Color colour = Colour(point.Role, filled: false);
            if (point.Style == PointStyle.Square) _buffer.AddSquare(view, point.At, point.SizePixels, colour);
            else _buffer.AddDisc(view, point.At, point.SizePixels, colour);
        }
        if (_buffer.IsEmpty) return;
        _buffer.WriteTo(_mesh);
        Graphics.DrawMesh(_mesh, view.ConstructToWorld, _material, 0);
    }

    public static Color ColourOf(Axis axis) => axis switch
    {
        Axis.X => new Color(0.92f, 0.25f, 0.25f),
        Axis.Y => new Color(0.30f, 0.82f, 0.30f),
        _ => new Color(0.30f, 0.50f, 1.00f),
    };

    /// <summary>Filled areas are fainter than lines, points and solid triangles, so the bodies show through them.</summary>
    private static Color Colour(OverlayRole role, bool filled)
    {
        Color c = role switch
        {
            OverlayRole.Selected => new Color(0.20f, 0.55f, 1.00f),
            OverlayRole.MirrorImage => new Color(0.60f, 0.75f, 0.95f),
            OverlayRole.Hover => new Color(0.45f, 0.85f, 1.00f),
            OverlayRole.DrawTarget or OverlayRole.DrawShape => new Color(0.95f, 0.55f, 0.00f),
            OverlayRole.DrawInvalid => new Color(0.90f, 0.28f, 0.30f),
            OverlayRole.AxisX => ColourOf(Axis.X),
            OverlayRole.AxisY => ColourOf(Axis.Y),
            OverlayRole.AxisZ => ColourOf(Axis.Z),
            OverlayRole.Pivot or OverlayRole.Dimension => new Color(0.95f, 0.95f, 0.95f),
            _ => new Color(1.00f, 0.78f, 0.10f),
        };
        c.a = !filled ? 1f : role switch
        {
            OverlayRole.DrawTarget or OverlayRole.DrawInvalid => 0.15f,
            OverlayRole.MirrorImage => 0.3f,
            OverlayRole.AxisX or OverlayRole.AxisY or OverlayRole.AxisZ or OverlayRole.HandleHover => 0.6f,
            _ => 0.4f,
        };
        return c;
    }

    public void Dispose()
    {
        UnityEngine.Object.Destroy(_mesh);
        UnityEngine.Object.Destroy(_material);
    }
}
