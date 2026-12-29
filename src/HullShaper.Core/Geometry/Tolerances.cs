namespace HullShaper.Core;

/// <summary>How far apart things can be and still count as the same. Lengths are in metres.</summary>
internal static class Tolerances
{
    /// <summary>Between two vertices or points in space.</summary>
    public const double SamePoint = 1e-6;

    /// <summary>Between two points on a face, and between a point on the face and an edge that it lies on.</summary>
    public const double OnFace = 1e-5;

    /// <summary>Between a point and the plane of a flat face.</summary>
    public const double OnPlane = 1e-5;

    /// <summary>Between a vertex of a face and the face's plane, if the face is to count as flat.</summary>
    public const double Flat = 1e-4;

    /// <summary>Between 1 and the cosine of the angle between two directions.</summary>
    public const double SameDirection = 1e-6;

    /// <summary>Between 1 and the cosine of the angle that a face folds by, if it is to count as unfolded.</summary>
    public const double Unfolded = 1e-7;

    /// <summary>Area of the smallest face, in square metres.</summary>
    public const double SmallestArea = 1e-9;

    /// <summary>Error that rounding leaves in fractions, angles and sines.</summary>
    public const double Rounding = 1e-9;

    /// <summary>Error that rounding leaves in a product that should be zero.</summary>
    public const double ZeroProduct = 1e-12;
}
