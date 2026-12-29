using HullShaper.Core;
using UnityEngine;

namespace HullShaper.Mod;

/// <summary>The mouse, with the keys that change what it does.</summary>
internal sealed class Mouse : IPointer
{
    private const float DoubleClickSeconds = 0.35f, DoubleClickPixels = 6;

    private (Vector2 At, float Since)? _lastPress;

    public PointerFrame Read()
    {
        Vector2 at = Input.mousePosition;
        bool wentDown = Input.GetMouseButtonDown(0);
        bool isDoubleClick = wentDown && _lastPress is var (last, since)
            && Time.unscaledTime - since < DoubleClickSeconds && Vector2.Distance(last, at) < DoubleClickPixels;
        if (wentDown) _lastPress = (at, Time.unscaledTime);
        BodyKeyMap keys = BodyKeyMap.Instance;
        return new PointerFrame(
            at,
            LeftWentDown: wentDown,
            LeftWentUp: Input.GetMouseButtonUp(0),
            LeftIsHeld: Input.GetMouseButton(0),
            RightWentDown: Input.GetMouseButtonDown(1),
            isDoubleClick,
            AddsToSelection: keys.IsHeld(BodyKey.AddToSelection),
            keys.IsHeld(BodyKey.NoSnap) ? SnapStep.Off : keys.IsHeld(BodyKey.FineSnap) ? SnapStep.Fine : SnapStep.Blocks);
    }
}
