using UnityEngine;
using UnityEngine.UIElements;

namespace HullShaper.Mod;

internal static class ElementExtensions
{
    public static void SetShown(this VisualElement element, bool isShown) =>
        element.style.display = isShown ? DisplayStyle.Flex : DisplayStyle.None;

    public static void SetPosition(this VisualElement element, Vector2 at)
    {
        element.style.left = at.x;
        element.style.top = at.y;
    }

    public static void SetRadius(this IStyle style, float radius) =>
        style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = radius;

    public static void SetBorderWidth(this IStyle style, float width) =>
        style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = width;

    public static void SetBorderColour(this IStyle style, Color colour) =>
        style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = colour;

    public static void SetPadding(this IStyle style, float horizontal, float vertical)
    {
        style.paddingLeft = style.paddingRight = horizontal;
        style.paddingTop = style.paddingBottom = vertical;
    }

    public static void SetMargin(this IStyle style, float horizontal, float vertical)
    {
        style.marginLeft = style.marginRight = horizontal;
        style.marginTop = style.marginBottom = vertical;
    }

    /// <summary>Position in the element's panel of a Unity screen position, which has y running up.</summary>
    public static Vector2 PanelPosition(this VisualElement element, Vector2 screen) =>
        element.panel is { } panel ? RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y)) : screen;

    /// <summary>Unity screen position of a position in the element's panel.</summary>
    public static Vector2 ScreenPosition(this VisualElement element, Vector2 inPanel)
    {
        Vector2 bottomRight = element.PanelPosition(new Vector2(Screen.width, 0));
        return new Vector2(inPanel.x * Screen.width / bottomRight.x, Screen.height - inPanel.y * Screen.height / bottomRight.y);
    }
}
