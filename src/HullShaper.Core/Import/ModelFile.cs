using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace HullShaper.Core;

public static class ModelFile
{
    internal static readonly Refusal Damaged = new("The file is damaged");
    private const int LinesPerReport = 16384;

    public static IReadOnlyList<string> Extensions { get; } = [".stl", ".obj", ".gltf", ".glb"];

    /// <param name="sibling">Reads a file by its path relative to the model. A .gltf file can keep its data in such files.</param>
    public static Outcome<Model> Read(string fileName, byte[] bytes, Func<string, byte[]?> sibling, IProgress<double> progress, CancellationToken cancel)
    {
        Outcome<List<ModelTriangle>> read = Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".stl" => Stl(bytes, progress, cancel),
            ".obj" => Obj(bytes, progress, cancel),
            ".glb" => Gltf.FromGlb(bytes),
            ".gltf" => Gltf.FromText(WithoutByteOrderMark(Encoding.UTF8.GetString(bytes)), sibling),
            _ => new Refusal($"Can't import {Path.GetExtension(fileName)} files"),
        };
        if (read.IsRefused) return read.Refusal;
        return read.Value.Count == 0 ? new Refusal("The file has no triangles") : new Model(read.Value);
    }

    private static string WithoutByteOrderMark(string text) => text.TrimStart('\uFEFF');

    private static Outcome<List<ModelTriangle>> Stl(byte[] bytes, IProgress<double> progress, CancellationToken cancel)
    {
        if (BinaryStl(bytes) is { } triangles) return triangles;
        if (!Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 256)).TrimStart().StartsWith("solid", StringComparison.OrdinalIgnoreCase)) return Damaged;
        var corners = new List<Vec3>();
        foreach (string line in Lines(bytes, progress, cancel))
        {
            string[] words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 4 || !words[0].Equals("vertex", StringComparison.OrdinalIgnoreCase)) continue;
            if (Point(words, 1) is not { } p) return Damaged;
            corners.Add(p);
        }
        if (corners.Count % 3 != 0) return Damaged;
        return Enumerable.Range(0, corners.Count / 3).Select(i => new ModelTriangle(corners[3 * i], corners[3 * i + 1], corners[3 * i + 2])).ToList();
    }

    private static List<ModelTriangle>? BinaryStl(byte[] bytes)
    {
        // A header and the triangle count, then for each triangle a normal, three corners and two spare bytes.
        const int Header = 80, BytesPerPoint = 12, BytesPerTriangle = 4 * BytesPerPoint + 2, FirstTriangle = Header + 4;
        if (bytes.Length < FirstTriangle || FirstTriangle + (long)BytesPerTriangle * BitConverter.ToUInt32(bytes, Header) != bytes.Length) return null;
        var triangles = new List<ModelTriangle>((bytes.Length - FirstTriangle) / BytesPerTriangle);
        for (int normal = FirstTriangle; normal < bytes.Length; normal += BytesPerTriangle)
            triangles.Add(new ModelTriangle(PointAt(normal + BytesPerPoint), PointAt(normal + 2 * BytesPerPoint), PointAt(normal + 3 * BytesPerPoint)));
        return triangles;

        Vec3 PointAt(int at) => new(BitConverter.ToSingle(bytes, at), BitConverter.ToSingle(bytes, at + 4), BitConverter.ToSingle(bytes, at + 8));
    }

    private static Outcome<List<ModelTriangle>> Obj(byte[] bytes, IProgress<double> progress, CancellationToken cancel)
    {
        var vertices = new List<Vec3>();
        var triangles = new List<ModelTriangle>();
        foreach (string line in Lines(bytes, progress, cancel))
        {
            string[] words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) continue;
            if (words[0] == "v")
            {
                if (Point(words, 1) is not { } p) return Damaged;
                vertices.Add(p);
            }
            else if (words[0] == "f")
            {
                var corners = new List<Vec3>();
                foreach (string corner in words.Skip(1))
                {
                    // A corner is "v", "v/vt", "v//vn" or "v/vt/vn", and a negative index counts back from the latest vertex.
                    if (!int.TryParse(corner.Split('/')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)) return Damaged;
                    int at = index < 0 ? vertices.Count + index : index - 1;
                    if (at < 0 || at >= vertices.Count) return Damaged;
                    corners.Add(vertices[at]);
                }
                for (int i = 1; i + 1 < corners.Count; i++) triangles.Add(new ModelTriangle(corners[0], corners[i], corners[i + 1]));
            }
        }
        return triangles;
    }

    private static IEnumerable<string> Lines(byte[] bytes, IProgress<double> progress, CancellationToken cancel)
    {
        var stream = new MemoryStream(bytes);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        for (int count = 0; reader.ReadLine() is { } line; count++)
        {
            if (count % LinesPerReport == 0)
            {
                cancel.ThrowIfCancellationRequested();
                progress.Report((double)stream.Position / bytes.Length);
            }
            yield return line;
        }
    }

    private static Vec3? Point(string[] words, int at) =>
        words.Length >= at + 3
        && double.TryParse(words[at], NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
        && double.TryParse(words[at + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y)
        && double.TryParse(words[at + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out double z)
            ? new Vec3(x, y, z)
            : null;
}
