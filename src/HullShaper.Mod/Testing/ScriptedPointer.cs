using HullShaper.Core;
using UnityEngine;

namespace HullShaper.Mod.Testing;

/// <summary>Pointer that the scenario moves and clicks. The editor sees each change in the next frame that it reads.</summary>
internal sealed class ScriptedPointer : IPointer
{
    private PointerFrame _next;

    public void MoveTo(Vector2 at, SnapStep snapping) => _next = _next with { At = at, Snapping = snapping };

    public void Press(Vector2 at, bool addsToSelection, bool isDoubleClick) =>
        _next = _next with { At = at, LeftWentDown = true, LeftIsHeld = true, AddsToSelection = addsToSelection, IsDoubleClick = isDoubleClick };

    public void Release() => _next = _next with { LeftWentUp = true, LeftIsHeld = false };

    public void PressRight() => _next = _next with { RightWentDown = true };

    public PointerFrame Read()
    {
        PointerFrame frame = _next;
        _next = new PointerFrame { At = frame.At, LeftIsHeld = frame.LeftIsHeld, Snapping = frame.Snapping };
        return frame;
    }
}
