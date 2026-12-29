using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Selected parts of bodies, in the order they were selected.</summary>
public sealed class EditorSelection
{
    private readonly List<Pick> _items;

    private EditorSelection(List<Pick> items) => _items = items;

    public static EditorSelection Empty { get; } = new([]);

    public IReadOnlyList<Pick> Items => _items;
    public bool IsEmpty => _items.Count == 0;

    public IEnumerable<int> Vertices => _items.OfType<VertexPick>().Select(p => p.Vertex);
    public IEnumerable<Edge> Edges => _items.OfType<EdgePick>().Select(p => p.Edge);
    public IEnumerable<FoldPick> Folds => _items.OfType<FoldPick>();
    public IEnumerable<int> Faces => _items.OfType<FacePick>().Select(p => p.Face);
    public IEnumerable<Vec3> Sketches => _items.SelectMany(p => p.Sketches).Distinct();

    public bool Contains(Pick pick) => _items.Contains(pick);

    public static EditorSelection Of(params Pick[] picks) => new([.. picks.Distinct()]);

    public EditorSelection With(IEnumerable<Pick> picks) => new([.. _items.Concat(picks).Distinct()]);

    public EditorSelection Toggled(Pick pick) => Contains(pick) ? new([.. _items.Where(p => p != pick)]) : new([.. _items, pick]);

    internal IReadOnlyList<int> AllVertices(BodyMesh mesh) => [.. _items.SelectMany(p => p.Vertices(mesh)).Distinct()];

    internal EditorSelection ResolvedOn(BodyMesh mesh) => new([.. _items.SelectMany(p => p.ResolvedOn(mesh)).Distinct()]);

    internal EditorSelection Within(MeshState state) => _items.TrueForAll(p => p.ExistsIn(state)) ? this : new([.. _items.Where(p => p.ExistsIn(state))]);

    /// <summary>The sum of the normals of the selected faces and the faces around the selected parts, which points out of the body.</summary>
    internal Vec3 Outward(MeshState state) =>
        _items.SelectMany(p => p.Faces(state)).Distinct().Aggregate(Vec3.Zero, (sum, face) => sum + FacePlane.Of(state.Mesh, face).Normal);
}
