using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace HullShaper.Core;

/// <summary>
/// Reader for the triangles of glTF 2.0 files, as text (.gltf) or binary (.glb). Each mesh is placed by the transforms
/// of the nodes that hold it. Materials, textures and animation are ignored.
/// </summary>
internal sealed class Gltf
{
    private static readonly Refusal Unsupported = new("This kind of glTF isn't supported");
    private const int Triangles = 4, TriangleStrip = 5, TriangleFan = 6;
    private const int DeepestNode = 64;
    private const int BytesPerFloat = 4, BytesPerPosition = 3 * BytesPerFloat;
    private static readonly string[] UnsupportedExtensions = ["KHR_draco_mesh_compression", "EXT_meshopt_compression", "KHR_meshopt_compression", "KHR_mesh_quantization"];

    private readonly GltfFile _file;
    private readonly IReadOnlyList<byte[]?> _buffers;
    private readonly List<ModelTriangle> _triangles = [];

    private Gltf(GltfFile file, IReadOnlyList<byte[]?> buffers)
    {
        _file = file;
        _buffers = buffers;
    }

    public static Outcome<List<ModelTriangle>> FromGlb(byte[] bytes)
    {
        const int FileHeader = 12, ChunkHeader = 8;
        if (bytes.Length < FileHeader + ChunkHeader || Encoding.ASCII.GetString(bytes, 0, 4) != "glTF") return ModelFile.Damaged;
        string? json = null;
        byte[]? binary = null;
        for (int at = FileHeader; at + ChunkHeader <= bytes.Length;)
        {
            int length = BitConverter.ToInt32(bytes, at);
            string type = Encoding.ASCII.GetString(bytes, at + 4, 4);
            int start = at + ChunkHeader;
            if (length < 0 || length > bytes.Length - start) return ModelFile.Damaged;
            if (type == "JSON") json = Encoding.UTF8.GetString(bytes, start, length);
            else if (type == "BIN\0" && binary is null) binary = bytes.AsSpan(start, length).ToArray();
            at = start + length;
        }
        return json is null ? ModelFile.Damaged : Read(json, uri => uri is null ? binary : null);
    }

    public static Outcome<List<ModelTriangle>> FromText(string json, Func<string, byte[]?> sibling) => Read(json, uri => uri is null ? null : Resolve(uri, sibling));

    private static byte[]? Resolve(string uri, Func<string, byte[]?> sibling)
    {
        const string Base64 = ";base64,";
        if (!uri.StartsWith("data:", StringComparison.Ordinal)) return sibling(Uri.UnescapeDataString(uri));
        int at = uri.IndexOf(Base64, StringComparison.Ordinal);
        if (at < 0) return null;
        try { return Convert.FromBase64String(uri.Substring(at + Base64.Length)); }
        catch (FormatException) { return null; }
    }

    /// <param name="buffer">Gets the bytes of a buffer by its URI. A null URI is the GLB file's own buffer.</param>
    private static Outcome<List<ModelTriangle>> Read(string json, Func<string?, byte[]?> buffer)
    {
        if (Parse(json) is not { } file) return ModelFile.Damaged;
        if (file.ExtensionsRequired.Any(UnsupportedExtensions.Contains)) return new Refusal("Compressed glTF isn't supported");

        var reader = new Gltf(file, [.. file.Buffers.Select(b => buffer(b?.Uri))]);
        return reader.AddScene() is { } refusal ? refusal : reader._triangles;
    }

    private static GltfFile? Parse(string json)
    {
        try { return JsonConvert.DeserializeObject<GltfFile>(json, JsonFormat.Settings); }
        catch (JsonException) { return null; }
    }

    private Refusal? AddScene()
    {
        IEnumerable<int> roots = Enumerable.Range(0, _file.Nodes.Count);
        if (_file.Scenes.Count > 0)
        {
            if (ItemAt(_file.Scenes, _file.Scene) is not { } scene) return ModelFile.Damaged;
            roots = scene.Nodes;
        }
        return AddNodes(roots, AffineTransform.Identity, depth: 0);
    }

    private Refusal? AddNodes(IEnumerable<int> nodes, AffineTransform parent, int depth) =>
        nodes.Select(node => AddNode(node, parent, depth)).FirstOrDefault(refusal => refusal is not null);

    private Refusal? AddNode(int index, AffineTransform parent, int depth)
    {
        if (ItemAt(_file.Nodes, index) is not { } node || depth > DeepestNode) return ModelFile.Damaged;
        if (LocalTransform(node) is not { } local) return ModelFile.Damaged;
        AffineTransform world = parent * local;
        if (node.Mesh is { } mesh && AddMesh(mesh, world) is { } refusal) return refusal;
        return AddNodes(node.Children, world, depth + 1);
    }

    private Refusal? AddMesh(int index, AffineTransform world)
    {
        if (ItemAt(_file.Meshes, index) is not { } mesh) return ModelFile.Damaged;
        foreach (GltfPrimitive? primitive in mesh.Primitives)
        {
            if (primitive is null) return ModelFile.Damaged;
            if (primitive.Mode is not (Triangles or TriangleStrip or TriangleFan)) continue;
            if (!primitive.Attributes.TryGetValue("POSITION", out int positionAccessor)) continue;
            Outcome<List<Vec3>> positions = Positions(positionAccessor);
            if (positions.IsRefused) return positions.Refusal;
            List<Vec3> points = [.. positions.Value.Select(world.Apply)];

            Outcome<List<int>> indices = primitive.Indices is { } accessor ? Indices(accessor) : Enumerable.Range(0, points.Count).ToList();
            if (indices.IsRefused) return indices.Refusal;
            if (indices.Value.Any(i => i < 0 || i >= points.Count)) return ModelFile.Damaged;

            // A mirroring transform turns triangles inside out, so their corners are swapped back.
            bool isInsideOut = world.Determinant < 0;
            foreach (Triangle t in TrianglesOf(indices.Value, primitive.Mode))
                _triangles.Add(isInsideOut ? new ModelTriangle(points[t.A], points[t.C], points[t.B]) : new ModelTriangle(points[t.A], points[t.B], points[t.C]));
        }
        return null;
    }

    private static IEnumerable<Triangle> TrianglesOf(List<int> order, int mode) => mode switch
    {
        TriangleStrip => Enumerable.Range(0, Math.Max(0, order.Count - 2))
            .Select(i => i % 2 == 0 ? new Triangle(order[i], order[i + 1], order[i + 2]) : new Triangle(order[i + 1], order[i], order[i + 2])),
        TriangleFan => Enumerable.Range(1, Math.Max(0, order.Count - 2)).Select(i => new Triangle(order[0], order[i], order[i + 1])),
        _ => Enumerable.Range(0, order.Count / 3).Select(i => new Triangle(order[3 * i], order[3 * i + 1], order[3 * i + 2])),
    };

    private Outcome<List<Vec3>> Positions(int index)
    {
        if (ItemAt(_file.Accessors, index) is not { } accessor) return ModelFile.Damaged;
        if (accessor is not { ComponentType: GltfComponentType.Float, Type: "VEC3" }) return Unsupported;
        Outcome<ElementBytes> found = ElementsOf(accessor, BytesPerPosition);
        if (found.IsRefused) return found.Refusal;
        ElementBytes elements = found.Value;
        return elements.Offsets.Select(at => new Vec3(ComponentAt(at), ComponentAt(at + BytesPerFloat), ComponentAt(at + 2 * BytesPerFloat))).ToList();

        float ComponentAt(int at) => BitConverter.ToSingle(elements.Bytes, at);
    }

    private Outcome<List<int>> Indices(int index)
    {
        if (ItemAt(_file.Accessors, index) is not { } accessor) return ModelFile.Damaged;
        if (accessor.Type != "SCALAR") return Unsupported;
        (int Size, Func<byte[], int, int> Read)? format = accessor.ComponentType switch
        {
            GltfComponentType.UnsignedByte => (1, (bytes, at) => bytes[at]),
            GltfComponentType.UnsignedShort => (2, (bytes, at) => BitConverter.ToUInt16(bytes, at)),
            GltfComponentType.UnsignedInt => (4, (bytes, at) => (int)BitConverter.ToUInt32(bytes, at)),
            _ => null,
        };
        if (format is not var (size, read)) return Unsupported;
        Outcome<ElementBytes> found = ElementsOf(accessor, size);
        return found.IsRefused ? found.Refusal : found.Value.Offsets.Select(at => read(found.Value.Bytes, at)).ToList();
    }

    private Outcome<ElementBytes> ElementsOf(GltfAccessor accessor, int size)
    {
        if (accessor.Sparse is not null) return Unsupported;
        if (ItemAt(_file.BufferViews, accessor.BufferView) is not { } view) return ModelFile.Damaged;
        if (ItemAt(_buffers, view.Buffer) is not { } bytes) return new Refusal("The .bin file is missing");
        long start = (long)view.ByteOffset + accessor.ByteOffset;
        int stride = view.ByteStride == 0 ? size : view.ByteStride;
        if (start < 0 || stride < 0 || accessor.Count < 0) return ModelFile.Damaged;
        if (accessor.Count > 0 && start + (long)stride * (accessor.Count - 1) + size > bytes.Length) return ModelFile.Damaged;
        return new ElementBytes(bytes, Enumerable.Range(0, accessor.Count).Select(i => (int)start + stride * i));
    }

    private static T? ItemAt<T>(IReadOnlyList<T?> items, int? index) where T : class => index >= 0 && index < items.Count ? items[index.Value] : null;

    private static AffineTransform? LocalTransform(GltfNode node)
    {
        if (node.Matrix is { } m)
        {
            return m.Length != 16 ? null : AffineTransform.FromRows(new Vec3(m[0], m[4], m[8]), new Vec3(m[1], m[5], m[9]), new Vec3(m[2], m[6], m[10]), new Vec3(m[12], m[13], m[14]));
        }
        if (node is not { Translation: [var x, var y, var z], Rotation: { Length: 4 } rotation, Scale: [var scaleX, var scaleY, var scaleZ] }) return null;
        return AffineTransform.Translate(new Vec3(x, y, z)) * FromQuaternion(rotation) * AffineTransform.Scale(Vec3.Zero, new Vec3(scaleX, scaleY, scaleZ));
    }

    private static AffineTransform FromQuaternion(double[] unit)
    {
        double x = unit[0], y = unit[1], z = unit[2], w = unit[3];
        return AffineTransform.FromRows(
            new Vec3(1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)),
            new Vec3(2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)),
            new Vec3(2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)),
            Vec3.Zero);
    }

    private sealed record ElementBytes(byte[] Bytes, IEnumerable<int> Offsets);
}
