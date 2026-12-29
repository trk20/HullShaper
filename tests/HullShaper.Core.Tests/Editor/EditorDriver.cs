namespace HullShaper.Core.Tests;

/// <summary>Editor session used through a mouse and a camera, as a player would.</summary>
internal sealed class EditorDriver
{
    private const double PixelsToArrow = 80;

    private readonly PerspectiveView _view;

    public EditorDriver(BodyMesh mesh, PerspectiveView view)
    {
        _view = view;
        Document = new TestDocument(mesh);
        Session = new EditorSession(Document);
    }

    public TestDocument Document { get; }
    public EditorSession Session { get; }
    public BodyMesh Mesh => Session.Mesh;
    public Vec3 CameraPosition => _view.CameraPosition;

    /// <summary>The number fields as they are shown, such as "X 3 m".</summary>
    public IEnumerable<string> Amounts => Session.Amounts.Select(a => a.ToString());

    public EditorOverlay Overlay => Session.BuildOverlay(_view);

    public ScreenPoint OnScreen(Vec3 p) => _view.ToScreen(p) ?? throw new ArgumentException($"{p} is behind the camera");

    public void PointAt(Vec3 p, SnapStep snapping = SnapStep.Blocks) => PointAt(OnScreen(p), snapping);

    public void PointAt(ScreenPoint p, SnapStep snapping = SnapStep.Blocks) => Session.PointerMoved(_view, p, snapping);

    public void Press(Vec3 at, SnapStep snapping = SnapStep.Blocks) => Press(OnScreen(at), snapping);

    public void Press(ScreenPoint at, SnapStep snapping = SnapStep.Blocks)
    {
        PointAt(at, snapping);
        Session.PointerPressed(_view, at, toggle: false, snapping);
    }

    public void Release() => Session.PointerReleased(_view);

    public void Click(Vec3 at, SnapStep snapping = SnapStep.Blocks)
    {
        Press(at, snapping);
        Release();
    }

    public void DoubleClick(Vec3 at) => Session.PointerDoubleClicked(_view, OnScreen(at), add: false);

    public void Drag(Vec3 from, Vec3 to, SnapStep snapping = SnapStep.Blocks) => Drag(OnScreen(from), OnScreen(to), snapping);

    public void Drag(ScreenPoint from, ScreenPoint to, SnapStep snapping = SnapStep.Blocks)
    {
        Press(from, snapping);
        PointAt(to, snapping);
        Release();
    }

    /// <summary>Point on the gizmo's arrow along an axis.</summary>
    /// <param name="side">1 if the arrow points along the axis, or -1 if it points against it.</param>
    public Vec3 OnArrow(Vec3 pivot, Axis axis, int side = 1) => PixelsFrom(pivot, axis, side * PixelsToArrow);

    /// <summary>The point that is a number of pixels along an axis from another.</summary>
    public Vec3 PixelsFrom(Vec3 p, Axis axis, double pixels) => p + Vec3.Zero.With(axis, pixels * _view.PixelSize(p));

    public void DragArrow(Vec3 pivot, Axis axis, double distance, SnapStep snapping = SnapStep.Blocks, int side = 1)
    {
        HoldArrow(pivot, axis, distance, snapping, side);
        Release();
    }

    /// <summary>Drag the arrow without letting go of it.</summary>
    public void HoldArrow(Vec3 pivot, Axis axis, double distance, SnapStep snapping = SnapStep.Blocks, int side = 1)
    {
        Vec3 grip = OnArrow(pivot, axis, side);
        Press(grip, snapping);
        PointAt(grip + Vec3.Zero.With(axis, distance), snapping);
    }

    public void Type(string text)
    {
        foreach (char c in text) Session.Type(c);
    }

    /// <summary>Type each text into the next number field, starting from the current one.</summary>
    public void TypeInEach(string first, params string[] rest)
    {
        Type(first);
        foreach (string text in rest)
        {
            Session.NextAmount(backwards: false);
            Type(text);
        }
    }

    public void Press(params TextKey[] keys)
    {
        foreach (TextKey key in keys) Session.Press(key, extend: false);
    }
}
