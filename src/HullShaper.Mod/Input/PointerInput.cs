using HullShaper.Core;

namespace HullShaper.Mod;

/// <summary>Passes what the pointer does to an editor session, or to the number field under it.</summary>
internal sealed class PointerInput(BodyPanel panel)
{
    private int? _selectingIn;

    public void Apply(PointerFrame pointer, EditorSession session, IView view)
    {
        if (pointer.LeftWentUp)
        {
            _selectingIn = null;
            session.PointerReleased(view);
        }
        if (_selectingIn is { } field && pointer.LeftIsHeld)
        {
            if (panel.Amounts.PositionIn(field, pointer.At) is { } position) session.PlaceCaret(field, position, extend: true);
            return;
        }
        if (!session.IsDragging && session.Box is null && panel.TakesClicksAt(pointer.At)) return;
        session.PointerMoved(view, UnityView.ToScreenPoint(pointer.At), pointer.Snapping);
        if (pointer.LeftWentDown) Press(pointer, session, view);
        if (pointer.RightWentDown) session.Cancel();
    }

    private void Press(PointerFrame pointer, EditorSession session, IView view)
    {
        ScreenPoint at = UnityView.ToScreenPoint(pointer.At);
        // A click places the shape being drawn unless its size is being typed, even if a field has got in the way.
        bool canClickAmounts = session.IsTyping || !session.IsToolActive;
        if (canClickAmounts && panel.Amounts.AmountAt(pointer.At) is var (field, position)) PressAmount(session, field, position, pointer.IsDoubleClick);
        else if (pointer.IsDoubleClick && !session.IsToolActive) session.PointerDoubleClicked(view, at, pointer.AddsToSelection);
        else session.PointerPressed(view, at, toggle: pointer.AddsToSelection, pointer.Snapping);
    }

    private void PressAmount(EditorSession session, int field, int position, bool isDoubleClick)
    {
        if (isDoubleClick)
        {
            session.SelectAmount(field);
            return;
        }
        session.PlaceCaret(field, position, extend: false);
        _selectingIn = field;
    }
}
