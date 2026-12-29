using System.Collections.Generic;

namespace HullShaper.Core;

/// <summary>The parts of a glTF file's JSON that the import reads. Items refer to each other by their index in these lists.</summary>
internal sealed class GltfFile
{
    public List<string> ExtensionsRequired { get; set; } = [];
    public int Scene { get; set; }
    public List<GltfScene?> Scenes { get; set; } = [];
    public List<GltfNode?> Nodes { get; set; } = [];
    public List<GltfMesh?> Meshes { get; set; } = [];
    public List<GltfAccessor?> Accessors { get; set; } = [];
    public List<GltfBufferView?> BufferViews { get; set; } = [];
    public List<GltfBuffer?> Buffers { get; set; } = [];
}

internal sealed class GltfScene
{
    public List<int> Nodes { get; set; } = [];
}

/// <summary>Node with either a column-major 4 × 4 matrix, or a translation, a rotation as a unit quaternion (x, y, z, w) and a scale.</summary>
internal sealed class GltfNode
{
    public int? Mesh { get; set; }
    public List<int> Children { get; set; } = [];
    public double[]? Matrix { get; set; }
    public double[] Translation { get; set; } = [0, 0, 0];
    public double[] Rotation { get; set; } = [0, 0, 0, 1];
    public double[] Scale { get; set; } = [1, 1, 1];
}

internal sealed class GltfMesh
{
    public List<GltfPrimitive?> Primitives { get; set; } = [];
}

internal sealed class GltfPrimitive
{
    public Dictionary<string, int> Attributes { get; set; } = [];
    public int? Indices { get; set; }
    public int Mode { get; set; } = 4;
}

internal enum GltfComponentType
{
    UnsignedByte = 5121,
    UnsignedShort = 5123,
    UnsignedInt = 5125,
    Float = 5126,
}

internal sealed class GltfAccessor
{
    public int? BufferView { get; set; }
    public int ByteOffset { get; set; }
    public GltfComponentType ComponentType { get; set; }
    public int Count { get; set; }
    public string Type { get; set; } = "";
    public object? Sparse { get; set; }
}

internal sealed class GltfBufferView
{
    public int Buffer { get; set; }
    public int ByteOffset { get; set; }
    public int ByteStride { get; set; }
}

internal sealed class GltfBuffer
{
    public string? Uri { get; set; }
}
