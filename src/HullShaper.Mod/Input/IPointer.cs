using HullShaper.Core;
using UnityEngine;

namespace HullShaper.Mod;

/// <param name="At">Unity screen position.</param>
/// <param name="IsDoubleClick">Set on the frame that the left button goes down for the second time in the same place.</param>
internal readonly record struct PointerFrame(
    Vector2 At,
    bool LeftWentDown,
    bool LeftWentUp,
    bool LeftIsHeld,
    bool RightWentDown,
    bool IsDoubleClick,
    bool AddsToSelection,
    SnapStep Snapping);

internal interface IPointer
{
    /// <summary>Call this once a frame.</summary>
    PointerFrame Read();
}
