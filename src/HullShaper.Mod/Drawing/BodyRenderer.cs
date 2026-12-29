using System;
using System.Collections.Generic;
using System.Linq;
using HullShaper.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace HullShaper.Mod;

/// <summary>
/// Draws bodies as see-through shaded faces with their edges, fold lines, sketches and a grid of block boundaries. Edges
/// behind the front surface are drawn faintly. The face mesh is rebuilt when the bodies change, and the lines on every
/// frame, because their width follows the camera.
/// </summary>
internal sealed class BodyRenderer : IDisposable
{
    private const double EdgeWidth = 2.6, FoldWidth = 2, SketchWidth = 2.5, SketchPointSize = 11, SketchOutline = 3, LiftPixels = 2;

    // Grid lines fade out as they get closer together on the screen: they are gone at the first spacing and at full strength at the second.
    private const double GridGonePixels = 5, GridFullPixels = 16, GridWidth = 1, MajorGridWidth = 1.5;

    private static readonly Color EdgeColour = new(0.08f, 0.09f, 0.11f);
    private static readonly Color FoldColour = new(1.00f, 0.62f, 0.12f);
    private static readonly Color SketchColour = new(0.62f, 0.22f, 0.85f);
    private static readonly Color GridColour = new(1f, 1f, 1f, 0.28f);
    private static readonly Color MajorGridColour = new(1f, 1f, 1f, 0.60f);

    // Writes the bodies' depth without colour, so the faces drawn after it tint only the surface nearest the camera.
    private readonly Material _depth = VertexColourMaterial.Create(DrawOrder.BodyDepth, Color.clear, writesDepth: true);
    private readonly Material _faces = VertexColourMaterial.Create(DrawOrder.BodyFaces, Color.white);
    private readonly Material _grid = VertexColourMaterial.Create(DrawOrder.BodyGrid, Color.white);
    private readonly Material _hiddenLines = VertexColourMaterial.Create(DrawOrder.BodyHiddenLines, new Color(1, 1, 1, 0.22f), CompareFunction.Greater);
    private readonly Material _frontLines = VertexColourMaterial.Create(DrawOrder.BodyLines, Color.white);

    private readonly Mesh
        _faceMesh = new() { name = "Body faces", hideFlags = HideFlags.HideAndDontSave },
        _gridMesh = new() { name = "Body grid", hideFlags = HideFlags.HideAndDontSave },
        _lineMesh = new() { name = "Body lines", hideFlags = HideFlags.HideAndDontSave };

    private readonly MeshBuffer _lines = new();
    private BodySurface? _surface;

    /// <summary>Draws for the current frame only.</summary>
    /// <param name="withFaces">Leaves out the faces and their grid if false.</param>
    public void Draw(BodyMesh mesh, UnityView view, bool withFaces)
    {
        if (_surface is not { } surface || !ReferenceEquals(surface.Mesh, mesh))
        {
            _surface = surface = BodySurface.Of(mesh);
            surface.Faces.WriteTo(_faceMesh);
        }
        if (withFaces)
        {
            Graphics.DrawMesh(_faceMesh, view.ConstructToWorld, _depth, 0);
            Graphics.DrawMesh(_faceMesh, view.ConstructToWorld, _faces, 0);
            BuildGrid(surface, view);
            Graphics.DrawMesh(_gridMesh, view.ConstructToWorld, _grid, 0);
        }
        BuildLines(surface, view);
        Graphics.DrawMesh(_lineMesh, view.ConstructToWorld, _hiddenLines, 0);
        Graphics.DrawMesh(_lineMesh, view.ConstructToWorld, _frontLines, 0);
    }

    private void BuildGrid(BodySurface surface, IView view)
    {
        _lines.Clear();
        foreach (GridLine line in surface.GridLines)
        {
            double strength = Math.Min(1, (line.SpacingPixels(view) - GridGonePixels) / (GridFullPixels - GridGonePixels));
            if (strength <= 0) continue;
            Color colour = line.IsMajor ? MajorGridColour : GridColour;
            colour.a *= (float)strength;
            _lines.AddLine(view, line.A, line.B, line.IsMajor ? MajorGridWidth : GridWidth, colour, LiftPixels);
        }
        _lines.WriteTo(_gridMesh);
    }

    private void BuildLines(BodySurface surface, IView view)
    {
        IReadOnlyDictionary<int, Vec3> vertices = surface.Mesh.Vertices;
        _lines.Clear();
        foreach (Edge e in surface.Edges) _lines.AddLine(view, vertices[e.Low], vertices[e.High], EdgeWidth, EdgeColour, LiftPixels);
        foreach (Edge e in surface.Folds) _lines.AddLine(view, vertices[e.Low], vertices[e.High], FoldWidth, FoldColour, LiftPixels);
        foreach (Shape sketch in surface.Mesh.Faces.Values.SelectMany(f => f.Sketch)) AddSketch(sketch, view);
        _lines.WriteTo(_lineMesh);
    }

    private void AddSketch(Shape sketch, IView view)
    {
        foreach (var (a, b) in sketch.Points.Zip(sketch.Points.Skip(1), (a, b) => (a, b))) _lines.AddLine(view, a, b, SketchWidth, SketchColour, LiftPixels);
        foreach (Vec3 p in sketch.Points)
        {
            _lines.AddSquare(view, p, SketchPointSize + SketchOutline, EdgeColour, LiftPixels);
            _lines.AddSquare(view, p, SketchPointSize - SketchOutline, SketchColour, LiftPixels + 1);
        }
    }

    public void Dispose()
    {
        foreach (Mesh mesh in new[] { _faceMesh, _gridMesh, _lineMesh }) UnityEngine.Object.Destroy(mesh);
        foreach (Material material in new[] { _depth, _faces, _grid, _hiddenLines, _frontLines }) UnityEngine.Object.Destroy(material);
    }

    /// <summary>The parts of the drawing that don't depend on the camera.</summary>
    private sealed record BodySurface(BodyMesh Mesh, MeshBuffer Faces, IReadOnlyList<Edge> Edges, IReadOnlyList<Edge> Folds, IReadOnlyList<GridLine> GridLines)
    {
        private const float DarkestShade = 0.35f;

        private static readonly Color FaceColour = new(0.78f, 0.80f, 0.84f, 0.72f);

        public static BodySurface Of(BodyMesh mesh)
        {
            MeshTriangulation triangulation = MeshTriangulation.Of(mesh);
            var faces = new MeshBuffer();
            foreach (Triangle t in triangulation.Faces.Values.SelectMany(f => f.Triangles)) AddTriangle(faces, mesh.Vertices[t.A], mesh.Vertices[t.B], mesh.Vertices[t.C]);
            return new BodySurface(
                mesh,
                faces,
                Edges: [.. mesh.Faces.Values.SelectMany(f => f.Loop.Select((v, i) => new Edge(v, f.Loop[(i + 1) % f.Loop.Count]))).Distinct()],
                Folds: [.. triangulation.Faces.Values.SelectMany(f => f.Folds)],
                SurfaceGrid.Of(mesh, triangulation));
        }

        private static void AddTriangle(MeshBuffer faces, Vec3 a, Vec3 b, Vec3 c)
        {
            Vec3 normal = (b - a).Cross(c - a);
            if (normal.Length == 0) return;
            float shade = SurfaceLight.Shade(normal / normal.Length, DarkestShade);
            faces.AddTriangle(a, b, c, new Color(FaceColour.r * shade, FaceColour.g * shade, FaceColour.b * shade, FaceColour.a));
        }
    }
}
