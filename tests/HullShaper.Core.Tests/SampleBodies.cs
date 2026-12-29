using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

/// <summary>Bodies with bent, many-cornered and concave faces, for checks that must hold for every body. All are symmetric about x = 0.</summary>
public static class SampleBodies
{
    private static readonly Dictionary<string, Func<BodyMesh>> ByName = new()
    {
        ["tapered bow"] = TaperedBow,
        ["stem"] = Stem,
        ["forked bow"] = ForkedBow,
        ["ridged deck"] = RidgedDeck,
        ["flared side"] = FlaredSide,
        ["tunnel"] = Tunnel,
        ["sectioned body"] = SectionedBody,
    };

    public static IEnumerable<string> Names() => ByName.Keys;

    internal static BodyMesh Named(string name) => ByName[name]();

    /// <summary>Box whose front is drawn out into a smaller section, with a point pulled forward on the section's top edge.</summary>
    internal static BodyMesh TaperedBow()
    {
        BodyMesh box = Box(new Vec3(-2.5, 0, 0), new Vec3(2.5, 5, 5));
        BodyMesh longer = Applied(box.Extrude([Facing(box, Forward)], new Vec3(0, 0, 3)));
        BodyMesh raised = Applied(longer.Move([VertexAt(longer, new Vec3(2.5, 0, 8))], new Vec3(-1, 1, 0)));
        BodyMesh tapered = Applied(raised.Move([VertexAt(raised, new Vec3(2.5, 5, 8))], new Vec3(-1, -1, 0)));
        BodyMesh drawn = Applied(tapered.Draw(Facing(tapered, Forward), Shape.Point(new Vec3(0, 4, 8))));
        return Applied(drawn.Move([VertexAt(drawn, new Vec3(0, 4, 8))], new Vec3(0, 0, 1)));
    }

    /// <summary>Box with a line down the middle of its front pulled forward.</summary>
    internal static BodyMesh Stem()
    {
        Vec3 top = new(0, 4, 5), foot = new(0, 2, 5);
        BodyMesh box = Box();
        BodyMesh drawn = Applied(box.Draw(Facing(box, Forward), Shape.Line([top, foot])));
        return Applied(drawn.Move([VertexAt(drawn, top), VertexAt(drawn, foot)], new Vec3(0, 0, 1)));
    }

    /// <summary>Body with two tapered prongs at the front and a pointed notch between them.</summary>
    internal static BodyMesh ForkedBow()
    {
        BodyMesh mesh = Box(new Vec3(-6, 0, 0), new Vec3(6, 4, 8));
        var (drawn, middle) = WithRectangle(mesh, Facing(mesh, Forward), new Vec3(-2, 0, 8), new Vec3(2, 4, 8));
        BodyMesh split = Applied(drawn.Draw(middle, Shape.Line([new Vec3(0, 0, 8), new Vec3(0, 4, 8)])));
        BodyMesh notched = Applied(split.Move([VertexAt(split, new Vec3(0, 0, 8)), VertexAt(split, new Vec3(0, 4, 8))], new Vec3(0, 0, -4)));
        BodyMesh forked = Applied(notched.Extrude([Facing(notched, Forward, p => p.X >= 2)], new Vec3(0, 0, 4)));
        return Applied(forked.Move([VertexAt(forked, new Vec3(6, 0, 12))], new Vec3(-2, 1, 0)));
    }

    /// <summary>Box with a line pulled up on each side of its deck, and a corner of the bow pulled in.</summary>
    internal static BodyMesh RidgedDeck()
    {
        Vec3 aft = new(1, 4, 1), fore = new(1, 4, 4);
        BodyMesh box = Box();
        BodyMesh drawn = Applied(Applied(box.Sketch(Facing(box, Up), Shape.Line([aft, fore]))).ResolveSketches([aft]));
        BodyMesh ridged = Applied(drawn.Move([VertexAt(drawn, aft), VertexAt(drawn, fore)], Up));
        return Applied(ridged.Move([VertexAt(ridged, new Vec3(2, 0, 5))], Port));
    }

    /// <summary>Box with a point on the bottom edge of its side pulled out, so that the side is a bent face with five corners.</summary>
    internal static BodyMesh FlaredSide()
    {
        var onEdge = new Vec3(2, 0, 2);
        BodyMesh box = Box();
        BodyMesh drawn = Applied(box.Draw(Facing(box, Starboard), Shape.Point(onEdge)));
        return Applied(drawn.Move([VertexAt(drawn, onEdge)], Starboard));
    }

    /// <summary>Box with a rectangular hole through it from side to side.</summary>
    internal static BodyMesh Tunnel()
    {
        BodyMesh box = Box(new Vec3(-3, 0, 0), new Vec3(3, 6, 8));
        var (drawn, rectangle) = WithRectangle(box, Facing(box, Starboard), new Vec3(3, 2, 2), new Vec3(3, 4, 6));
        return Applied(drawn.Extrude([rectangle], new Vec3(-3, 0, 0)));
    }

    /// <summary>
    /// Body 12 wide, 3 high and 15 long, extruded forward in three sections of 5. A rectangle 7 wide is drawn on the bow,
    /// and a rectangle 5 wide inside that.
    /// </summary>
    internal static BodyMesh SectionedBody()
    {
        BodyMesh mesh = Sections(Centreline);
        var (outer, middle) = WithRectangle(mesh, Facing(mesh, Forward), new Vec3(-3.5, 0, 15), new Vec3(3.5, 3, 15));
        return WithRectangle(outer, middle, new Vec3(-2.5, 0, 15), new Vec3(2.5, 3, 15)).Drawn;
    }

    /// <summary>Body 12 wide, 3 high and 15 long, extruded forward in three sections of 5.</summary>
    internal static BodyMesh Sections(Symmetry symmetry)
    {
        BodyMesh mesh = Box(new Vec3(-6, 0, 0), new Vec3(6, 3, 5), symmetry);
        for (int i = 0; i < 2; i++) mesh = Applied(mesh.Extrude([Facing(mesh, Forward)], new Vec3(0, 0, 5)));
        return mesh;
    }
}
