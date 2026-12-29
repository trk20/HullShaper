using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal sealed class ProgressBar : PanelBar
{
    private const float StageWidth = 260, TrackWidth = 220, TrackHeight = 8;

    private static readonly PanelCommand[] CancelCommands = [PanelCommand.CancelImport, PanelCommand.CancelPlacing];

    private readonly CommandButtons _buttons;
    private readonly Label _stage = new();
    private readonly VisualElement _fill = new();

    public ProgressBar(CommandButtons buttons)
    {
        _buttons = buttons;
        style.alignItems = Align.Center;

        _stage.style.width = StageWidth;
        _stage.style.marginLeft = 4;
        _stage.style.overflow = Overflow.Hidden;
        _stage.style.textOverflow = TextOverflow.Ellipsis;
        _stage.style.whiteSpace = WhiteSpace.NoWrap;

        var track = new VisualElement();
        track.style.width = TrackWidth;
        track.style.height = TrackHeight;
        track.style.marginLeft = track.style.marginRight = 8;
        track.style.backgroundColor = PanelTheme.Divider;
        track.style.overflow = Overflow.Hidden;
        track.style.SetRadius(TrackHeight / 2);
        _fill.style.height = Length.Percent(100);
        _fill.style.backgroundColor = PanelTheme.Active;
        track.Add(_fill);

        Add(_stage);
        Add(track);
        Add(buttons.AddText(PanelCommand.CancelImport, "Cancel", "Stop importing"));
        Add(buttons.AddText(PanelCommand.CancelPlacing, "Cancel", "Stop and undo"));
    }

    public void Show(ProgressModel? model)
    {
        this.SetShown(model is not null);
        if (model is null) return;
        _stage.text = model.Stage;
        _fill.style.width = Length.Percent((float)(100 * model.Fraction));
        foreach (PanelCommand cancel in CancelCommands) _buttons.SetShown(cancel, cancel == model.Cancel);
    }
}
