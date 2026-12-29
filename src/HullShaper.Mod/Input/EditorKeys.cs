using System.Collections.Generic;
using HullShaper.Core;

namespace HullShaper.Mod;

/// <summary>Keyboard input for the body editor: the hotkeys of the toolbar's commands, and typing in number fields.</summary>
internal sealed class EditorKeys
{
    private static readonly IReadOnlyDictionary<BodyKey, PanelCommand> Hotkeys = new Dictionary<BodyKey, PanelCommand>
    {
        [BodyKey.Point] = PanelCommand.Point,
        [BodyKey.Line] = PanelCommand.Line,
        [BodyKey.Rectangle] = PanelCommand.Rectangle,
        [BodyKey.Deform] = PanelCommand.Deform,
        [BodyKey.Extrude] = PanelCommand.Extrude,
        [BodyKey.Scale] = PanelCommand.Scale,
        [BodyKey.Rotate] = PanelCommand.Rotate,
        [BodyKey.FlipFold] = PanelCommand.FlipFold,
        [BodyKey.MakeEdge] = PanelCommand.MakeEdge,
        [BodyKey.Beams] = PanelCommand.Beams,
        [BodyKey.ToggleBody] = PanelCommand.ToggleBody,
    };

    private readonly AmountKeys _amountKeys = new();
    private EditorSession? _session;
    private bool _isBodyShown;

    private EditorSession? EditedSession => _isBodyShown ? _session : null;

    private EditorSession? TypingSession => EditedSession is { Amounts.Count: > 0 } session ? session : null;

    private bool AreTyping => _amountKeys.AreTaken || (TypingSession is { } session && (session.IsTyping || AmountKeys.AnyIsHeld()));

    public static string? NameOfKeyFor(PanelCommand command)
    {
        foreach (var (key, hotkeyCommand) in Hotkeys)
            if (hotkeyCommand == command) return BodyKeyMap.Instance.NameOf(key);
        return null;
    }

    /// <summary>Call this on every frame, so that it knows when keys are let go.</summary>
    /// <param name="session">The session that key presses are meant for. Null while they aren't meant for the editor.</param>
    /// <param name="isBodyShown">While the bodies are hidden, the only hotkey is the one that shows them again.</param>
    public void Update(EditorSession? session, bool isBodyShown)
    {
        _session = session;
        _isBodyShown = isBodyShown;
        _amountKeys.Update(TypingSession);
    }

    public PanelCommand? PressedHotkey()
    {
        if (_session is not { IsDragging: false, IsTyping: false } || AreTyping) return null;
        IEnumerable<BodyKey> usable = _isBodyShown ? Hotkeys.Keys : [BodyKey.ToggleBody];
        foreach (BodyKey key in usable)
            if (BodyKeyMap.Instance.WentDown(key)) return Hotkeys[key];
        return null;
    }

    public bool AreInUse() => PressedHotkey() is not null || AreTyping || EditedSession is { IsDragging: true } || (EditedSession is { IsSnapping: true } && SnapKeyIsHeld());

    public bool EscapeIsInUse() => _amountKeys.EscapeIsTaken;

    private static bool SnapKeyIsHeld() => BodyKeyMap.Instance.IsHeld(BodyKey.FineSnap) || BodyKeyMap.Instance.IsHeld(BodyKey.NoSnap);
}
