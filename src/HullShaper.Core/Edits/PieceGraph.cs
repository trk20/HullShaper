using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Core;

/// <summary>Pieces of lines on a face as a graph, in which the face's outline counts as connected everywhere.</summary>
internal static class PieceGraph
{
    public static IEnumerable<int> Nodes(IEnumerable<Edge> pieces) => pieces.SelectMany(p => new[] { p.Low, p.High }).Distinct();

    /// <summary>The pieces in groups that are connected through nodes off the outline.</summary>
    public static List<List<Edge>> Groups(IEnumerable<Edge> pieces, Func<int, bool> isOnOutline)
    {
        var groups = new List<List<Edge>>();
        foreach (Edge piece in pieces)
        {
            List<int> joints = [.. new[] { piece.Low, piece.High }.Where(n => !isOnOutline(n))];
            List<List<Edge>> touching = [.. groups.Where(g => g.Any(p => joints.Contains(p.Low) || joints.Contains(p.High)))];
            groups.RemoveAll(touching.Contains);
            groups.Add([.. touching.SelectMany(g => g), piece]);
        }
        return groups;
    }

    /// <summary>The pieces without those that hang from the rest at a single node, away from the outline.</summary>
    public static List<Edge> WithoutPendants(IReadOnlyList<Edge> pieces, Func<int, bool> isOnOutline)
    {
        List<int> onOutline = [.. Nodes(pieces).Where(isOnOutline)];
        HashSet<Edge> kept = [.. pieces];
        foreach (int joint in Nodes(pieces).Where(n => !isOnOutline(n)))
        {
            HashSet<int> reached = Reached(onOutline, [.. pieces.Where(p => p.Low != joint && p.High != joint).Select(p => (p.Low, p.High))]);
            kept.RemoveWhere(p => !reached.Contains(p.Low) && !reached.Contains(p.High));
        }
        return [.. pieces.Where(kept.Contains)];
    }

    /// <summary>The pieces that are part of a closed loop.</summary>
    public static IEnumerable<Edge> Closed(IReadOnlyList<Edge> pieces, Func<int, bool> isOnOutline)
    {
        const int Outline = -1;
        return pieces.Where(piece => Reached([Node(piece.Low)], [.. pieces.Where(p => !p.Equals(piece)).Select(p => (Node(p.Low), Node(p.High)))]).Contains(Node(piece.High)));

        int Node(int n) => isOnOutline(n) ? Outline : n;
    }

    private static HashSet<int> Reached(IEnumerable<int> starts, List<(int A, int B)> links)
    {
        HashSet<int> reached = [.. starts];
        while (links.FindAll(l => reached.Contains(l.A) != reached.Contains(l.B)) is { Count: > 0 } onward)
            foreach (var (a, b) in onward) reached.UnionWith([a, b]);
        return reached;
    }
}
