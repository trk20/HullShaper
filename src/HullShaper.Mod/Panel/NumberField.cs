using System;
using System.Linq;
using HullShaper.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal sealed class NumberField : VisualElement
{
    private const float BlinkSeconds = 0.5f, CaretWidth = 1.5f;

    private readonly Label _name = TextPart(), _number = TextPart(), _unit = TextPart();
    private readonly VisualElement _highlight = Marker(PanelTheme.Active), _caret = Marker(Color.white);
    private TextSelection? _shownSelection;
    private float _caretSince;

    public NumberField()
    {
        pickingMode = PickingMode.Ignore;
        style.flexDirection = FlexDirection.Row;
        style.backgroundColor = PanelTheme.Background;
        style.SetPadding(horizontal: 4, vertical: 2);
        style.SetBorderWidth(1);
        style.SetRadius(3);
        _name.style.marginRight = 5;
        _caret.style.width = CaretWidth;
        var text = new VisualElement { pickingMode = PickingMode.Ignore };
        text.style.minWidth = 6;
        text.Add(_highlight);
        text.Add(_number);
        text.Add(_caret);
        Add(_name);
        Add(text);
        Add(_unit);
    }

    public int Field { get; private set; }

    public void Show(Amount amount, bool withName, bool isHovered, float time)
    {
        Field = amount.Field;
        _name.text = amount.Name;
        _name.style.color = amount.Axis is { } axis ? Color.Lerp(OverlayRenderer.ColourOf(axis), Color.white, 0.25f) : PanelTheme.FaintText;
        _name.SetShown(withName && amount.Name.Length > 0);
        _number.text = amount.Text;
        _unit.text = amount.Unit;
        style.SetBorderColour(amount.Selection is not null ? PanelTheme.ActiveOutline : isHovered ? PanelTheme.FaintText : Color.clear);

        // The blink starts again when the caret moves, so that the caret is visible while it moves.
        if (_shownSelection != amount.Selection) _caretSince = time;
        _shownSelection = amount.Selection;
        _caret.SetShown(amount.Selection is { IsEmpty: true } && (time - _caretSince) % (2 * BlinkSeconds) < BlinkSeconds);
        _highlight.SetShown(amount.Selection is { IsEmpty: false });
        if (amount.Selection is not { } selection) return;
        _caret.style.left = WidthBefore(selection.Caret) - CaretWidth / 2;
        _highlight.style.left = WidthBefore(selection.Start);
        _highlight.style.width = WidthBefore(selection.End) - WidthBefore(selection.Start);
    }

    /// <summary>The caret position nearest to a horizontal position in the panel.</summary>
    public int PositionAt(float x) =>
        Enumerable.Range(0, _number.text.Length + 1).OrderBy(i => Math.Abs(XOf(i) - x)).First();

    /// <summary>Horizontal position in the panel of a caret position.</summary>
    public float XOf(int position) => _number.worldBound.x + WidthBefore(position);

    private float WidthBefore(int position) =>
        position == 0 ? 0 : _number.MeasureTextSize(_number.text.Substring(0, position), 0, MeasureMode.Undefined, 0, MeasureMode.Undefined).x;

    private static Label TextPart()
    {
        var label = new Label { pickingMode = PickingMode.Ignore };
        label.style.whiteSpace = WhiteSpace.Pre;
        label.style.SetMargin(horizontal: 0, vertical: 0);
        label.style.SetPadding(horizontal: 0, vertical: 0);
        return label;
    }

    private static VisualElement Marker(Color colour)
    {
        var marker = new VisualElement { pickingMode = PickingMode.Ignore };
        marker.style.position = Position.Absolute;
        marker.style.top = marker.style.bottom = 0;
        marker.style.backgroundColor = colour;
        return marker;
    }
}
