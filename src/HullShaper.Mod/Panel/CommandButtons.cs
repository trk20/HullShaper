using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal enum ButtonLook
{
    Idle,
    Active,
    Warning,
    Disabled,
}

/// <summary>Buttons that run the panel's commands, each with a tip that names the command and its key.</summary>
internal sealed class CommandButtons(Action<PanelCommand> run, Func<PanelCommand, string?> keyNameOf, Tooltip tooltip)
{
    private const float IconScale = 1.2f, TextButtonWidth = 62;

    private readonly Dictionary<PanelCommand, Button> _buttons = [];
    private readonly Dictionary<PanelCommand, string> _tips = [];

    public Button AddIcon(PanelCommand command, Icon icon, string tip)
    {
        Button button = Add(command, tip, minWidth: PanelTheme.ButtonHeight + 4);
        button.style.paddingLeft = button.style.paddingRight = 0;
        button.style.alignItems = Align.Center;
        button.style.justifyContent = Justify.Center;
        button.Add(new IconElement(icon, PanelTheme.Text, IconScale));
        return button;
    }

    public Button AddText(PanelCommand command, string text, string tip)
    {
        Button button = Add(command, tip, minWidth: text.Length == 1 ? PanelTheme.ButtonHeight : TextButtonWidth);
        button.text = text;
        return button;
    }

    public void SetLook(PanelCommand command, ButtonLook look)
    {
        Button button = _buttons[command];
        bool isEnabled = look != ButtonLook.Disabled;
        button.SetEnabled(isEnabled);
        button.style.opacity = isEnabled ? 1f : 0.4f;
        button.style.backgroundColor = look switch
        {
            ButtonLook.Active => PanelTheme.Active,
            ButtonLook.Warning => PanelTheme.Warning,
            _ => PanelTheme.Button,
        };
    }

    public void SetShown(PanelCommand command, bool isShown) => _buttons[command].SetShown(isShown);

    public void SetTip(PanelCommand command, string tip) => _tips[command] = tip;

    public void SetIcon(PanelCommand command, Icon icon) => _buttons[command].Q<IconElement>().Icon = icon;

    private Button Add(PanelCommand command, string tip, float minWidth)
    {
        Button button = PanelElements.Button(() => run(command), minWidth);
        _buttons[command] = button;
        _tips[command] = tip;
        tooltip.AddTo(button, () => keyNameOf(command) is { } key ? $"{_tips[command]} ({key})" : _tips[command]);
        return button;
    }
}
