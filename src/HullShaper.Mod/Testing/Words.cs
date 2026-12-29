using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HullShaper.Core;
using UnityEngine;

namespace HullShaper.Mod.Testing;

/// <summary>Conversions between the words of commands and replies and what they stand for.</summary>
/// <remarks>Words that can't be read throw <see cref="FormatException"/> or <see cref="ArgumentException"/>.</remarks>
internal static class Words
{
    public static double Number(string word) => double.Parse(word, NumberStyles.Float, CultureInfo.InvariantCulture);
    public static float Float(string word) => float.Parse(word, NumberStyles.Float, CultureInfo.InvariantCulture);
    public static int Int(string word) => int.Parse(word, NumberStyles.Integer, CultureInfo.InvariantCulture);
    public static T Enum<T>(string word) where T : struct, Enum => System.Enum.Parse<T>(word, ignoreCase: true);
    public static Vec3 Point(string x, string y, string z) => new(Number(x), Number(y), Number(z));
    public static Vector2 ScreenPosition(string x, string y) => new(Float(x), Float(y));

    public static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    /// <summary>"none", or planes such as "x:0" or "x:0.5,y:2".</summary>
    public static Symmetry Symmetry(string word) => word == "none" ? Core.Symmetry.None : Core.Symmetry.Of([.. word.Split(',').Select(Plane)]);

    public static string Text(Symmetry symmetry) =>
        symmetry.Planes.Count == 0 ? "none" : string.Join(",", symmetry.Planes.Select(p => Text($"{p.Axis.ToString().ToLowerInvariant()}:{p.Offset}")));

    /// <summary>A "point", "line" or "rect" through points given as three coordinates each.</summary>
    public static Shape Shape(string kind, string[] coordinates)
    {
        if (coordinates.Length % 3 != 0) throw new FormatException("coordinates come in threes");
        Vec3[] points = [.. Enumerable.Range(0, coordinates.Length / 3).Select(i => Point(coordinates[3 * i], coordinates[3 * i + 1], coordinates[3 * i + 2]))];
        return (kind, points) switch
        {
            ("point", [var p]) => Core.Shape.Point(p),
            ("line", { Length: >= 2 }) => Core.Shape.Line(points),
            ("rect", [var a, var b, var c, var d]) => Core.Shape.Rectangle(a, b, c, d),
            _ => throw new FormatException($"a {kind} can't have {points.Length} points"),
        };
    }

    public static IEnumerable<string> Summary(BodyMesh mesh)
    {
        var (min, max) = mesh.Bounds();
        yield return $"vertices {mesh.Vertices.Count}";
        yield return $"faces {mesh.Faces.Count}";
        yield return $"sketches {mesh.Faces.Values.Sum(f => f.Sketch.Count)}";
        yield return Text($"volume {mesh.Volume():0.###}");
        yield return $"bounds {min} {max}";
        yield return "symmetry " + Text(mesh.Symmetry);
    }

    private static MirrorPlane Plane(string word) => word.Split(':') is [var axis, var offset]
        ? new MirrorPlane(Enum<Axis>(axis), Number(offset))
        : throw new FormatException("not a mirror plane: " + word);
}
