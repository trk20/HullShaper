using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal sealed class Tooltip
{
    private const float Gap = 18;

    private readonly Label _label = PanelElements.FloatingLabel();
    private (VisualElement Element, Func<string> Tip)? _hovered;

    public Tooltip() => Hide();

    public VisualElement Element => _label;

    public void AddTo(VisualElement element, string tip) => AddTo(element, () => tip);

    /// <param name="tip">Called again on every <see cref="Refresh"/>, for tips that change while they are shown.</param>
    public void AddTo(VisualElement element, Func<string> tip)
    {
        element.RegisterCallback<PointerEnterEvent>(_ =>
        {
            _hovered = (element, tip);
            _label.SetPosition(new Vector2(element.worldBound.xMin, element.worldBound.yMax + Gap));
            _label.SetShown(true);
            Refresh();
        });
        element.RegisterCallback<PointerLeaveEvent>(_ =>
        {
            if (_hovered?.Element == element) Hide();
        });
    }

    public void Refresh()
    {
        if (_hovered is { } hovered) _label.text = hovered.Tip();
    }

    public void Hide()
    {
        _hovered = null;
        _label.SetShown(false);
    }
}
