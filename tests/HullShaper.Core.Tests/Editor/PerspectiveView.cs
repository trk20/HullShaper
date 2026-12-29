namespace HullShaper.Core.Tests;

/// <summary>Camera at an eye point looking at a target, with +y up, a 60° vertical field of view and a 1000 × 800 screen whose y runs up.</summary>
internal sealed class PerspectiveView : IView
{
    private static readonly double TanHalf = Math.Tan(Math.PI / 6);
    private readonly Vec3 _forward, _right, _up;

    public PerspectiveView(Vec3 eye, Vec3 target)
    {
        CameraPosition = eye;
        _forward = Unit(target - eye);
        _right = Unit(new Vec3(0, 1, 0).Cross(_forward));
        _up = _forward.Cross(_right);
    }

    public Vec3 CameraPosition { get; }
    public double ScreenWidth => 1000;
    public double ScreenHeight => 800;

    public ScreenPoint? ToScreen(Vec3 p)
    {
        Vec3 d = p - CameraPosition;
        double depth = d.Dot(_forward);
        if (depth <= 0) return null;
        double scale = ScreenHeight / 2 / (depth * TanHalf);
        return new ScreenPoint(ScreenWidth / 2 + d.Dot(_right) * scale, ScreenHeight / 2 + d.Dot(_up) * scale);
    }

    public Ray RayThrough(ScreenPoint s)
    {
        double x = (s.X - ScreenWidth / 2) / (ScreenHeight / 2) * TanHalf, y = (s.Y - ScreenHeight / 2) / (ScreenHeight / 2) * TanHalf;
        return new Ray(CameraPosition, Unit(_forward + _right * x + _up * y));
    }

    public double PixelSize(Vec3 p) => (p - CameraPosition).Dot(_forward) * TanHalf * 2 / ScreenHeight;

    private static Vec3 Unit(Vec3 v) => v / v.Length;
}
