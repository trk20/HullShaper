using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal class PanelBar : VisualElement
{
    public PanelBar()
    {
        style.flexDirection = FlexDirection.Row;
        style.backgroundColor = PanelTheme.Background;
        style.paddingLeft = style.paddingRight = 6;
        style.paddingTop = 5;
        style.paddingBottom = 3;
        style.SetRadius(5);
    }
}
