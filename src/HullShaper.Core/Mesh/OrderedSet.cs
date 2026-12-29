using System.Collections;
using System.Collections.Generic;

namespace HullShaper.Core;

/// <summary>Set that enumerates in the order items were first added.</summary>
internal sealed class OrderedSet<T> : IEnumerable<T> where T : notnull
{
    private readonly HashSet<T> _members = [];
    private readonly List<T> _order = [];

    public int Count => _order.Count;

    public bool Add(T item)
    {
        if (!_members.Add(item)) return false;
        _order.Add(item);
        return true;
    }

    public bool Contains(T item) => _members.Contains(item);

    public IEnumerator<T> GetEnumerator() => _order.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
