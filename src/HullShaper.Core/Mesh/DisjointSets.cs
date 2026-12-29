using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

internal sealed class DisjointSets(IEnumerable<int> items)
{
    private readonly Dictionary<int, int> _parents = items.ToDictionary(i => i, i => i);

    public void Join(int a, int b) => _parents[Root(a)] = Root(b);

    /// <summary>The sets, in the order of the first item of each.</summary>
    public List<List<int>> Sets() => [.. _parents.Keys.ToList().GroupBy(Root).Select(g => g.ToList())];

    private int Root(int item)
    {
        while (_parents[item] != item) item = _parents[item] = _parents[_parents[item]];
        return item;
    }
}
