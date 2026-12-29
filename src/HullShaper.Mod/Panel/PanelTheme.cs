using UnityEngine;

namespace HullShaper.Mod;

internal static class PanelTheme
{
    public const float ButtonHeight = 34;

    public static readonly Color
        Background = new(0.11f, 0.12f, 0.14f, 0.94f),
        Button = new(0.20f, 0.22f, 0.25f),
        Hover = new(0.27f, 0.30f, 0.34f),
        Active = new(0.16f, 0.45f, 0.85f),
        Warning = new(0.78f, 0.24f, 0.20f),
        Text = new(0.93f, 0.94f, 0.96f),
        FaintText = new(0.62f, 0.66f, 0.72f),
        Divider = new(0.30f, 0.32f, 0.36f),
        Message = new(1f, 0.85f, 0.45f),
        WindowBox = new(0.25f, 0.55f, 1f),
        CrossingBox = new(0.30f, 0.85f, 0.40f),
        ActiveOutline = WindowBox;
}
