using HullShaper.Core;
using UnityEngine;

namespace HullShaper.Mod;

/// <summary>
/// A beam layout and the shaded surface that <see cref="BeamRenderer"/> draws for it. It holds no Unity objects, so it
/// can be made on any thread.
/// </summary>
internal sealed class BeamMesh
{
    private const float Opacity = 0.4f, DarkestShade = 0.45f, AlternateShade = 0.8f;

    private BeamMesh(BeamLayout layout, MeshBuffer surface)
    {
        Layout = layout;
        Surface = surface;
    }

    public BeamLayout Layout { get; }

    /// <summary>The surface in shades of grey, for the material's colour to tint.</summary>
    public MeshBuffer Surface { get; }

    public static BeamMesh Of(BeamLayout layout)
    {
        var surface = new MeshBuffer();
        foreach (BeamSide side in BeamSurface.Of(layout)) AddSide(surface, side);
        return new BeamMesh(layout, surface);
    }

    private static void AddSide(MeshBuffer surface, BeamSide side)
    {
        var (first, second) = side.Axis.Others();
        Vec3 normal = Vec3.Zero.With(side.Axis, side.Side), u = Vec3.Zero.With(first, 0.5), v = Vec3.Zero.With(second, 0.5);
        Vec3 middle = new Vec3(side.Cell.X, side.Cell.Y, side.Cell.Z) + normal * 0.5;
        float shade = SurfaceLight.Shade(normal, DarkestShade) * (side.LightShade ? 1 : AlternateShade);
        surface.AddQuad(middle - u - v, middle + u - v, middle + u + v, middle - u + v, new Color(shade, shade, shade, Opacity));
    }
}
