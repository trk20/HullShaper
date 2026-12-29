using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;

namespace HullShaper.Core;

public sealed class MeshFile
{
    private const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;
    public Dictionary<string, double[]?> Verts { get; set; } = [];
    public Dictionary<string, MeshFileFace?> Faces { get; set; } = [];
    public int Next { get; set; }
    public List<MeshFilePlane>? Symmetry { get; set; }

    internal static readonly Refusal SavedByNewerVersion = new("Saved by a newer version of Hull Shaper");

    public static string Write(BodyMesh mesh) => JsonConvert.SerializeObject(From(mesh), Formatting.Indented, JsonFormat.Settings);

    public static EditResult Read(string json)
    {
        try
        {
            // Read on its own first, because a newer file can have properties that don't fit this version's types.
            if (JsonConvert.DeserializeObject<MeshFileVersion>(json, JsonFormat.Settings) is { Version: > CurrentVersion }) return SavedByNewerVersion;
            return JsonConvert.DeserializeObject<MeshFile>(json, JsonFormat.Settings)?.ToMesh() ?? new Refusal("The file is empty");
        }
        catch (JsonException)
        {
            return new Refusal("It isn't a mesh file");
        }
    }

    public static MeshFile From(BodyMesh mesh) => new()
    {
        Verts = mesh.Vertices.ToDictionary(v => Id(v.Key), v => (double[]?)[v.Value.X, v.Value.Y, v.Value.Z]),
        Faces = mesh.Faces.ToDictionary(f => Id(f.Key), f => (MeshFileFace?)new MeshFileFace
        {
            V = [.. f.Value.Loop.Select(Id)],
            Flip = f.Value.Fold.Flipped,
            Alt = f.Value.Fold.Rank == 0 ? null : f.Value.Fold.Rank,
            Sketch = f.Value.Sketch.Count == 0 ? null : [.. f.Value.Sketch.Select(MeshFileSketch.From)],
        }),
        Next = mesh.NextId,
        Symmetry = [.. mesh.Symmetry.Planes.Select(p => new MeshFilePlane { Axis = p.Axis.ToString().ToLowerInvariant(), Offset = p.Offset })],
    };

    public EditResult ToMesh()
    {
        var planes = new List<MirrorPlane>();
        // Files without planes are symmetric about x = 0.
        foreach (MeshFilePlane? plane in Symmetry ?? [new MeshFilePlane { Axis = "x", Offset = 0 }])
        {
            if (!Enum.TryParse(plane?.Axis, ignoreCase: true, out Axis axis)) return new Refusal($"Unknown mirror axis '{plane?.Axis}'");
            planes.Add(new MirrorPlane(axis, plane!.Offset));
        }
        if (planes.Select(p => p.Axis).Distinct().Count() != planes.Count) return new Refusal("Two mirror planes are perpendicular to the same axis");

        var vertices = new SortedDictionary<int, Vec3>();
        foreach (var (id, p) in Verts)
        {
            if (!TryParseId(id, out int vertex) || PointAt(p) is not { } position) return new Refusal($"Vertex '{id}' is malformed");
            vertices[vertex] = position;
        }
        var faces = new SortedDictionary<int, Face>();
        foreach (var (id, f) in Faces)
        {
            if (!TryParseId(id, out int face) || f is not { V.Count: >= 3 }) return new Refusal($"Face '{id}' is malformed");
            var loop = new List<int>();
            foreach (string v in f.V)
            {
                if (!TryParseId(v, out int vertex) || !vertices.ContainsKey(vertex)) return new Refusal($"Face {id} uses unknown vertex '{v}'");
                loop.Add(vertex);
            }
            var sketch = new List<Shape>();
            foreach (MeshFileSketch? s in f.Sketch ?? [])
            {
                if (s?.ToShape() is not { } shape) return new Refusal($"A sketch on face {id} is malformed");
                sketch.Add(shape);
            }
            faces[face] = new Face(loop) { Fold = new Fold(f.Flip, f.Alt ?? 0), Sketch = sketch };
        }
        int next = Math.Max(Next, vertices.Keys.Concat(faces.Keys).DefaultIfEmpty(0).Max() + 1);
        return Validation.Check(new BodyMesh(Core.Symmetry.Of([.. planes]), vertices, faces, next));
    }

    internal static Vec3? PointAt(double[]? coordinates) => coordinates is [var x, var y, var z] && coordinates.All(double.IsFinite) ? new Vec3(x, y, z).Rounded() : null;

    private sealed class MeshFileVersion
    {
        public int Version { get; set; }
    }

    private static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

    private static bool TryParseId(string text, out int id) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id);
}

public sealed class MeshFileFace
{
    public List<string> V { get; set; } = [];
    public bool Flip { get; set; }
    public int? Alt { get; set; }
    public List<MeshFileSketch>? Sketch { get; set; }
}

/// <summary>A sketched point, or the points of a sketched line.</summary>
public sealed class MeshFileSketch
{
    public List<double[]> Points { get; set; } = [];

    internal static MeshFileSketch From(Shape shape) => new() { Points = [.. shape.Points.Select(p => new[] { p.X, p.Y, p.Z })] };

    internal Shape? ToShape()
    {
        List<Vec3> points = [.. Points.Select(MeshFile.PointAt).OfType<Vec3>()];
        if (points.Count == 0 || points.Count != Points.Count) return null;
        return points.Count == 1 ? Shape.Point(points[0]) : Shape.Line(points);
    }
}

public sealed class MeshFilePlane
{
    public string Axis { get; set; } = "x";
    public double Offset { get; set; }
}
