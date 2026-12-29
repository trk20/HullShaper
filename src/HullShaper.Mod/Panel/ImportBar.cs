using System;
using System.Collections.Generic;
using System.Linq;
using HullShaper.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal sealed class ImportBar : PanelBar
{
    private const double ShortestLength = 10;

    private static readonly IReadOnlyList<DropdownItem<ModelAxis>> Directions =
        [.. ((ModelAxis[])Enum.GetValues(typeof(ModelAxis))).Select(a => new DropdownItem<ModelAxis>(a, NameOf(a)))];

    private readonly CommandButtons _buttons;
    private readonly Action<ImportOptions> _setOptions;
    private readonly Dropdown<string> _files;
    private readonly Dropdown<ModelAxis> _forward, _up;
    private readonly PanelSlider _lengthSlider;
    private readonly Label _length = PanelElements.OptionValue(width: 56);
    private ImportOptions? _options;

    /// <param name="listLayer">Element that covers the panel, which open lists are placed in.</param>
    public ImportBar(CommandButtons buttons, Tooltip tooltip, VisualElement listLayer, Action<string> chooseModel, Action<ImportOptions> setOptions)
    {
        _buttons = buttons;
        _setOptions = setOptions;
        _files = new Dropdown<string>(listLayer, width: 220, chooseModel);
        _forward = new Dropdown<ModelAxis>(listLayer, width: 64, axis => Change(o => o.WithForward(axis)));
        _up = new Dropdown<ModelAxis>(listLayer, width: 64, axis => Change(o => o.WithUp(axis)));
        _lengthSlider = new PanelSlider(width: 140, minimum: ShortestLength, maximum: ModelFill.LongestOffered, step: 1, SliderScale.Logarithmic,
            length => Change(o => o with { Length = length }));
        VisualElement forward = PanelElements.Group("Forward", _forward.Button), up = PanelElements.Group("Up", _up.Button);
        VisualElement length = PanelElements.Group("Length", _lengthSlider, _length);
        tooltip.AddTo(forward, "Which way the model faces");
        tooltip.AddTo(up, "Which way is up on the model");
        tooltip.AddTo(length, "Front to back, in metres");

        Add(PanelElements.Group("Model", _files.Button, buttons.AddIcon(PanelCommand.OpenModelsFolder, PanelIcons.Folder, "Open models folder")));
        Add(PanelElements.Group("Import", buttons.AddText(PanelCommand.StartImport, "Import", "Load the model")));
        Add(PanelElements.Divider());
        Add(forward);
        Add(up);
        Add(PanelElements.Divider());
        Add(length);
    }

    public void Show(ImportBarModel? model)
    {
        this.SetShown(model is not null);
        _options = model?.Options;
        if (model is null)
        {
            CloseLists();
            return;
        }
        _files.Show(model.File ?? (model.Files.Count > 0 ? "Choose a model" : "No models"), swatch: null, [.. model.Files.Select(f => new DropdownItem<string>(f, f))]);
        _files.Button.SetEnabled(model.Files.Count > 0);
        _buttons.SetLook(PanelCommand.StartImport, model.CanStart ? ButtonLook.Idle : ButtonLook.Disabled);
        foreach (VisualElement option in new VisualElement[] { _forward.Button, _up.Button, _lengthSlider }) option.SetEnabled(model.Options is not null);
        if (model.Options is not { } options) return;
        _forward.Show(NameOf(options.Forward), swatch: null, Directions);
        _up.Show(NameOf(options.Up), swatch: null, Directions);
        _lengthSlider.Maximum = model.LongestLength ?? ModelFill.LongestOffered;
        _lengthSlider.Value = options.Length;
        _length.text = $"{options.Length:0} m";
    }

    public void CloseLists()
    {
        _files.Close();
        _forward.Close();
        _up.Close();
    }

    public void CloseListsUnlessAt(Vector2 panelPosition)
    {
        _files.CloseUnlessAt(panelPosition);
        _forward.CloseUnlessAt(panelPosition);
        _up.CloseUnlessAt(panelPosition);
    }

    private void Change(Func<ImportOptions, ImportOptions> change)
    {
        if (_options is { } options) _setOptions(change(options));
    }

    private static string NameOf(ModelAxis axis) => axis switch
    {
        ModelAxis.PlusX => "+X",
        ModelAxis.MinusX => "-X",
        ModelAxis.PlusY => "+Y",
        ModelAxis.MinusY => "-Y",
        ModelAxis.PlusZ => "+Z",
        ModelAxis.MinusZ => "-Z",
        _ => throw new ArgumentOutOfRangeException(nameof(axis)),
    };
}
