using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Plane of a face and its projection to 2D. The projection drops the axis that the normal points along most, and
/// orders the other two so that the face's own winding has a positive area.
/// </summary>
internal readonly struct FacePlane
{
    private FacePlane(Vec3 normal, Vec3 centroid, Axis dominant, Axis horizontal, Axis vertical, bool isFlat, double area)
    {
        Normal = normal;
        Centroid = centroid;
        DominantAxis = dominant;
        HorizontalAxis = horizontal;
        VerticalAxis = vertical;
        IsFlat = isFlat;
        Area = area;
    }

    public Vec3 Normal { get; }
    public Vec3 Centroid { get; }

    public Axis DominantAxis { get; }

    public Axis HorizontalAxis { get; }

    public Axis VerticalAxis { get; }

    public bool IsFlat { get; }
    public double Area { get; }

    public static FacePlane Of(IMesh mesh, int face) => Of(mesh, mesh.Faces[face].Loop);

    public static FacePlane Of(IMesh mesh, IReadOnlyList<int> loop)
    {
        Vec3 newell = NewellNormal(mesh, loop);
        double length = newell.Length;
        Vec3 normal = newell / (length == 0 ? 1 : length);
        Vec3 centroid = Vec3.Zero;
        foreach (int v in loop) centroid += mesh.Vertices[v] / loop.Count;
        Axis dominant = Axis.X;
        foreach (Axis axis in Axes.All)
            if (Math.Abs(normal[axis]) > Math.Abs(normal[dominant])) dominant = axis;
        var (horizontal, vertical) = dominant.Others();
        if (normal[dominant] < 0) (horizontal, vertical) = (vertical, horizontal);
        bool isFlat = loop.All(v => Math.Abs((mesh.Vertices[v] - centroid).Dot(normal)) < Tolerances.Flat);
        return new FacePlane(normal, centroid, dominant, horizontal, vertical, isFlat, length / 2);
    }

    /// <summary>Normal by Newell's method, not normalised. Its length is twice the loop's area.</summary>
    public static Vec3 NewellNormal(IMesh mesh, IReadOnlyList<int> loop)
    {
        double x = 0, y = 0, z = 0;
        for (int i = 0; i < loop.Count; i++)
        {
            Vec3 a = mesh.Vertices[loop[i]], b = mesh.Vertices[loop[(i + 1) % loop.Count]];
            x += (a.Y - b.Y) * (a.Z + b.Z);
            y += (a.Z - b.Z) * (a.X + b.X);
            z += (a.X - b.X) * (a.Y + b.Y);
        }
        return new Vec3(x, y, z);
    }

    public double SignedDistance(Vec3 p) => Normal.Dot(p - Centroid);

    public bool Contains(Vec3 p) => Math.Abs(SignedDistance(p)) < Tolerances.OnPlane;

    public Vec2 Project(Vec3 p) => new(p[HorizontalAxis], p[VerticalAxis]);

    public Vec2 Project(IMesh mesh, int vertex) => Project(mesh.Vertices[vertex]);

    public List<Vec2> Outline(IMesh mesh, int face) => Outline(mesh, mesh.Faces[face].Loop);

    public List<Vec2> Outline(IMesh mesh, IReadOnlyList<int> loop)
    {
        var outline = new List<Vec2>(loop.Count);
        foreach (int v in loop) outline.Add(Project(mesh, v));
        return outline;
    }

    /// <summary>Point on the plane that projects to <paramref name="q"/>.</summary>
    public Vec3 Lift(Vec2 q)
    {
        double height = Centroid[DominantAxis]
            - (Normal[HorizontalAxis] * (q.X - Centroid[HorizontalAxis]) + Normal[VerticalAxis] * (q.Y - Centroid[VerticalAxis])) / Normal[DominantAxis];
        return Vec3.Zero.With(HorizontalAxis, q.X).With(VerticalAxis, q.Y).With(DominantAxis, height);
    }

    public bool SamePlaneAs(FacePlane other) => IsFlat && other.IsFlat && Facing(other) == 1 && Contains(other.Centroid);

    /// <summary>1 if the faces face the same way, -1 if they face opposite ways, or 0 if they aren't parallel.</summary>
    public int Facing(FacePlane other) =>
        Normal.Dot(other.Normal) is var cosine && Math.Abs(cosine) > 1 - Tolerances.SameDirection ? Math.Sign(cosine) : 0;
}
