using BrilliantSkies.Ftd.Avatar.HUD.Buttons;
using UnityEngine;

namespace HullShaper.Mod;

/// <summary>Unity screen positions (with y running up), of the buttons that the game draws at the top right in build mode.</summary>
internal sealed class GameButtons
{
    // From non-public BuildButtons
    private const int PaintColours = 32, LongestRowBelowPaint = 8;
    private const float PaintScale = 0.6f;

    private readonly BaseButtons _buttons = new();

    public Vector2 PaintRowBottomLeft()
    {
        Rectify layout = _buttons.GetRectify();
        layout.NewLine();
        layout.RowButtonScale = PaintScale;
        return BottomLeftOfRow(layout, PaintColours);
    }

    public float LeftOfRowsBelowPaint() => BottomLeftOfRow(_buttons.GetRectify(), LongestRowBelowPaint).x;

    private static Vector2 BottomLeftOfRow(Rectify layout, int count)
    {
        for (int i = 1; i < count; i++) layout.GetRectAndMove();
        Rect last = layout.GetRect();
        return new Vector2(last.x, Screen.height - last.yMax);
    }
}
