using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Where the pointer took hold of a gizmo, and the part of the mesh that the gizmo edits.</summary>
internal sealed record Grab(Gizmo Gizmo, EditedPart Part, IView View, ScreenPoint Pointer)
{
    public Ray Ray => View.RayThrough(Pointer);

    public Vec3 TowardsPivot
    {
        get
        {
            Vec3 line = Gizmo.Pivot - View.CameraPosition;
            return line / line.Length;
        }
    }

    public double ReachAlong(Vec3 direction) => Part.Vertices.Max(v => (Part.Mesh.Vertices[v] - Gizmo.Pivot).Dot(direction));

    public double SizeAlong(Axis axis) => ReachAlong(Geometry3.Unit(axis)) + ReachAlong(-Geometry3.Unit(axis));

    public double LongestReach() => Axes.All.Select(Geometry3.Unit).Max(axis => Math.Max(ReachAlong(axis), ReachAlong(-axis)));
}

/// <summary>Vertices that a drag edits, and the faces that it extrudes if it does that instead of moving them.</summary>
internal sealed record EditedPart(BodyMesh Mesh, IReadOnlyList<int> Vertices, IReadOnlyList<int>? ExtrudedFaces);
