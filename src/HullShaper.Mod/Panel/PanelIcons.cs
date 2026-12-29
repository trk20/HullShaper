using static HullShaper.Mod.IconMark;

namespace HullShaper.Mod;

internal static class PanelIcons
{
    private const float EndRadius = 2.2f, CentreRadius = 2.6f;

    // Each lid is an arc through the eye's corners at (2, 10) and (18, 10).
    private static readonly IconMark
        UpperLid = Arc((10, 12.33f), 8.33f, 196.3f, 343.7f),
        LowerLid = Arc((10, 7.67f), 8.33f, 16.3f, 163.7f);

    public static readonly Icon NewBody = new(
        Outline((3, 7), (13, 7), (13, 17), (3, 17)),
        Stroke((3, 7), (7, 3), (17, 3), (17, 13), (13, 17)),
        Stroke((13, 7), (17, 3)),
        Stroke((8, 9.5f), (8, 14.5f)),
        Stroke((5.5f, 12), (10.5f, 12)));

    public static readonly Icon Import = new(
        Stroke((3, 12), (3, 17), (17, 17), (17, 12)),
        Stroke((10, 2), (10, 12)),
        Stroke((6, 8), (10, 12), (14, 8)));

    public static readonly Icon Folder = new(
        Outline((2, 5), (8, 5), (10, 7), (18, 7), (18, 16), (2, 16)));

    public static readonly Icon Point = new(
        Dot((10, 10), CentreRadius),
        Stroke((10, 2), (10, 6)),
        Stroke((10, 14), (10, 18)),
        Stroke((2, 10), (6, 10)),
        Stroke((14, 10), (18, 10)));

    public static readonly Icon Line = new(
        Stroke((4, 16), (16, 4)),
        Dot((4, 16), EndRadius),
        Dot((16, 4), EndRadius));

    public static readonly Icon Rectangle = new(
        Outline((3, 5), (17, 5), (17, 15), (3, 15)),
        Dot((3, 15), EndRadius),
        Dot((17, 5), EndRadius));

    public static readonly Icon Deform = new(
        Stroke((10, 2), (10, 18)),
        Stroke((2, 10), (18, 10)),
        Stroke((7, 5), (10, 2), (13, 5)),
        Stroke((7, 15), (10, 18), (13, 15)),
        Stroke((5, 7), (2, 10), (5, 13)),
        Stroke((15, 7), (18, 10), (15, 13)));

    public static readonly Icon Scale = new(
        Outline((2, 9), (11, 9), (11, 18), (2, 18)),
        Stroke((8, 12), (17, 3)),
        Stroke((12, 3), (17, 3), (17, 8)));

    public static readonly Icon Rotate = new(
        Arc((10, 10), 6.5f, -60, 210),
        Fill((9.75f, 2.87f), (14.75f, 1.37f), (13.75f, 6.87f)));

    public static readonly Icon Extrude = new(
        Outline((2, 16), (6, 12), (18, 12), (14, 16)),
        Stroke((10, 14), (10, 2.5f)),
        Stroke((6.5f, 6), (10, 2.5f), (13.5f, 6)));

    public static readonly Icon FlipFold = new(
        Outline((3, 3), (17, 3), (17, 17), (3, 17)),
        Stroke((3, 17), (17, 3)),
        Stroke((4.7f, 4.7f), (6.6f, 6.6f)),
        Stroke((9.2f, 9.2f), (11.1f, 11.1f)),
        Stroke((13.6f, 13.6f), (15.6f, 15.6f)));

    public static readonly Icon MakeEdge = new(
        Outline((3, 3), (17, 3), (17, 17), (3, 17)) with { LineWidth = 1 },
        Stroke((3, 17), (17, 3)) with { LineWidth = 2.6f },
        Dot((3, 17), EndRadius),
        Dot((17, 3), EndRadius));

    public static readonly Icon Beams = new(
        Outline((2, 3), (18, 3), (18, 7), (2, 7)),
        Stroke((12, 3), (12, 7)),
        Outline((2, 8.5f), (18, 8.5f), (18, 12.5f), (2, 12.5f)),
        Stroke((7, 8.5f), (7, 12.5f)),
        Outline((2, 14), (18, 14), (18, 18), (2, 18)),
        Stroke((14, 14), (14, 18)));

    public static readonly Icon Shown = new(UpperLid, LowerLid, Dot((10, 10), CentreRadius));

    public static readonly Icon Hidden = new(UpperLid, LowerLid, Stroke((3, 17), (17, 3)));

    public static readonly Icon RemoveBody = new(
        Stroke((3, 5), (17, 5)),
        Stroke((8, 5), (8, 3), (12, 3), (12, 5)),
        Stroke((5, 5), (6, 17), (14, 17), (15, 5)),
        Stroke((8.5f, 8), (8.5f, 14)),
        Stroke((11.5f, 8), (11.5f, 14)));

    public static readonly Icon
        Across = BoxWithArrow((3, 13), (11, 13)),
        Up = BoxWithArrow((7, 17), (7, 9)),
        ForeAndAft = BoxWithArrow((5, 15), (15, 5));

    public static readonly Icon Caret = new(Fill((6, 8), (14, 8), (10, 13)));

    private static Icon BoxWithArrow((float X, float Y) from, (float X, float Y) to) => new(
        Outline((2, 8), (12, 8), (12, 18), (2, 18)) with { LineWidth = 1, Opacity = 0.35f },
        Stroke((2, 8), (8, 2), (18, 2), (18, 12), (12, 18)) with { LineWidth = 1, Opacity = 0.35f },
        Stroke((12, 8), (18, 2)) with { LineWidth = 1, Opacity = 0.35f },
        Stroke(from, to) with { LineWidth = 2 },
        Arrowhead(from, to),
        Arrowhead(to, from));
}
