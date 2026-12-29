using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Closed loops of vertex ids, in which the last vertex is joined to the first.</summary>
internal static class Loops
{
    public static IEnumerable<Edge> Edges(IReadOnlyList<int> loop) => loop.Select((v, i) => new Edge(v, loop[(i + 1) % loop.Count]));

    public static IEnumerable<(int From, int To)> DirectedEdges(IReadOnlyList<int> loop) => loop.Select((v, i) => (v, loop[(i + 1) % loop.Count]));

    public static int IndexOf(IReadOnlyList<int> loop, int vertex) => FirstIndex(loop.Count, i => loop[i] == vertex);

    public static bool AreAdjacent(IReadOnlyList<int> loop, int a, int b) => Edges(loop).Contains(new Edge(a, b));

    public static bool AreNeighbours(int count, int i, int j) => (j - i + count) % count == 1 || (i - j + count) % count == 1;

    public static int FirstIndex(int count, Func<int, bool> matches)
    {
        for (int i = 0; i < count; i++)
            if (matches(i)) return i;
        return -1;
    }

    /// <summary>The loops on either side of a new edge between two indices.</summary>
    public static (List<int> Between, List<int> Around) Split(IReadOnlyList<int> loop, int i, int j)
    {
        int first = Math.Min(i, j), second = Math.Max(i, j);
        return ([.. loop.Skip(first).Take(second - first + 1)], [.. loop.Skip(second), .. loop.Take(first + 1)]);
    }

    public static List<int> WithoutConsecutiveRepeats(IReadOnlyList<int> loop)
    {
        List<int> output = [.. loop.Where((v, i) => v != loop[(i + 1) % loop.Count])];
        return output.Count > 0 ? output : [.. loop.Take(1)];
    }

    /// <summary>Loop without the detours that go out to a vertex and straight back along the same edge.</summary>
    public static List<int> WithoutDoublingBack(IReadOnlyList<int> loop)
    {
        List<int> output = [.. loop];
        for (int i = 0; output.Count > 3 && i < output.Count;)
        {
            int n = output.Count;
            if (output[(i + n - 1) % n] != output[(i + 1) % n])
            {
                i++;
                continue;
            }
            output.RemoveAt(i);
            output.RemoveAt(i % output.Count);
            i = 0;
        }
        return output;
    }

    public static List<List<int>>? FromEdges(IReadOnlyList<(int From, int To)> edges)
    {
        var next = new Dictionary<int, int>();
        foreach (var (from, to) in edges)
            if (!next.TryAdd(from, to)) return null; // two edges leave the same vertex
        var loops = new List<List<int>>();
        foreach (var (start, _) in edges)
        {
            var loop = new List<int>();
            int at = start;
            while (next.Remove(at, out int onward))
            {
                loop.Add(at);
                at = onward;
            }
            if (at != start) return null; // the edges don't close
            if (loop.Count > 0) loops.Add(loop);
        }
        return loops;
    }

    /// <summary>Splits a loop that meets itself into simple loops. Edges that the loop runs along in both directions are dropped.</summary>
    public static List<List<int>> SimpleParts(IReadOnlyList<int> loop)
    {
        var directed = new HashSet<(int From, int To)>(DirectedEdges(loop));
        ILookup<int, int> next = DirectedEdges(loop).Where(e => !directed.Contains((e.To, e.From))).ToLookup(e => e.From, e => e.To);
        Dictionary<int, Queue<int>> unused = next.ToDictionary(n => n.Key, n => new Queue<int>(n));
        var loops = new List<List<int>>();
        foreach (int start in next.Select(n => n.Key))
        {
            var path = new List<int> { start };
            while (unused.TryGetValue(path[^1], out Queue<int>? onward) && onward.Count > 0)
            {
                int v = onward.Dequeue(), earlier = path.IndexOf(v);
                if (earlier < 0)
                {
                    path.Add(v);
                    continue;
                }
                if (path.Count - earlier >= 3) loops.Add(path.GetRange(earlier, path.Count - earlier));
                path.RemoveRange(earlier + 1, path.Count - earlier - 1);
            }
        }
        return loops;
    }
}
