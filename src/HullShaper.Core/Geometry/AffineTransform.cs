using System;

namespace HullShaper.Core;

public readonly struct AffineTransform
{
    private readonly Vec3 _row0, _row1, _row2, _translation;

    private AffineTransform(Vec3 row0, Vec3 row1, Vec3 row2, Vec3 translation)
    {
        _row0 = row0;
        _row1 = row1;
        _row2 = row2;
        _translation = translation;
    }

    public static AffineTransform Identity { get; } = Translate(Vec3.Zero);

    internal double Determinant => _row0.Dot(_row1.Cross(_row2));

    public Vec3 Apply(Vec3 p) => new Vec3(_row0.Dot(p), _row1.Dot(p), _row2.Dot(p)) + _translation;

    /// <summary>Apply the second transform, then the first.</summary>
    public static AffineTransform operator *(AffineTransform a, AffineTransform b)
    {
        Vec3 Combined(Vec3 row) => b._row0 * row.X + b._row1 * row.Y + b._row2 * row.Z;
        return new(Combined(a._row0), Combined(a._row1), Combined(a._row2), a.Apply(b._translation));
    }

    public static AffineTransform Translate(Vec3 offset) => new(new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, 1), offset);

    internal static AffineTransform FromRows(Vec3 row0, Vec3 row1, Vec3 row2, Vec3 translation) => new(row0, row1, row2, translation);

    public static AffineTransform Scale(Vec3 pivot, Vec3 factors) => AboutPivot(pivot, new Vec3(factors.X, 0, 0), new Vec3(0, factors.Y, 0), new Vec3(0, 0, factors.Z));

    /// <summary>Positive angles follow the left-hand rule, as in Unity.</summary>
    public static AffineTransform Rotate(Vec3 pivot, Vec3 axis, double radians)
    {
        Vec3 u = axis / axis.Length;
        double c = Math.Cos(radians), s = Math.Sin(radians), t = 1 - c;
        return AboutPivot(
            pivot,
            new Vec3(t * u.X * u.X + c, t * u.X * u.Y - s * u.Z, t * u.X * u.Z + s * u.Y),
            new Vec3(t * u.X * u.Y + s * u.Z, t * u.Y * u.Y + c, t * u.Y * u.Z - s * u.X),
            new Vec3(t * u.X * u.Z - s * u.Y, t * u.Y * u.Z + s * u.X, t * u.Z * u.Z + c));
    }

    private static AffineTransform AboutPivot(Vec3 pivot, Vec3 row0, Vec3 row1, Vec3 row2)
    {
        var linear = new AffineTransform(row0, row1, row2, Vec3.Zero);
        return new AffineTransform(row0, row1, row2, pivot - linear.Apply(pivot));
    }
}
