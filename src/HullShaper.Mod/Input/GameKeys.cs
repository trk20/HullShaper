using System;
using BrilliantSkies.Core.Constants;
using BrilliantSkies.Core.Unity;
using BrilliantSkies.PlayerProfiles;
using BrilliantSkies.Ui.Displayer;
using UnityEngine;

namespace HullShaper.Mod;

/// <summary>
/// The game's own keys, which are off while the editor uses the keyboard. They would otherwise move the build marker or
/// open menus. The game asks each time it reads a key, so it doesn't matter which of them updates first.
/// </summary>
internal sealed class GameKeys : IDisposable
{
    private readonly Func<bool> _gameTurnsKeysOff, _escapeOpensMenu;

    private GameKeys(Func<bool> gameTurnsKeysOff, Func<bool> escapeOpensMenu)
    {
        _gameTurnsKeysOff = gameTurnsKeysOff;
        _escapeOpensMenu = escapeOpensMenu;
    }

    public static GameKeys TurnOffWhile(Func<bool> editorUsesKeys, Func<bool> editorUsesEscape)
    {
        // The game sets its own check when it makes this singleton, which would replace the editor's.
        GuiDisplayer.GetSingleton();
        Func<bool> gameTurnsKeysOff = KeyboardCapture.Captured, escapeOpensMenu = KeyPressEvents._ESC.fnCondition;
        KeyboardCapture.Captured = () => gameTurnsKeysOff() || editorUsesKeys();
        KeyPressEvents._ESC.fnCondition = () => escapeOpensMenu() && !editorUsesEscape();
        return new GameKeys(gameTurnsKeysOff, escapeOpensMenu);
    }

    /// <summary>False while a menu or a text box has the keyboard.</summary>
    public bool ReachBuildMode => !Get.UserInput.UiOpen && !_gameTurnsKeysOff();

    /// <summary>Reads keys that build mode ignores while the mouse cursor is shown, so that the editor can act on them instead.</summary>
    public bool WentDownWhileIgnored(KeyInputsFtd key) =>
        !Get.UserInput.AllGameControlsEnabled && GUIUtility.keyboardControl == 0 && !_gameTurnsKeysOff()
        && FtdKeyMap.Instance.BoolIgnoringKeyboardCapture(key, KeyInputEventType.Down);

    public void Dispose()
    {
        KeyboardCapture.Captured = _gameTurnsKeysOff;
        KeyPressEvents._ESC.fnCondition = _escapeOpensMenu;
    }
}
