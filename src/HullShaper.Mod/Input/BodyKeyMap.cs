using System.Linq;
using BrilliantSkies.Localisation;
using BrilliantSkies.PlayerProfiles;
using InControl;

namespace HullShaper.Mod;

/// <summary>
/// Actions of the body editor that the player can bind to keys. Bindings are saved by these names, so renaming an action
/// loses the player's binding for it.
/// </summary>
public enum BodyKey
{
    AddToSelection,
    FineSnap,
    NoSnap,
    Point,
    Line,
    Rectangle,
    Deform,
    Extrude,
    Scale,
    Rotate,
    FlipFold,
    MakeEdge,
    Beams,
    ToggleBody,
    NumberOfKeys,
}

/// <summary>The body editor's key bindings, saved in the player's profile beside the game's own.</summary>
public sealed class BodyKeyMap() : KeyMap<BodyKey>(BodyKey.NumberOfKeys)
{
    public static BodyKeyMap Instance => ProfileManager.Instance.GetModule<BodyKeyMap>();

    protected override string FilenameAndExtension => "profile.keymappinghullshaper";

    public override ModuleType ModuleType => ModuleType.Options;

    protected override int IdToInt(BodyKey id) => (int)id;

    /// <summary>Works even while the game's own keys are turned off.</summary>
    public bool WentDown(BodyKey key) => BoolIgnoringKeyboardCapture(key, KeyInputEventType.Down);

    /// <summary>Works even while the game's own keys are turned off.</summary>
    public bool IsHeld(BodyKey key) => BoolIgnoringKeyboardCapture(key, KeyInputEventType.Held);

    public string? NameOf(BodyKey key) => this[key].Bindings.FirstOrDefault()?.Describe(nameOnly: true);

    protected override void FillAllVolatileData()
    {
        KeyAndEng pointer = Category("Selecting and dragging"), tools = Category("Tools");
        Hold(BodyKey.AddToSelection, "Add to selection", "add to the selection, or take away from it, when clicking.", Key.Control);
        Hold(BodyKey.FineSnap, "Fine snap", "snap to finer steps while dragging or drawing.", Key.Shift);
        Hold(BodyKey.NoSnap, "No snap", "drag or draw without snapping.", Key.Control);
        Press(BodyKey.Point, "Point", "draw points.", Key.P);
        Press(BodyKey.Line, "Line", "draw lines.", Key.L);
        Press(BodyKey.Rectangle, "Rectangle", "draw rectangles.", Key.R);
        Press(BodyKey.Deform, "Deform", "move the selection.", Key.M);
        Press(BodyKey.Extrude, "Extrude", "extrude the selected faces.", Key.E);
        Press(BodyKey.Scale, "Scale", "scale the selection.", Key.K);
        Press(BodyKey.Rotate, "Rotate", "rotate the selection.", Key.O);
        Press(BodyKey.FlipFold, "Flip fold", "fold the selected faces another way.");
        Press(BodyKey.MakeEdge, "Make edge", "turn the selected fold lines into edges.");
        Press(BodyKey.Beams, "Fill with beams", "preview the beams that fill the body.");
        Press(BodyKey.ToggleBody, "Show or hide body", "show or hide the body.", Key.H);

        void Hold(BodyKey key, string name, string tip, Key bound) => SetVolatile(key, ModifierAllows.AllowUnnecessary, name, tip, pointer, Q(bound));
        void Press(BodyKey key, string name, string tip, params Key[] bound) => SetVolatile(key, name, tip, tools, bound.Length == 0 ? [] : [Q(bound)]);
    }

    private static KeyAndEng Category(string name) => new("", name, "");
}
