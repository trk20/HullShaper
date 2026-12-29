using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

/// <summary>Icon made of marks in a 20 × 20 box, with y running down.</summary>
internal sealed record Icon(params IconMark[] Marks)
{
    public const float Size = 20;
}

internal abstract record IconMark
{
    public float LineWidth { get; init; } = 1.6f;
    public float Opacity { get; init; } = 1;

    public abstract void Draw(Painter2D painter);

    public static IconMark Stroke(params (float X, float Y)[] points) => new PathMark(points, IsClosed: false, IsFilled: false);
    public static IconMark Outline(params (float X, float Y)[] corners) => new PathMark(corners, IsClosed: true, IsFilled: false);
    public static IconMark Fill(params (float X, float Y)[] corners) => new PathMark(corners, IsClosed: true, IsFilled: true);
    public static IconMark Dot((float X, float Y) centre, float radius) => new ArcMark(centre, radius, 0, 360, IsFilled: true);

    /// <summary>Angles are measured clockwise from the right.</summary>
    public static IconMark Arc((float X, float Y) centre, float radius, float fromDegrees, float toDegrees) =>
        new ArcMark(centre, radius, fromDegrees, toDegrees, IsFilled: false);

    public static IconMark Arrowhead((float X, float Y) from, (float X, float Y) tip)
    {
        const float Length = 4, HalfWidth = 2.8f;
        Vector2 back = (Vector(from) - Vector(tip)).normalized, side = new(-back.y, back.x);
        Vector2 left = Vector(tip) + back * Length + side * HalfWidth, right = Vector(tip) + back * Length - side * HalfWidth;
        return Fill(tip, (left.x, left.y), (right.x, right.y));
    }

    private static Vector2 Vector((float X, float Y) point) => new(point.X, point.Y);

    private sealed record PathMark((float X, float Y)[] Points, bool IsClosed, bool IsFilled) : IconMark
    {
        public override void Draw(Painter2D painter)
        {
            painter.BeginPath();
            painter.MoveTo(Vector(Points[0]));
            foreach (var point in Points.Skip(1)) painter.LineTo(Vector(point));
            if (IsClosed) painter.ClosePath();
            if (IsFilled) painter.Fill();
            else painter.Stroke();
        }
    }

    private sealed record ArcMark((float X, float Y) Centre, float Radius, float FromDegrees, float ToDegrees, bool IsFilled) : IconMark
    {
        public override void Draw(Painter2D painter)
        {
            painter.BeginPath();
            painter.Arc(Vector(Centre), Radius, FromDegrees, ToDegrees);
            if (IsFilled) painter.Fill();
            else painter.Stroke();
        }
    }
}

internal sealed class IconElement : VisualElement
{
    private readonly Color _colour;
    private Icon _icon;

    public IconElement(Icon icon, Color colour, float scale = 1)
    {
        _icon = icon;
        _colour = colour;
        pickingMode = PickingMode.Ignore;
        style.width = style.height = Icon.Size;
        style.flexShrink = 0;
        style.scale = new Scale(new Vector3(scale, scale, 1));
        generateVisualContent += Draw;
    }

    public Icon Icon
    {
        get => _icon;
        set
        {
            if (ReferenceEquals(_icon, value)) return;
            _icon = value;
            MarkDirtyRepaint();
        }
    }

    private void Draw(MeshGenerationContext context)
    {
        Painter2D painter = context.painter2D;
        painter.lineCap = LineCap.Round;
        painter.lineJoin = LineJoin.Round;
        foreach (IconMark mark in _icon.Marks)
        {
            painter.lineWidth = mark.LineWidth;
            painter.strokeColor = painter.fillColor = new Color(_colour.r, _colour.g, _colour.b, _colour.a * mark.Opacity);
            mark.Draw(painter);
        }
    }
}
