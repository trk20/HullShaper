using System;
using System.Collections.Generic;
using HullShaper.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace HullShaper.Mod;

/// <summary>Coloured triangles in construct space, built up and then written to a Unity mesh. Lines become camera-facing strips sized in pixels.</summary>
internal sealed class MeshBuffer
{
    private readonly List<Vector3> _positions = [];
    private readonly List<Color> _colours = [];
    private readonly List<int> _triangles = [];

    public bool IsEmpty => _triangles.Count == 0;

    public void Clear()
    {
        _positions.Clear();
        _colours.Clear();
        _triangles.Clear();
    }

    public void AddTriangle(Vec3 a, Vec3 b, Vec3 c, Color colour)
    {
        int start = _positions.Count;
        foreach (Vec3 corner in stackalloc[] { a, b, c }) AddVertex(corner, colour);
        for (int i = 0; i < 3; i++) _triangles.Add(start + i);
    }

    public void AddQuad(Vec3 a, Vec3 b, Vec3 c, Vec3 d, Color colour)
    {
        int start = _positions.Count;
        foreach (Vec3 corner in stackalloc[] { a, b, c, d }) AddVertex(corner, colour);
        foreach (int corner in stackalloc[] { 0, 1, 2, 0, 2, 3 }) _triangles.Add(start + corner);
    }

    /// <param name="liftPixels">Distance to move the strip toward the camera, in pixels, so that it is drawn in front of the faces that it lies on.</param>
    public void AddLine(IView view, Vec3 a, Vec3 b, double widthPixels, Color colour, double liftPixels = 0)
    {
        Vec3 along = b - a;
        if (along.Length == 0) return;
        Vec3 side = along.Cross(view.CameraPosition - (a + b) / 2);
        if (side.Length == 0) return;
        side /= side.Length;
        a = Lifted(view, a, liftPixels);
        b = Lifted(view, b, liftPixels);
        Vec3 halfA = side * (widthPixels * view.PixelSize(a) / 2), halfB = side * (widthPixels * view.PixelSize(b) / 2);
        AddQuad(a - halfA, a + halfA, b + halfB, b - halfB, colour);
    }

    /// <param name="liftPixels">Distance to move the square toward the camera, in pixels, so that it is drawn in front of the face that it lies on.</param>
    public void AddSquare(IView view, Vec3 at, double sizePixels, Color colour, double liftPixels = 0)
    {
        var (right, up) = FacingCamera(view, at);
        at = Lifted(view, at, liftPixels);
        double half = sizePixels * view.PixelSize(at) / 2;
        Vec3 r = right * half, u = up * half;
        AddQuad(at - r - u, at + r - u, at + r + u, at - r + u, colour);
    }

    public void AddDisc(IView view, Vec3 centre, double sizePixels, Color colour)
    {
        const int Sides = 10;
        var (right, up) = FacingCamera(view, centre);
        double radius = sizePixels * view.PixelSize(centre) / 2;
        for (int i = 0; i < Sides; i++) AddTriangle(centre, OnRim(i), OnRim(i + 1), colour);

        Vec3 OnRim(int corner)
        {
            double angle = 2 * Math.PI * corner / Sides;
            return centre + (right * Math.Cos(angle) + up * Math.Sin(angle)) * radius;
        }
    }

    /// <summary>Unit vectors across the screen and up it.</summary>
    private static (Vec3 Right, Vec3 Up) FacingCamera(IView view, Vec3 at)
    {
        Vec3 toCamera = view.CameraPosition - at;
        Vec3 right = new Vec3(0, 1, 0).Cross(toCamera);
        if (right.Length < 1e-9) right = new Vec3(1, 0, 0).Cross(toCamera);
        right /= right.Length;
        Vec3 up = toCamera.Cross(right);
        return (right, up / up.Length);
    }

    public void WriteTo(Mesh mesh)
    {
        mesh.Clear();
        if (mesh.indexFormat != IndexFormat.UInt32 && _positions.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(_positions);
        mesh.SetColors(_colours);
        mesh.SetTriangles(_triangles, 0);
        mesh.RecalculateBounds();
    }

    private void AddVertex(Vec3 at, Color colour)
    {
        _positions.Add(UnityView.ToVector3(at));
        _colours.Add(colour);
    }

    private static Vec3 Lifted(IView view, Vec3 p, double pixels)
    {
        if (pixels == 0) return p;
        Vec3 toCamera = view.CameraPosition - p;
        return toCamera.Length == 0 ? p : p + toCamera / toCamera.Length * (pixels * view.PixelSize(p));
    }
}
