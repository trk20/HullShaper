using BrilliantSkies.Ui.Consoles;
using BrilliantSkies.Ui.Consoles.Examples;
using BrilliantSkies.Ui.Tips;
using Ui.Consoles.Examples;

namespace HullShaper.Mod;

internal sealed class BodyKeysScreen : KeyMappingUi<BodyKey>
{
    private BodyKeysScreen(ConsoleWindow window) : base(window, BodyKeyMap.Instance) =>
        Name = new Content("Hull Shaper keys", new ToolTip("Change the key mapping for shaping bodies."));

    public static void AddToOptionsMenu() => FtdOptionsMenuUi.ExtraScreens.Add(window => new BodyKeysScreen(window));

    protected override void BuildInitialOptionalInfo() { }
}
