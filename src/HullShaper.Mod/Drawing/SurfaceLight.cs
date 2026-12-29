using HullShaper.Core;

namespace HullShaper.Mod;

/// <summary>Fixed light that shades the bodies and the beams, so that their slopes can be told apart.</summary>
internal static class SurfaceLight
{
    private static readonly Vec3 Direction = new Vec3(0.35, 0.85, -0.4) / new Vec3(0.35, 0.85, -0.4).Length;

    /// <summary>Brightness of a surface that faces along a unit normal, from the darkest facing away from the light to 1 facing it.</summary>
    public static float Shade(Vec3 normal, float darkest) => darkest + (1 - darkest) * (float)(0.5 + 0.5 * normal.Dot(Direction));
}
