using System;
using HullShaper.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal sealed class SelectionBoxElement : VisualElement
{
    private const float FillOpacity = 0.12f;

    public SelectionBoxElement()
    {
        pickingMode = PickingMode.Ignore;
        style.position = Position.Absolute;
        style.SetBorderWidth(1);
    }

    public void Show(SelectionBox? box)
    {
        this.SetShown(box is not null);
        if (box is null) return;
        Vector2 from = this.PanelPosition(UnityView.ToVector2(box.From)), to = this.PanelPosition(UnityView.ToVector2(box.To));
        this.SetPosition(Vector2.Min(from, to));
        style.width = Math.Abs(to.x - from.x);
        style.height = Math.Abs(to.y - from.y);
        Color colour = box.Crossing ? PanelTheme.CrossingBox : PanelTheme.WindowBox;
        style.SetBorderColour(colour);
        style.backgroundColor = new Color(colour.r, colour.g, colour.b, FillOpacity);
    }
}
