using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal sealed record DropdownItem<T>(T Value, string Name, Color? Swatch = null);

internal sealed class Dropdown<T>
{
    private const float ItemHeight = 30, SwatchSize = 12;

    private readonly VisualElement _list = new(), _swatch = SwatchElement();
    private readonly Label _name = new() { pickingMode = PickingMode.Ignore };
    private readonly Action<T> _onPick;
    private IReadOnlyList<DropdownItem<T>> _items = [];

    /// <param name="listLayer">Element that covers the panel, which the open list is placed in.</param>
    public Dropdown(VisualElement listLayer, float width, Action<T> onPick)
    {
        _onPick = onPick;
        _name.style.flexGrow = _name.style.flexShrink = 1;
        _name.style.overflow = Overflow.Hidden;
        _name.style.whiteSpace = WhiteSpace.NoWrap;
        _name.style.textOverflow = TextOverflow.Ellipsis;
        _name.style.unityTextAlign = TextAnchor.MiddleLeft;

        Button = PanelElements.Button(Toggle, minWidth: width);
        Button.style.width = width;
        Button.style.flexDirection = FlexDirection.Row;
        Button.style.alignItems = Align.Center;
        Button.Add(_swatch);
        Button.Add(_name);
        Button.Add(new IconElement(PanelIcons.Caret, PanelTheme.FaintText));

        _list.style.position = Position.Absolute;
        _list.style.backgroundColor = PanelTheme.Background;
        _list.style.SetPadding(horizontal: 0, vertical: 3);
        _list.style.SetRadius(4);
        _list.SetShown(false);
        listLayer.Add(_list);
    }

    public Button Button { get; }

    public bool IsOpen { get; private set; }

    /// <param name="name">Name of the chosen item, or what to show instead if none is chosen.</param>
    public void Show(string name, Color? swatch, IReadOnlyList<DropdownItem<T>> items)
    {
        _name.text = name;
        _swatch.SetShown(swatch is not null);
        if (swatch is { } colour) _swatch.style.backgroundColor = colour;
        if (_items.SequenceEqual(items)) return;
        _items = items;
        _list.Clear();
        foreach (DropdownItem<T> item in items) _list.Add(ItemButton(item));
    }

    public void Toggle()
    {
        IsOpen = !IsOpen;
        Rect button = Button.worldBound;
        _list.SetPosition(new Vector2(button.xMin, button.yMax + 2));
        _list.style.minWidth = button.width;
        _list.SetShown(IsOpen);
    }

    public void Close()
    {
        IsOpen = false;
        _list.SetShown(false);
    }

    public void CloseUnlessAt(Vector2 panelPosition)
    {
        if (!_list.worldBound.Contains(panelPosition) && !Button.worldBound.Contains(panelPosition)) Close();
    }

    private Button ItemButton(DropdownItem<T> item)
    {
        Button button = PanelElements.Button(() => Pick(item.Value), minWidth: 0);
        button.style.flexDirection = FlexDirection.Row;
        button.style.alignItems = Align.Center;
        button.style.height = ItemHeight;
        button.style.SetMargin(horizontal: 0, vertical: 0);
        button.style.SetRadius(0);
        button.style.backgroundColor = PanelTheme.Background;
        button.style.unityTextAlign = TextAnchor.MiddleLeft;
        if (item.Swatch is { } colour)
        {
            VisualElement swatch = SwatchElement();
            swatch.style.backgroundColor = colour;
            button.Add(swatch);
        }
        button.Add(new Label(item.Name) { pickingMode = PickingMode.Ignore });
        button.RegisterCallback<PointerEnterEvent>(_ => button.style.backgroundColor = PanelTheme.Hover);
        button.RegisterCallback<PointerLeaveEvent>(_ => button.style.backgroundColor = PanelTheme.Background);
        return button;
    }

    private void Pick(T value)
    {
        Close();
        _onPick(value);
    }

    private static VisualElement SwatchElement()
    {
        var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
        swatch.style.width = swatch.style.height = SwatchSize;
        swatch.style.flexShrink = 0;
        swatch.style.marginRight = 6;
        swatch.style.SetRadius(2);
        return swatch;
    }
}
