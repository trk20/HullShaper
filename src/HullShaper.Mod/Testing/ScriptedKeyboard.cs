using System.Collections.Generic;
using InControl;

namespace HullShaper.Mod.Testing;

/// <summary>Keyboard that the scenario holds keys on. Everything else comes from the real keyboard's provider.</summary>
internal sealed class ScriptedKeyboard(IKeyboardProvider real) : IKeyboardProvider
{
    public IReadOnlyCollection<Key> Held { get; set; } = [];

    public static ScriptedKeyboard Install()
    {
        if (InputManager.KeyboardProvider is ScriptedKeyboard installed) return installed;
        var keyboard = new ScriptedKeyboard(InputManager.KeyboardProvider);
        InputManager.KeyboardProvider = keyboard;
        return keyboard;
    }

    public void Setup() => real.Setup();
    public void Reset() => real.Reset();
    public void Update() => real.Update();
    public bool AnyKeyIsPressed() => Held.Count > 0;
    public string GetNameForKey(Key control) => real.GetNameForKey(control);
    public bool TryConvertUnityKey(int defKey, out Key o) => real.TryConvertUnityKey(defKey, out o);

    public bool GetKeyIsPressed(Key control) => control switch
    {
        Key.Shift => IsHeld(Key.LeftShift) || IsHeld(Key.RightShift),
        Key.Control => IsHeld(Key.LeftControl) || IsHeld(Key.RightControl),
        Key.Alt => IsHeld(Key.LeftAlt) || IsHeld(Key.RightAlt),
        _ => IsHeld(control),
    };

    private bool IsHeld(Key key)
    {
        foreach (Key held in Held)
            if (held == key) return true;
        return false;
    }
}
