using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal enum SliderScale
{
    Linear,

    /// <summary>The same distance multiplies the value by the same factor, for wide ranges.</summary>
    Logarithmic,
}

/// <summary>
/// Horizontal slider for a value that changes in steps. The game ships no UI Toolkit theme to draw Unity's own slider,
/// so it is built from plain elements.
/// </summary>
internal sealed class PanelSlider : VisualElement
{
    private const float KnobSize = 14, TrackHeight = 4;

    private readonly double _minimum, _step;
    private readonly SliderScale _scale;
    private readonly Action<double> _onChange;
    private readonly VisualElement _fill, _knob;
    private double _value, _maximum;

    public PanelSlider(float width, double minimum, double maximum, double step, SliderScale scale, Action<double> onChange)
    {
        _minimum = minimum;
        _maximum = maximum;
        _step = step;
        _scale = scale;
        _onChange = onChange;
        style.width = width;
        style.height = PanelTheme.ButtonHeight;
        style.justifyContent = Justify.Center;
        style.marginLeft = style.marginRight = 6;

        VisualElement track = Part(PanelTheme.Divider, TrackHeight);
        track.style.width = Length.Percent(100);
        _fill = Part(PanelTheme.Active, TrackHeight);
        _fill.style.position = Position.Absolute;
        track.Add(_fill);
        Add(track);
        _knob = Part(PanelTheme.Text, KnobSize);
        _knob.style.position = Position.Absolute;
        _knob.style.width = KnobSize;
        _knob.style.top = (PanelTheme.ButtonHeight - KnobSize) / 2;
        Add(_knob);

        RegisterCallback<PointerDownEvent>(e =>
        {
            this.CapturePointer(e.pointerId);
            Drag(e.localPosition.x);
        });
        RegisterCallback<PointerMoveEvent>(e =>
        {
            if (this.HasPointerCapture(e.pointerId)) Drag(e.localPosition.x);
        });
        RegisterCallback<PointerUpEvent>(e => this.ReleasePointer(e.pointerId));
        RegisterCallback<GeometryChangedEvent>(_ => PlaceKnob());
    }

    public double Value
    {
        get => _value;
        set
        {
            _value = value;
            PlaceKnob();
        }
    }

    public double Maximum
    {
        get => _maximum;
        set
        {
            _maximum = Math.Max(value, _minimum + _step);
            PlaceKnob();
        }
    }

    private void Drag(float x)
    {
        float usable = Math.Max(1, resolvedStyle.width - KnobSize);
        double raw = FromFraction(Mathf.Clamp01((x - KnobSize / 2) / usable));
        double stepped = Math.Clamp(Math.Round(Math.Round(raw / _step) * _step, 4), _minimum, _maximum);
        if (stepped == _value) return;
        Value = stepped;
        _onChange(stepped);
    }

    private void PlaceKnob()
    {
        float usable = Math.Max(0, resolvedStyle.width - KnobSize);
        float at = usable * Mathf.Clamp01((float)ToFraction(_value));
        _knob.style.left = at;
        _fill.style.width = at + KnobSize / 2;
    }

    private double FromFraction(double fraction) => _scale == SliderScale.Logarithmic
        ? _minimum * Math.Pow(_maximum / _minimum, fraction)
        : _minimum + (_maximum - _minimum) * fraction;

    private double ToFraction(double value) => _scale == SliderScale.Logarithmic
        ? Math.Log(value / _minimum) / Math.Log(_maximum / _minimum)
        : (value - _minimum) / (_maximum - _minimum);

    private static VisualElement Part(Color colour, float height)
    {
        var part = new VisualElement { pickingMode = PickingMode.Ignore };
        part.style.height = height;
        part.style.backgroundColor = colour;
        part.style.SetRadius(height / 2);
        return part;
    }
}
