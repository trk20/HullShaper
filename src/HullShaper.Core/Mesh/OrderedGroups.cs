using System.Collections.Generic;

namespace HullShaper.Core;

/// <summary>Lists of items by key. Keys enumerate in the order they were first added.</summary>
internal sealed class OrderedGroups<TKey, TItem> where TKey : notnull
{
    private readonly Dictionary<TKey, List<TItem>> _groups = [];
    private readonly List<TKey> _order = [];

    public IReadOnlyList<TKey> Keys => _order;

    public IReadOnlyList<TItem> this[TKey key] => _groups[key];

    public void Add(TKey key, TItem item)
    {
        if (!_groups.TryGetValue(key, out List<TItem>? group))
        {
            _groups[key] = group = [];
            _order.Add(key);
        }
        group.Add(item);
    }
}
