using System;
using System.Collections.Generic;
using System.Linq;
using HullShaper.Core;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal sealed class BeamBar : PanelBar
{
    private static readonly IReadOnlyList<DropdownItem<BeamMaterial>> Materials = [.. BeamMaterial.All.Select(m => new DropdownItem<BeamMaterial>(m, m.Name, m.Colour))];

    private static readonly IReadOnlyList<(PanelCommand Command, Axis Direction)> Directions =
        [(PanelCommand.BeamsAcross, Axis.X), (PanelCommand.BeamsUp, Axis.Y), (PanelCommand.BeamsForeAndAft, Axis.Z)];

    private readonly CommandButtons _buttons;
    private readonly PanelSlider _fillSlider;
    private readonly Label _fill = PanelElements.OptionValue(width: 44), _thickness = PanelElements.OptionValue(width: 64);

    /// <param name="listLayer">Element that covers the panel, which open lists are placed in.</param>
    public BeamBar(CommandButtons buttons, Tooltip tooltip, VisualElement listLayer, Action<BeamMaterial> pickMaterial, Action<double> setFillThreshold)
    {
        _buttons = buttons;
        MaterialList = new Dropdown<BeamMaterial>(listLayer, width: 150, pickMaterial);
        _fillSlider = new PanelSlider(width: 120, minimum: BeamOptions.LeastFill, maximum: 1, step: 0.05, SliderScale.Linear, setFillThreshold);
        VisualElement fill = PanelElements.Group("Required volume", _fillSlider, _fill);
        tooltip.AddTo(fill, "How full a block must be to be placed");

        Add(PanelElements.Group("Material", MaterialList.Button));
        Add(PanelElements.Divider());
        Add(fill);
        Add(PanelElements.Divider());
        Add(PanelElements.Group("Thickness",
            buttons.AddText(PanelCommand.ShellThinner, "-", "Thinner"),
            _thickness,
            buttons.AddText(PanelCommand.ShellThicker, "+", "Thicker")));
        Add(PanelElements.Divider());
        Add(PanelElements.Group("Beams run",
            buttons.AddIcon(PanelCommand.BeamsAcross, PanelIcons.Across, "Across"),
            buttons.AddIcon(PanelCommand.BeamsUp, PanelIcons.Up, "Up"),
            buttons.AddIcon(PanelCommand.BeamsForeAndAft, PanelIcons.ForeAndAft, "Fore and aft")));
        Add(PanelElements.Divider());
        Add(PanelElements.Group("Blocks",
            buttons.AddText(PanelCommand.PlaceBeams, "Place", "Place on the vehicle"),
            buttons.AddText(PanelCommand.MakePrefab, "Prefab", "Hold as a prefab")));
    }

    public Dropdown<BeamMaterial> MaterialList { get; }

    public void Show(BeamBarModel? model)
    {
        this.SetShown(model is not null);
        if (model is null)
        {
            MaterialList.Close();
            return;
        }
        MaterialList.Show(model.Material.Name, model.Material.Colour, Materials);
        _fill.text = $"{model.FillThreshold * 100:0}%";
        _fillSlider.Value = model.FillThreshold;
        _thickness.text = model.ShellThickness switch
        {
            null => "Solid",
            1 => "1 block",
            { } blocks => $"{blocks} blocks",
        };
        _buttons.SetLook(PanelCommand.ShellThinner, model.ShellThickness is 1 ? ButtonLook.Disabled : ButtonLook.Idle);
        _buttons.SetLook(PanelCommand.ShellThicker, model.ShellThickness is null ? ButtonLook.Disabled : ButtonLook.Idle);
        foreach (var (command, direction) in Directions) _buttons.SetLook(command, direction == model.Direction ? ButtonLook.Active : ButtonLook.Idle);
        _buttons.SetLook(PanelCommand.PlaceBeams, model.CanPlace ? ButtonLook.Idle : ButtonLook.Disabled);
        _buttons.SetLook(PanelCommand.MakePrefab, model.CanPlace ? ButtonLook.Idle : ButtonLook.Disabled);
    }
}
