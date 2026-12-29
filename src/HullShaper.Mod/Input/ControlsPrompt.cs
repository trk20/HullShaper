using System.Linq;
using HullShaper.Core;

namespace HullShaper.Mod;

/// <summary>Reminder of the keys and buttons that work with what the player is doing.</summary>
internal static class ControlsPrompt
{
    public static string For(EditorSession session)
    {
        bool hasAmounts = session.Amounts.Count > 0;
        string? next = session.Amounts.Count > 1 ? "Tab: Next" : null;
        if (session.IsTyping) return Joined("Enter: Apply", next, "Right Click: Cancel");
        if (session.IsToolActive) return Joined(hasAmounts ? "Numbers: Exact Size" : null, Hold(BodyKey.FineSnap, "Snap to 0.25m"), Hold(BodyKey.NoSnap, "No Snap"), "Right Click: Cancel");
        return hasAmounts && !session.IsDragging ? Joined("Numbers: Exact Amount", next, "Right Click: Close") : "";
    }

    private static string Joined(params string?[] controls) => string.Join(" | ", controls.OfType<string>());

    private static string? Hold(BodyKey key, string effect) => BodyKeyMap.Instance.NameOf(key) is { } name ? $"Hold {name}: {effect}" : null;
}
