using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class JoiningTests
{
    [Test]
    [Arguments(6.0, 8.0)]
    [Arguments(6.0, 10.0)]
    [Arguments(5.0, 8.0)]
    public void Extruding_the_end_of_a_U_to_or_past_its_other_arm_closes_it_into_an_O(double lowerEdgeOnOtherArm, double distance)
    {
        BodyMesh u = WithEnd(WithEnd(U(), -1, 6), 1, lowerEdgeOnOtherArm);

        BodyMesh ring = Applied(u.Extrude([End(u, -1, 6)], new Vec3(0, 0, distance)));

        ring.Volume().ShouldBe(u.Volume() + 4 * 2 * 8, 1e-9);
        HolesThrough(ring).ShouldBe(1);
    }

    [Test]
    [Arguments(4.0)]
    [Arguments(5.0)]
    public void Moving_the_end_of_a_U_onto_its_other_arm_closes_it_into_an_O(double distance)
    {
        BodyMesh u = WithEnd(U(), -1, 6);
        BodyMesh reaching = Applied(u.Extrude([End(u, -1, 6)], new Vec3(0, 0, 4)));
        int end = Facing(reaching, Forward, p => p.Z == 0);

        BodyMesh ring = Applied(reaching.Move(reaching.Faces[end].Loop, new Vec3(0, 0, distance)));

        ring.Volume().ShouldBe(u.Volume() + 4 * 2 * 8, 1e-9);
        HolesThrough(ring).ShouldBe(1);
    }

    [Test]
    public void A_pillar_that_overhangs_the_edge_it_lands_on_joins_where_they_overlap()
    {
        BodyMesh channel = Channel();
        BodyMesh longer = Applied(channel.Extrude([Facing(channel, Aft, p => p is { Z: 0, Y: <= 2 })], new Vec3(0, 0, 3)));
        var (drawn, pillar) = WithRectangle(longer, Roof(longer), new Vec3(-1, 6, 2), new Vec3(1, 6, 4));

        BodyMesh joined = Applied(drawn.Extrude([pillar], new Vec3(0, -5, 0)));

        joined.Volume().ShouldBe(longer.Volume() + 2 * 2 * 4, 1e-9);
        HolesThrough(joined).ShouldBe(1);
    }

    [Test]
    public void A_pillar_that_reaches_a_sloped_floor_takes_the_slope_and_stops_there()
    {
        BodyMesh channel = Channel();
        int[] front = [.. channel.Vertices.Where(v => v.Value is { Y: 2, Z: 0 }).Select(v => v.Key)];
        BodyMesh sloped = Applied(channel.Move(front, Up));
        var (drawn, pillar) = WithRectangle(sloped, Roof(sloped), new Vec3(-1, 6, 2), new Vec3(1, 6, 4));

        drawn.Extrude([pillar], new Vec3(0, -3.3, 0)).Refusal.ShouldBe(Refusal.PassesThroughBody);
        // The floor falls from y = 3 at z = 0 to y = 2 at z = 8, so it is at 2.625 under the middle of the pillar.
        Applied(drawn.Extrude([pillar], new Vec3(0, -5, 0))).Volume().ShouldBe(sloped.Volume() + 2 * 2 * (6 - 2.625), 1e-6);
    }

    [Test]
    public void A_bulkhead_raised_to_the_roof_splits_the_wall_behind_it_in_two()
    {
        BodyMesh channel = Channel();
        var (drawn, bulkhead) = WithRectangle(channel, Facing(channel, Up, p => p.Y == 2), new Vec3(-1, 2, 0), new Vec3(1, 2, 8));

        BodyMesh joined = Applied(drawn.Extrude([bulkhead], new Vec3(0, 4, 0)));

        joined.Volume().ShouldBe(channel.Volume() + 2 * 8 * 4, 1e-9);
        FacesFacing(joined, Aft).Count(f => Corners(joined, f).All(p => p.Z == 8)).ShouldBe(2);
    }

    [Test]
    public void Pillars_on_both_sides_of_the_mirror_plane_join_a_floor_that_spans_it()
    {
        BodyMesh channel = Channel();
        Vec3[] line = [new(3, 6, 0), new(3, 6, 8)];
        BodyMesh strips = Applied(Applied(channel.Sketch(Roof(channel), Shape.Line(line))).ResolveSketches(line));
        BodyMesh lowered = Applied(strips.Extrude([Facing(strips, Down, p => p.Y == 6 && p.X >= 3)], Down));
        var (drawn, pillar) = WithRectangle(lowered, Facing(lowered, Down, p => p.Y == 5 && p.X >= 3), new Vec3(4, 5, 2), new Vec3(5, 5, 5));

        BodyMesh joined = Applied(drawn.Extrude([pillar], new Vec3(0, -4, 0)));

        joined.Volume().ShouldBe(drawn.Volume() + 2 * (1 * 3 * 3), 1e-9);
        HolesThrough(joined).ShouldBe(2);
    }

    /// <summary>U seen from the side: a base 12 long and 2 high with an arm 2 long at each end, all 4 wide and 8 high.</summary>
    private static BodyMesh U()
    {
        BodyMesh block = Box(new Vec3(-2, 0, -6), new Vec3(2, 8, 6));
        var (drawn, middle) = WithRectangle(block, Facing(block, Up), new Vec3(-2, 8, -4), new Vec3(2, 8, 4));
        return Applied(drawn.Extrude([middle], new Vec3(0, -6, 0)));
    }

    /// <summary>The U with the inside of an arm split at a height, so that the part above can be extruded.</summary>
    private static BodyMesh WithEnd(BodyMesh u, int side, double height) =>
        Applied(u.Draw(Facing(u, new Vec3(0, 0, -side), p => p.Z == 4 * side), Shape.Line([new Vec3(-2, height, 4 * side), new Vec3(2, height, 4 * side)])));

    private static int End(BodyMesh u, int side, double height) => Facing(u, new Vec3(0, 0, -side), p => p.Z == 4 * side && p.Y >= height);

    /// <summary>Floor and roof 12 wide, 8 long and 2 thick, with a gap of 4 between them, joined by a wall behind.</summary>
    private static BodyMesh Channel()
    {
        BodyMesh block = Box(new Vec3(-6, 0, 0), new Vec3(6, 8, 10));
        var (drawn, gap) = WithRectangle(block, Facing(block, Aft), new Vec3(-6, 2, 0), new Vec3(6, 6, 0));
        return Applied(drawn.Extrude([gap], new Vec3(0, 0, 8)));
    }

    /// <summary>The underside of the channel's roof.</summary>
    private static int Roof(BodyMesh channel) => Facing(channel, Down, p => p.Y == 6);

    /// <summary>The number of holes through a body in a single piece, by Euler's formula.</summary>
    private static int HolesThrough(BodyMesh mesh) =>
        1 - (mesh.Vertices.Count - mesh.Faces.Values.Sum(f => f.Loop.Count) / 2 + mesh.Faces.Count) / 2;
}
