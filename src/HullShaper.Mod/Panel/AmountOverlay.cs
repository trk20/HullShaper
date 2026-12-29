using System;
using System.Collections.Generic;
using System.Linq;
using HullShaper.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

/// <summary>Sizes shown over the bodies: labels, number fields on the sides of a shape, and a row of number fields beside the pointer or a gizmo handle.</summary>
internal sealed class AmountOverlay
{
    private const float RowRight = 16, RowBelow = 14;

    private readonly List<Label> _labels = [];
    private readonly List<NumberField> _sideFields = [], _rowFields = [];

    public AmountOverlay()
    {
        Row.style.position = Position.Absolute;
        Row.style.flexDirection = FlexDirection.Row;
    }

    public VisualElement Sides { get; } = new() { pickingMode = PickingMode.Ignore };

    public VisualElement Row { get; } = new() { pickingMode = PickingMode.Ignore };

    private IEnumerable<NumberField> ShownFields => _rowFields.Concat(_sideFields).Where(f => f.resolvedStyle.display != DisplayStyle.None);

    /// <param name="pointer">Unity screen position. The number field under it is outlined.</param>
    public void Show(EditorOverlay overlay, IView view, Vector2 pointer)
    {
        int? hovered = FieldAt(pointer)?.Field;
        var labels = new List<(Vector2 At, string Text)>();
        var sides = new List<(Vector2 At, Amount Amount)>();
        foreach (OverlayLabel label in overlay.Labels)
        {
            if (view.ToScreen(label.At) is not { } at) continue;
            Vector2 inPanel = Sides.PanelPosition(UnityView.ToVector2(at));
            if (label.Amount is { } amount) sides.Add((inPanel, amount));
            else labels.Add((inPanel, label.Text));
        }
        ShowLabels(labels);
        ShowSides(sides, hovered);
        if (overlay.Amounts is { } row) ShowRow(row.Amounts, row.Beside is { } point && view.ToScreen(point) is { } beside ? UnityView.ToVector2(beside) : pointer, hovered);
        else HideRow();
    }

    public void Hide()
    {
        ShowLabels([]);
        ShowSides([], hovered: null);
        HideRow();
    }

    /// <summary>The amount at a Unity screen position, with the nearest caret position in its number.</summary>
    public (int Field, int Position)? AmountAt(Vector2 screen) =>
        FieldAt(screen) is { } field ? (field.Field, field.PositionAt(field.PanelPosition(screen).x)) : null;

    /// <summary>The caret position in an amount's number that is nearest to a Unity screen position, which can be outside its field.</summary>
    public int? PositionIn(int field, Vector2 screen) =>
        ShownFields.FirstOrDefault(f => f.Field == field) is { } shown ? shown.PositionAt(shown.PanelPosition(screen).x) : null;

    /// <summary>Unity screen position of a caret position in an amount's number.</summary>
    public Vector2? ScreenPositionOf(int field, int position) =>
        ShownFields.FirstOrDefault(f => f.Field == field) is { } shown ? shown.ScreenPosition(new Vector2(shown.XOf(position), shown.worldBound.center.y)) : null;

    private NumberField? FieldAt(Vector2 screen) => ShownFields.FirstOrDefault(f => f.worldBound.Contains(f.PanelPosition(screen)));

    private void ShowLabels(IReadOnlyList<(Vector2 At, string Text)> labels)
    {
        ShowFirst(_labels, labels.Count, () => AddToSides(PanelElements.FloatingLabel()));
        for (int i = 0; i < labels.Count; i++)
        {
            _labels[i].text = labels[i].Text;
            _labels[i].SetPosition(labels[i].At);
        }
    }

    private void ShowSides(IReadOnlyList<(Vector2 At, Amount Amount)> sides, int? hovered)
    {
        ShowFirst(_sideFields, sides.Count, () => AddToSides(new NumberField()));
        for (int i = 0; i < sides.Count; i++)
        {
            var (at, amount) = sides[i];
            _sideFields[i].Show(amount, withName: false, isHovered: amount.Field == hovered, Time.unscaledTime);
            _sideFields[i].SetPosition(at);
        }
    }

    /// <summary>Goes below and to the right of a Unity screen position, and is kept on the screen.</summary>
    private void ShowRow(IReadOnlyList<Amount> amounts, Vector2 beside, int? hovered)
    {
        ShowFirst(_rowFields, amounts.Count, AddToRow);
        for (int i = 0; i < amounts.Count; i++) _rowFields[i].Show(amounts[i], withName: true, isHovered: amounts[i].Field == hovered, Time.unscaledTime);
        Row.SetShown(true);
        Vector2 at = Row.PanelPosition(beside), bottomRight = Row.PanelPosition(new Vector2(Screen.width, 0));
        Row.SetPosition(new Vector2(
            Math.Max(0, Math.Min(at.x + RowRight, bottomRight.x - Row.layout.width)),
            Math.Max(0, Math.Min(at.y + RowBelow, bottomRight.y - Row.layout.height))));
    }

    private void HideRow()
    {
        ShowFirst(_rowFields, 0, AddToRow);
        Row.SetShown(false);
    }

    private T AddToSides<T>(T element) where T : VisualElement
    {
        element.style.position = Position.Absolute;
        element.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
        Sides.Add(element);
        return element;
    }

    private NumberField AddToRow()
    {
        var field = new NumberField();
        field.style.marginRight = 3;
        Row.Add(field);
        return field;
    }

    private static void ShowFirst<T>(List<T> elements, int count, Func<T> add) where T : VisualElement
    {
        while (elements.Count < count) elements.Add(add());
        for (int i = 0; i < elements.Count; i++) elements[i].SetShown(i < count);
    }
}
