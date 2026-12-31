using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

/// <summary>
/// Toolbar for editing bodies, with everything else that the editor shows on the screen. The game ships no UI Toolkit theme,
/// so the panel makes its own settings and styles its elements in code.
/// </summary>
internal sealed class BodyPanel : IDisposable
{
    // Below the game's compass strip, which runs along the top edge.
    private const float Top = 30;
    private const float BarGap = 4;
    private const float WidestBar = 800;
    private const int ReferenceHeight = 1080, ReferenceWidth = 1920;

    private static readonly PanelCommand[] BodyTools =
    [
        PanelCommand.Point, PanelCommand.Line, PanelCommand.Rectangle,
        PanelCommand.Deform, PanelCommand.Extrude, PanelCommand.Scale, PanelCommand.Rotate,
        PanelCommand.FlipFold, PanelCommand.MakeEdge,
    ];

    private readonly GameObject _host = new("HullShaper panel") { hideFlags = HideFlags.HideAndDontSave };
    private readonly PanelSettings _settings = CreateSettings();
    private readonly PanelActions _actions;
    private readonly CommandButtons _buttons;
    private readonly Tooltip _tooltip = new();
    private readonly VisualElement _root, _toolbar = new PanelBar(), _messageBox = new() { pickingMode = PickingMode.Ignore };
    private readonly VisualElement _bars, _spaceRightOfBars = Spacer();
    private readonly GameButtons _gameButtons = new();
    private readonly VisualElement _newBodyGroup, _importDivider = PanelElements.Divider();
    private readonly List<VisualElement> _bodyGroups = [];
    private readonly ImportBar _importBar;
    private readonly ProgressBar _progressBar;
    private readonly Label _message = new() { pickingMode = PickingMode.Ignore };
    private readonly SelectionBoxElement _selectionBox = new();

    public BodyPanel(PanelActions actions, Func<PanelCommand, string?> keyNameOf)
    {
        _actions = actions;
        _buttons = new CommandButtons(actions.Run, keyNameOf, _tooltip);
        _root = CreateRoot();
        var lists = new VisualElement { pickingMode = PickingMode.Ignore };
        BeamBar = new BeamBar(_buttons, _tooltip, lists, actions.PickMaterial, actions.SetFillThreshold);
        _importBar = new ImportBar(_buttons, _tooltip, lists, actions.ChooseModel, actions.SetImportOptions);
        _progressBar = new ProgressBar(_buttons);

        _newBodyGroup = PanelElements.Group("New", _buttons.AddIcon(PanelCommand.NewBody, PanelIcons.NewBody, "New body"));
        _toolbar.Add(_newBodyGroup);
        AddBodyGroup("Create",
            _buttons.AddIcon(PanelCommand.Point, PanelIcons.Point, "Point"),
            _buttons.AddIcon(PanelCommand.Line, PanelIcons.Line, "Line"),
            _buttons.AddIcon(PanelCommand.Rectangle, PanelIcons.Rectangle, "Rectangle"));
        AddBodyGroup("Modify",
            _buttons.AddIcon(PanelCommand.Deform, PanelIcons.Deform, "Deform"),
            _buttons.AddIcon(PanelCommand.Extrude, PanelIcons.Extrude, "Extrude"),
            _buttons.AddIcon(PanelCommand.Scale, PanelIcons.Scale, "Scale"),
            _buttons.AddIcon(PanelCommand.Rotate, PanelIcons.Rotate, "Rotate"));
        AddBodyGroup("Folds",
            _buttons.AddIcon(PanelCommand.FlipFold, PanelIcons.FlipFold, "Flip fold"),
            _buttons.AddIcon(PanelCommand.MakeEdge, PanelIcons.MakeEdge, "Make edge"));
        AddBodyGroup("Blocks",
            _buttons.AddIcon(PanelCommand.Beams, PanelIcons.Beams, "Fill with beams"));
        AddBodyGroup("Body",
            _buttons.AddIcon(PanelCommand.ToggleBody, PanelIcons.Shown, "Hide body"),
            _buttons.AddIcon(PanelCommand.RemoveBody, PanelIcons.RemoveBody, "Remove body"));
        _toolbar.Add(_importDivider);
        _toolbar.Add(PanelElements.Group("Model", _buttons.AddIcon(PanelCommand.Import, PanelIcons.Import, "Import model")));

        _messageBox.style.alignItems = Align.Center;
        _messageBox.style.backgroundColor = PanelTheme.Background;
        _messageBox.style.SetPadding(horizontal: 8, vertical: 3);
        _messageBox.style.SetRadius(4);
        _messageBox.style.maxWidth = WidestBar;
        _message.style.color = PanelTheme.Message;
        _messageBox.Add(_message);

        // Later elements are drawn in front of earlier ones.
        _root.Add(Amounts.Sides);
        _bars = CentredRow(Spacer(), Column(_toolbar, _importBar, BeamBar, _progressBar, _messageBox), _spaceRightOfBars);
        _root.Add(_bars);
        _root.Add(lists);
        _root.Add(_selectionBox);
        _root.Add(Amounts.Row);
        _root.Add(_tooltip.Element);
        Hide();
    }

    public BeamBar BeamBar { get; }
    public AmountOverlay Amounts { get; } = new();
    public string Message => _message.text;

    public void Show(PanelModel model)
    {
        bool isImporting = model.Import is not null;
        KeepBarsClearOfGameButtons();
        _toolbar.SetShown(true);
        _newBodyGroup.SetShown(!isImporting);
        _importDivider.SetShown(!isImporting);
        foreach (VisualElement group in _bodyGroups) group.SetShown(model.HasBody && !isImporting);

        foreach (PanelCommand tool in BodyTools)
            _buttons.SetLook(tool, !model.IsBodyShown ? ButtonLook.Disabled : tool == model.ActiveTool ? ButtonLook.Active : ButtonLook.Idle);
        _buttons.SetLook(PanelCommand.Beams, model.Beams is not null ? ButtonLook.Active : ButtonLook.Idle);
        _buttons.SetLook(PanelCommand.Import, isImporting ? ButtonLook.Active : ButtonLook.Idle);
        _buttons.SetLook(PanelCommand.RemoveBody, model.IsRemoveArmed ? ButtonLook.Warning : ButtonLook.Idle);
        _buttons.SetTip(PanelCommand.RemoveBody, model.IsRemoveArmed ? "Click again to remove" : model.HasSeveralBodies ? "Remove all bodies" : "Remove body");
        _buttons.SetIcon(PanelCommand.ToggleBody, model.IsBodyShown ? PanelIcons.Shown : PanelIcons.Hidden);
        _buttons.SetTip(PanelCommand.ToggleBody, (model.IsBodyShown ? "Hide " : "Show ") + (model.HasSeveralBodies ? "bodies" : "body"));

        _message.text = model.Message;
        _messageBox.SetShown(model.Message.Length > 0);
        _selectionBox.Show(model.Box);
        _importBar.Show(model.Import);
        BeamBar.Show(model.Beams);
        _progressBar.Show(model.Progress);
        _tooltip.Refresh();
    }

    public void Hide()
    {
        _toolbar.SetShown(false);
        _messageBox.SetShown(false);
        _selectionBox.Show(null);
        _importBar.Show(null);
        BeamBar.Show(null);
        _progressBar.Show(null);
        _tooltip.Hide();
        Amounts.Hide();
    }

    public void Click(PanelCommand command) => _actions.Run(command);

    public bool TakesClicksAt(Vector2 screen) => _root.panel?.Pick(_root.PanelPosition(screen)) is not null;

    public void CloseListsUnlessAt(Vector2 screen)
    {
        Vector2 inPanel = _root.PanelPosition(screen);
        BeamBar.MaterialList.CloseUnlessAt(inPanel);
        _importBar.CloseListsUnlessAt(inPanel);
    }

    public void Dispose()
    {
        UnityEngine.Object.Destroy(_host);
        UnityEngine.Object.Destroy(_settings);
    }

    private void KeepBarsClearOfGameButtons()
    {
        float width = _root.PanelPosition(new Vector2(Screen.width, 0)).x;
        Vector2 paintRow = _root.PanelPosition(_gameButtons.PaintRowBottomLeft());
        bool wouldOverlapPaint = (width + WidestBar) / 2 > paintRow.x;
        _bars.style.top = (wouldOverlapPaint ? Math.Max(Top, paintRow.y + BarGap) : Top) - BarGap;
        _spaceRightOfBars.style.minWidth = width - _root.PanelPosition(new Vector2(_gameButtons.LeftOfRowsBelowPaint(), 0)).x + BarGap;
    }

    private void AddBodyGroup(string caption, params VisualElement[] items)
    {
        VisualElement divider = PanelElements.Divider(), group = PanelElements.Group(caption, items);
        _bodyGroups.AddRange([divider, group]);
        _toolbar.Add(divider);
        _toolbar.Add(group);
    }

    private static VisualElement Column(params VisualElement[] bars)
    {
        var column = new VisualElement { pickingMode = PickingMode.Ignore };
        column.style.flexShrink = 0;
        column.style.alignItems = Align.Center;
        foreach (VisualElement bar in bars)
        {
            bar.style.marginTop = BarGap;
            column.Add(bar);
        }
        return column;
    }

    private static VisualElement CentredRow(VisualElement left, VisualElement middle, VisualElement right)
    {
        var row = new VisualElement { pickingMode = PickingMode.Ignore };
        row.style.position = Position.Absolute;
        row.style.left = row.style.right = 0;
        row.style.flexDirection = FlexDirection.Row;
        row.Add(left);
        row.Add(middle);
        row.Add(right);
        return row;
    }

    // Spacers of equal growth centre what is between them until one of them reaches its minimum width.
    private static VisualElement Spacer()
    {
        var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
        spacer.style.flexGrow = 1;
        spacer.style.flexBasis = 0;
        return spacer;
    }

    private VisualElement CreateRoot()
    {
        UnityEngine.Object.DontDestroyOnLoad(_host);
        _host.SetActive(false);
        var document = _host.AddComponent<UIDocument>();
        document.panelSettings = _settings;
        _host.SetActive(true);

        VisualElement root = document.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        root.style.unityFontDefinition = FontDefinition.FromFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        root.style.fontSize = 15;
        root.style.color = PanelTheme.Text;
        return root;
    }

    private static PanelSettings CreateSettings()
    {
        var settings = ScriptableObject.CreateInstance<PanelSettings>();
        settings.hideFlags = HideFlags.HideAndDontSave;
        settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        settings.referenceResolution = new Vector2Int(ReferenceWidth, ReferenceHeight);
        settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        settings.match = 1;
        settings.sortingOrder = 100;
        settings.themeStyleSheet = ScriptableObject.CreateInstance<ThemeStyleSheet>();
        return settings;
    }
}
