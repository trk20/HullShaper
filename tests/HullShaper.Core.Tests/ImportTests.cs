using System.Globalization;
using System.Text;
using Shouldly;

namespace HullShaper.Core.Tests;

public class ImportTests
{
    private static readonly IProgress<double> NoProgress = new IgnoredProgress();

    [Test]
    public void Overlapping_pieces_of_an_OBJ_model_fill_the_blocks_of_their_combined_shape()
    {
        // A hull 40 long, 11 wide and 6 tall, with a deckhouse that sinks 2 into it.
        string obj = Obj(Box(-5.5, 0, -20, 5.5, 6, 20), Box(-3.5, 4, -6, 3.5, 10, 6));
        HashSet<Cell> filled = Filled(Read("ship.obj", obj), new ImportOptions(ModelAxis.PlusZ, ModelAxis.PlusY, 40), Meshes.Centreline);

        filled.Count.ShouldBe(11 * 6 * 40 + 7 * 4 * 12);
        Size(filled).ShouldBe((11, 10, 40));
    }

    [Test]
    public void A_binary_STL_model_is_turned_so_that_its_forward_end_is_at_the_front_and_its_top_is_up()
    {
        // Long along y with a mast at the +y end, standing up along z.
        byte[] stl = BinaryStl(Box(-4, -15, 0, 4, 15, 4), Box(-1, 10, 4, 1, 12, 12));
        HashSet<Cell> filled = Filled(Read("ship.stl", stl), new ImportOptions(ModelAxis.PlusY, ModelAxis.PlusZ, 60), Symmetry.None);

        Size(filled).ShouldBe((16, 24, 60));
        filled.MaxBy(c => c.Y).Z.ShouldBeGreaterThan(15);
    }

    [Test]
    public void A_GLB_model_is_shaped_by_the_transforms_of_the_nodes_above_its_mesh()
    {
        // A unit cube under a node scaled to 2 × 1 × 6, under a node that turns it a quarter turn about y.
        string s = Math.Sqrt(0.5).ToString(CultureInfo.InvariantCulture);
        string nodes = $$"""[{"children":[1],"rotation":[0,{{s}},0,{{s}}]},{"children":[2],"scale":[2,1,6]},{"mesh":0}]""";
        byte[] glb = Glb(Box(-0.5, -0.5, -0.5, 0.5, 0.5, 0.5), nodes);
        HashSet<Cell> filled = Filled(Read("ship.glb", glb), new ImportOptions(ModelAxis.PlusX, ModelAxis.PlusY, 30), Symmetry.None);

        Size(filled).ShouldBe((10, 5, 30));
    }

    [Test]
    public void A_sloped_model_fills_the_same_volume_of_blocks_as_it_has_itself()
    {
        // A wedge 60 long, 30 wide and 20 tall whose top slopes down to nothing at the front.
        Vec3[] corners = [new(-15, 0, -30), new(15, 0, -30), new(-15, 0, 30), new(15, 0, 30), new(-15, 20, -30), new(15, 20, -30)];
        int[][] triangles = [[0, 1, 3], [0, 3, 2], [0, 4, 5], [0, 5, 1], [4, 2, 3], [4, 3, 5], [0, 2, 4], [1, 5, 3]];
        CellFill fill = Fill(Read("wedge.obj", Obj((corners, triangles))), new ImportOptions(ModelAxis.PlusZ, ModelAxis.PlusY, 60), Symmetry.None);

        const double Volume = 60 * 30 * 20 / 2;
        fill.Box.Cells.Sum(c => fill[c]).ShouldBe(Volume, Volume * 0.03);
    }

    [Test]
    public void A_model_with_gaps_and_faces_pointing_both_ways_still_fills_solid()
    {
        // The box's sides stop 0.4 m short of its bottom, and half its triangles are inside out.
        var (corners, triangles) = Box(-10, 0, -20, 10, 12, 20);
        Vec3[] lifted = [.. corners.Select(p => p.Y == 0 ? p.With(Axis.Y, 0.4) : p)];
        int[][] bottom = [.. triangles.Where(t => t.All(v => corners[v].Y == 0))];
        int[][] rest = [.. triangles.Where(t => t.Any(v => corners[v].Y != 0)).Select((t, i) => i % 2 == 0 ? t : [t[0], t[2], t[1]])];
        CellFill fill = Fill(Read("open.obj", Obj((corners, bottom), (lifted, rest))), new ImportOptions(ModelAxis.PlusZ, ModelAxis.PlusY, 40), Symmetry.None);

        Filled(fill).Count.ShouldBe(20 * 12 * 40);
    }

    [Test]
    public void A_model_that_isnt_symmetric_becomes_symmetric_about_the_build_mirror()
    {
        // A hull with a sponson on one side only.
        string obj = Obj(Box(-5, 0, -20, 5, 6, 20), Box(5, 2, -4, 9, 4, 4), Box(-9, 5, -1, -5, 6, 1));
        HashSet<Cell> filled = Filled(Read("ship.obj", obj), new ImportOptions(ModelAxis.PlusZ, ModelAxis.PlusY, 40), Symmetry.Of(new MirrorPlane(Axis.X, 3.5)));

        filled.ShouldAllBe(c => filled.Contains(c.With(Axis.X, 7 - c.X)));
        filled.ShouldContain(new Cell(3 + 8, filled.Min(c => c.Y) + 3, 0));
    }

    [Test]
    public void A_piece_that_nothing_would_hold_in_place_gets_no_beams_unless_it_touches_the_vehicles_blocks()
    {
        string obj = Obj(Box(-5, 0, -20, 5, 6, 20), Box(9, 9, 0, 10, 10, 1));
        CellFill fill = Fill(Read("ship.obj", obj), new ImportOptions(ModelAxis.PlusZ, ModelAxis.PlusY, 40), Symmetry.None);
        var solid = new BeamSettings(0.5, null, Axis.Z);
        const int Hull = 10 * 6 * 40;
        Cell speck = Filled(fill).MaxBy(c => c.Y);

        BeamLayout.Of(fill, solid, new HashSet<Cell>()).CellCount.ShouldBe(Hull);
        BeamLayout.Of(fill, solid, new HashSet<Cell> { speck.Step(Axis.Y, 1) }).CellCount.ShouldBe(Hull + 1);
    }

    [Test]
    public void The_longest_length_can_be_filled_and_a_longer_one_is_refused()
    {
        Model plank = Read("plank.obj", Obj(Box(0, 0, 0, 1, 1, 4)));
        var sideways = new ImportOptions(ModelAxis.PlusX, ModelAxis.PlusY, 1);
        int longest = ModelFill.LongestLength(plank, sideways, Symmetry.None).ShouldNotBeNull();

        ModelFill.Of(plank, sideways with { Length = longest }, Symmetry.None, NoProgress, CancellationToken.None).Refusal.ShouldBeNull();
        ModelFill.Of(plank, sideways with { Length = longest + 1 }, Symmetry.None, NoProgress, CancellationToken.None).Refusal.ShouldNotBeNull().Reason.ShouldContain($"{longest} m");
        ModelFill.LongestLength(plank, sideways.WithForward(ModelAxis.PlusZ), Symmetry.None).ShouldNotBeNull().ShouldBeGreaterThan(longest);
    }

    [Test]
    public void Cancelling_stops_the_fill()
    {
        Model model = Read("box.obj", Obj(Box(0, 0, 0, 1, 1, 1)));
        var options = new ImportOptions(ModelAxis.PlusZ, ModelAxis.PlusY, 20);
        Should.Throw<OperationCanceledException>(() => ModelFill.Of(model, options, Symmetry.None, NoProgress, new CancellationToken(canceled: true)));
    }

    [Test]
    [Arguments("hull.glb", "not a model")]
    [Arguments("hull.stl", "solid hull\nendsolid hull\n")]
    [Arguments("hull.obj", "v 0 0 0\nf 1 2 3\n")]
    public void A_file_that_isnt_a_readable_model_is_refused_with_a_reason(string name, string content)
    {
        Outcome<Model> read = ModelFile.Read(name, Encoding.ASCII.GetBytes(content), _ => null, NoProgress, CancellationToken.None);
        read.Refusal.ShouldNotBeNull();
    }

    private const string TriangleData = "AAAAAAAAAAAAAAAAAACAPwAAAAAAAAAAAAAAAAAAgD8AAAAAAAABAAIA";

    /// <summary>glTF of a triangle with corners at the origin, x = 1 and y = 1.</summary>
    private const string Triangle = $$"""
        {"scene":0,"scenes":[{"nodes":[0]}],"nodes":[{"mesh":0}],"meshes":[{"primitives":[{"attributes":{"POSITION":0},"indices":1}]}],
        "buffers":[{"uri":"data:application/octet-stream;base64,{{TriangleData}}"}],
        "bufferViews":[{"buffer":0,"byteOffset":0},{"buffer":0,"byteOffset":36}],
        "accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3"},{"bufferView":1,"componentType":5123,"count":3,"type":"SCALAR"}]}
        """;

    [Test]
    public void A_glTF_model_can_keep_its_data_in_itself_or_in_a_file_beside_it()
    {
        ModelTriangle[] expected = [new(new(0, 0, 0), new(1, 0, 0), new(0, 1, 0))];
        Read("triangle.gltf", Triangle).Triangles.ShouldBe(expected);
        Read("triangle.gltf", "\uFEFF" + Triangle, Encoding.UTF8).Triangles.ShouldBe(expected);

        byte[] beside = Encoding.ASCII.GetBytes(Triangle.Replace("data:application/octet-stream;base64," + TriangleData, "hull%20data.bin"));
        ModelFile.Read("triangle.gltf", beside, file => file == "hull data.bin" ? Convert.FromBase64String(TriangleData) : null, NoProgress, CancellationToken.None)
            .Value!.Triangles.ShouldBe(expected);
        ModelFile.Read("triangle.gltf", beside, _ => null, NoProgress, CancellationToken.None).Refusal.ShouldNotBeNull();
    }

    [Test]
    public void A_glTF_node_can_be_placed_by_a_matrix()
    {
        // The matrix is written column by column. It doubles x, swaps y and z, and moves everything 5 along x.
        string placed = Triangle.Replace("{\"mesh\":0}", "{\"mesh\":0,\"matrix\":[2,0,0,0, 0,0,1,0, 0,1,0,0, 5,0,0,1]}");

        ModelTriangle triangle = Read("triangle.gltf", placed).Triangles.ShouldHaveSingleItem();

        // Swapping two axes turns the triangle inside out, so its last two corners swap too.
        triangle.ShouldBe(new ModelTriangle(new(5, 0, 0), new(5, 0, 1), new(7, 0, 0)));
    }

    [Test]
    [Arguments(5)]
    [Arguments(6)]
    public void A_glTF_strip_or_fan_of_three_corners_is_a_triangle(int mode) =>
        Read("triangle.gltf", Triangle.Replace("\"indices\":1", $"\"indices\":1,\"mode\":{mode}")).Triangles.ShouldHaveSingleItem();

    [Test]
    [Arguments("ship.stl", ModelAxis.PlusZ)]
    [Arguments("ship.obj", ModelAxis.PlusY)]
    public void A_model_is_first_taken_to_face_along_its_longer_level_side(string file, ModelAxis up)
    {
        Model model = Read("ship.obj", Obj(Box(0, 0, 0, 30, 4, 4)));
        ImportOptions.Likely(model, file, 20).ShouldBe(new ImportOptions(ModelAxis.PlusX, up, 20));
    }

    [Test]
    public void Damaged_glTF_is_refused_instead_of_failing()
    {
        string[] damaged =
        [
            Triangle.Replace("\"scene\":0", "\"scene\":5"),
            Triangle.Replace("\"scene\":0", "\"scene\":-1"),
            Triangle.Replace("\"count\":3", "\"count\":-3"),
            Triangle.Replace("\"count\":3", "\"count\":178956971"),
            Triangle.Replace("\"count\":3", "\"count\":99999999999"),
            Triangle.Replace("\"byteOffset\":0", "\"byteOffset\":-40"),
            Triangle.Replace("\"byteOffset\":36", "\"byteOffset\":2147483647"),
            Triangle.Replace("{\"mesh\":0}", "null"),
            Triangle.Replace("{\"mesh\":0}", "{\"children\":[0]}"),
            Triangle.Replace("\"POSITION\":0", "\"POSITION\":\"first\""),
            new string('[', 200_000),
        ];
        foreach (string json in damaged)
            ModelFile.Read("damaged.gltf", Encoding.ASCII.GetBytes(json), _ => null, NoProgress, CancellationToken.None).Refusal.ShouldNotBeNull(json[..Math.Min(json.Length, 400)]);
    }

    [Test]
    public void A_GLB_file_whose_parts_are_longer_than_the_file_is_refused()
    {
        byte[] glb = Glb(Box(0, 0, 0, 1, 1, 1), """[{"mesh":0}]""");
        BitConverter.GetBytes(int.MaxValue - 10).CopyTo(glb, 12);
        ModelFile.Read("damaged.glb", glb, _ => null, NoProgress, CancellationToken.None).Refusal.ShouldNotBeNull();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public void A_text_STL_model_is_read_in_lower_or_upper_case(bool upperCase)
    {
        string stl = "solid part\n facet normal 0 0 1\n  outer loop\n   vertex 0 0 0\n   vertex 1 0 0\n   vertex 0 1.5e0 0\n  endloop\n endfacet\nendsolid part\n";
        Read("part.stl", upperCase ? stl.ToUpperInvariant() : stl).Triangles.ShouldBe([new(new(0, 0, 0), new(1, 0, 0), new(0, 1.5, 0))]);
    }

    [Test]
    [Arguments(1e-5)]
    [Arguments(1e-7)]
    [Arguments(1e-12)]
    public void A_model_that_is_almost_flat_along_its_length_is_refused(double thickness)
    {
        Model plate = Read("plate.obj", Obj(Box(0, 0, 0, 10, 10, thickness)));
        var lengthwise = new ImportOptions(ModelAxis.PlusZ, ModelAxis.PlusY, 100);
        ModelFill.LongestLength(plate, lengthwise, Symmetry.None).ShouldBeNull();
        ModelFill.Of(plate, lengthwise, Symmetry.None, NoProgress, CancellationToken.None).Refusal.ShouldBe(ModelFill.TooWideOrTall);
    }

    [Test]
    public void Import_is_refused_when_forward_and_up_are_the_same_direction()
    {
        Model model = Read("box.obj", Obj(Box(0, 0, 0, 1, 1, 1)));
        ModelFill.Of(model, new ImportOptions(ModelAxis.PlusZ, ModelAxis.MinusZ, 20), Meshes.Centreline, NoProgress, CancellationToken.None).Refusal.ShouldNotBeNull();
    }

    private static Model Read(string name, string content, Encoding? encoding = null) => Read(name, (encoding ?? Encoding.ASCII).GetBytes(content));

    private static Model Read(string name, byte[] bytes)
    {
        Outcome<Model> read = ModelFile.Read(name, bytes, _ => null, NoProgress, CancellationToken.None);
        read.Refusal.ShouldBeNull();
        return read.Value!;
    }

    private static CellFill Fill(Model model, ImportOptions options, Symmetry symmetry)
    {
        Outcome<CellFill> fill = ModelFill.Of(model, options, symmetry, NoProgress, CancellationToken.None);
        fill.Refusal.ShouldBeNull();
        return fill.Value!;
    }

    /// <summary>The cells that the model fills at least half of.</summary>
    private static HashSet<Cell> Filled(CellFill fill) => [.. fill.Box.Cells.Where(c => fill[c] >= 0.5)];

    private static HashSet<Cell> Filled(Model model, ImportOptions options, Symmetry symmetry) => Filled(Fill(model, options, symmetry));

    private static (int X, int Y, int Z) Size(HashSet<Cell> cells) =>
        (cells.Max(c => c.X) - cells.Min(c => c.X) + 1, cells.Max(c => c.Y) - cells.Min(c => c.Y) + 1, cells.Max(c => c.Z) - cells.Min(c => c.Z) + 1);

    private sealed class IgnoredProgress : IProgress<double>
    {
        public void Report(double value) { }
    }

    private static (Vec3[] Corners, int[][] Triangles) Box(double x0, double y0, double z0, double x1, double y1, double z1)
    {
        Vec3[] corners = [.. Enumerable.Range(0, 8).Select(i => new Vec3((i & 1) != 0 ? x1 : x0, (i & 2) != 0 ? y1 : y0, (i & 4) != 0 ? z1 : z0))];
        int[][] triangles =
        [
            [0, 2, 3], [0, 3, 1], [4, 5, 7], [4, 7, 6], [0, 1, 5], [0, 5, 4],
            [2, 6, 7], [2, 7, 3], [0, 4, 6], [0, 6, 2], [1, 3, 7], [1, 7, 5],
        ];
        return (corners, triangles);
    }

    private static string Obj(params (Vec3[] Corners, int[][] Triangles)[] pieces)
    {
        var text = new StringBuilder();
        int offset = 1;
        foreach (var (corners, triangles) in pieces)
        {
            foreach (Vec3 p in corners) text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"v {p.X} {p.Y} {p.Z}"));
            foreach (int[] t in triangles) text.AppendLine($"f {t[0] + offset} {t[1] + offset} {t[2] + offset}");
            offset += corners.Length;
        }
        return text.ToString();
    }

    private static byte[] BinaryStl(params (Vec3[] Corners, int[][] Triangles)[] pieces)
    {
        var stream = new MemoryStream();
        var writer = new BinaryWriter(stream);
        writer.Write(new byte[80]);
        writer.Write((uint)pieces.Sum(p => p.Triangles.Length));
        foreach (var (corners, triangles) in pieces)
            foreach (int[] t in triangles)
            {
                writer.Write(new byte[12]);
                foreach (int c in t)
                {
                    writer.Write((float)corners[c].X);
                    writer.Write((float)corners[c].Y);
                    writer.Write((float)corners[c].Z);
                }
                writer.Write((ushort)0);
            }
        return stream.ToArray();
    }

    private static byte[] Glb((Vec3[] Corners, int[][] Triangles) piece, string nodes)
    {
        var data = new MemoryStream();
        var writer = new BinaryWriter(data);
        foreach (Vec3 p in piece.Corners)
        {
            writer.Write((float)p.X);
            writer.Write((float)p.Y);
            writer.Write((float)p.Z);
        }
        int positionsLength = (int)data.Length;
        foreach (int c in piece.Triangles.SelectMany(t => t)) writer.Write((ushort)c);
        while (data.Length % 4 != 0) writer.Write((byte)0);
        int indexCount = piece.Triangles.Length * 3;
        string json = $$"""
            {"asset":{"version":"2.0"},"scene":0,"scenes":[{"nodes":[0]}],"nodes":{{nodes}},
            "meshes":[{"primitives":[{"attributes":{"POSITION":0},"indices":1}]}],
            "buffers":[{"byteLength":{{data.Length}}}],
            "bufferViews":[{"buffer":0,"byteOffset":0,"byteLength":{{positionsLength}}},{"buffer":0,"byteOffset":{{positionsLength}},"byteLength":{{indexCount * 2}}}],
            "accessors":[{"bufferView":0,"componentType":5126,"count":{{piece.Corners.Length}},"type":"VEC3"},{"bufferView":1,"componentType":5123,"count":{{indexCount}},"type":"SCALAR"}]}
            """;
        byte[] jsonBytes = Encoding.UTF8.GetBytes(json.PadRight((json.Length + 3) / 4 * 4));
        byte[] bin = data.ToArray();

        var glb = new MemoryStream();
        var output = new BinaryWriter(glb);
        output.Write(Encoding.ASCII.GetBytes("glTF"));
        output.Write(2u);
        output.Write((uint)(12 + 8 + jsonBytes.Length + 8 + bin.Length));
        output.Write((uint)jsonBytes.Length);
        output.Write(Encoding.ASCII.GetBytes("JSON"));
        output.Write(jsonBytes);
        output.Write((uint)bin.Length);
        output.Write(Encoding.ASCII.GetBytes("BIN\0"));
        output.Write(bin);
        return glb.ToArray();
    }
}
