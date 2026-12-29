using System.Collections.Generic;
using System.Linq;
using HullShaper.Core;
using InControl;
using UnityEngine;

namespace HullShaper.Mod;

/// <summary>
/// Keyboard input for the number fields of an edit. The same keys do other things in the game, so the editor takes them
/// from when they go down until they are let go.
/// </summary>
internal sealed class AmountKeys
{
    private static readonly Key[] Keys =
    [
        Key.Key0, Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9,
        Key.Pad0, Key.Pad1, Key.Pad2, Key.Pad3, Key.Pad4, Key.Pad5, Key.Pad6, Key.Pad7, Key.Pad8, Key.Pad9,
        Key.Period, Key.Comma, Key.Minus, Key.PadPeriod, Key.PadMinus, Key.Backspace, Key.Tab, Key.Return, Key.PadEnter, Key.Escape,
        Key.LeftArrow, Key.RightArrow, Key.Home, Key.End, Key.Delete,
    ];

    // These are only taken while Ctrl is held.
    private static readonly Key[] ControlKeys = [Key.A, Key.C, Key.X, Key.V];

    private static readonly IReadOnlyDictionary<KeyCode, TextKey> TextKeys = new Dictionary<KeyCode, TextKey>
    {
        [KeyCode.LeftArrow] = TextKey.Left,
        [KeyCode.RightArrow] = TextKey.Right,
        [KeyCode.Home] = TextKey.Home,
        [KeyCode.End] = TextKey.End,
        [KeyCode.Delete] = TextKey.Delete,
    };

    private const float FirstRepeatSeconds = 0.4f, RepeatSeconds = 0.04f;

    private int _takenUntilFrame = -1;
    private float _repeatsAt;

    /// <summary>Keys are taken until the frame after they are let go.</summary>
    public bool AreTaken => Time.frameCount <= _takenUntilFrame;

    /// <summary>Escape is taken from when it goes down to cancel an edit, because the game's menu opens when it is let go.</summary>
    public bool EscapeIsTaken { get; private set; }

    public static bool AnyIsHeld()
    {
        IKeyboardProvider keyboard = InputManager.KeyboardProvider;
        return Keys.Any(keyboard.GetKeyIsPressed) || (keyboard.GetKeyIsPressed(Key.Control) && ControlKeys.Any(keyboard.GetKeyIsPressed));
    }

    /// <summary>Call this on every frame, so that it knows when keys are let go.</summary>
    /// <param name="session">The session whose amounts are typed.</param>
    public void Update(EditorSession? session)
    {
        if ((session is not null || AreTaken) && AnyIsHeld()) _takenUntilFrame = Time.frameCount + 1;
        if (Input.GetKeyDown(KeyCode.Escape)) EscapeIsTaken = session is not null;
        if (session is null) return;
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) UseClipboard(session);
        else
        {
            foreach (char c in Input.inputString)
            {
                if (c is '\r' or '\n') session.ApplyAmounts();
                else session.Type(c);
            }
        }
        foreach (var (key, textKey) in TextKeys)
            if (GoesDownOrRepeats(key)) session.Press(textKey, extend: shift);
        if (Input.GetKeyDown(KeyCode.Tab)) session.NextAmount(backwards: shift);
        if (Input.GetKeyDown(KeyCode.Escape)) session.Cancel();
    }

    private static void UseClipboard(EditorSession session)
    {
        if (Input.GetKeyDown(KeyCode.A)) session.Press(TextKey.SelectAll, extend: false);
        bool cuts = Input.GetKeyDown(KeyCode.X);
        if ((cuts || Input.GetKeyDown(KeyCode.C)) && session.SelectedText.Length > 0)
        {
            GUIUtility.systemCopyBuffer = session.SelectedText;
            if (cuts) session.Press(TextKey.Delete, extend: false);
        }
        if (!Input.GetKeyDown(KeyCode.V)) return;
        foreach (char c in GUIUtility.systemCopyBuffer) session.Type(c);
    }

    /// <summary>Repeats at short intervals while the key is held, as typed characters do.</summary>
    private bool GoesDownOrRepeats(KeyCode key)
    {
        if (Input.GetKeyDown(key))
        {
            _repeatsAt = Time.unscaledTime + FirstRepeatSeconds;
            return true;
        }
        if (!Input.GetKey(key) || Time.unscaledTime < _repeatsAt) return false;
        _repeatsAt = Time.unscaledTime + RepeatSeconds;
        return true;
    }
}
