using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal static class PanelElements
{
    public static Button Button(Action onClick, float minWidth)
    {
        // A focused button would be pressed again by Enter, which applies typed amounts.
        var button = new Button(onClick) { focusable = false };
        IStyle style = button.style;
        style.minWidth = minWidth;
        style.height = PanelTheme.ButtonHeight;
        style.marginLeft = style.marginRight = 2;
        style.paddingLeft = style.paddingRight = 8;
        style.backgroundColor = PanelTheme.Button;
        style.color = PanelTheme.Text;
        style.SetBorderWidth(0);
        style.SetRadius(3);
        style.unityTextAlign = TextAnchor.MiddleCenter;
        return button;
    }

    public static VisualElement Group(string caption, params VisualElement[] items)
    {
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        foreach (VisualElement item in items) row.Add(item);

        var label = new Label(caption.ToUpperInvariant());
        label.style.marginTop = 2;
        label.style.fontSize = 12;
        label.style.color = PanelTheme.FaintText;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;

        var group = new VisualElement();
        group.style.alignItems = Align.Center;
        group.Add(row);
        group.Add(label);
        return group;
    }

    public static VisualElement Divider()
    {
        var divider = new VisualElement();
        divider.style.width = 1;
        divider.style.SetMargin(horizontal: 6, vertical: 2);
        divider.style.backgroundColor = PanelTheme.Divider;
        return divider;
    }

    public static Label OptionValue(float width)
    {
        var label = new Label();
        label.style.width = width;
        label.style.height = PanelTheme.ButtonHeight;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        return label;
    }

    public static Label FloatingLabel()
    {
        var label = new Label { pickingMode = PickingMode.Ignore };
        label.style.position = Position.Absolute;
        label.style.backgroundColor = PanelTheme.Background;
        label.style.SetPadding(horizontal: 4, vertical: 2);
        label.style.whiteSpace = WhiteSpace.NoWrap;
        label.style.SetRadius(3);
        return label;
    }
}
