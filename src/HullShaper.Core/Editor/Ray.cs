namespace HullShaper.Core;

/// <summary>Half-line from an origin along a unit direction.</summary>
public readonly struct Ray(Vec3 origin, Vec3 direction)
{
    public Vec3 Origin { get; } = origin;
    public Vec3 Direction { get; } = direction;

    public Vec3 At(double distance) => Origin + Direction * distance;
}
