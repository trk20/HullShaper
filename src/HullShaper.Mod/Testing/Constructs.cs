using System;
using System.Collections.Generic;
using System.Linq;

namespace HullShaper.Mod.Testing;

/// <summary>Commands name constructs by their unique id.</summary>
internal static class Constructs
{
    /// <summary>Command that runs once on a construct.</summary>
    public static CommandStep On(string id, Func<MainConstruct, Reply> act) => constructs =>
        Find(constructs, id) is { } construct ? act(construct) : NotFound(id);

    /// <summary>Command that runs once a frame on a construct until it replies.</summary>
    public static CommandStep UntilReply(string id, Func<MainConstruct, Reply?> step) => constructs =>
        Find(constructs, id) is { } construct ? step(construct) : NotFound(id);

    public static string Describe(MainConstruct construct) => $"{construct.UniqueId}\t{construct.GetName()}\t{construct.myTransform.position}";

    private static MainConstruct? Find(IReadOnlyList<MainConstruct> constructs, string id) =>
        int.TryParse(id, out int uniqueId) ? constructs.FirstOrDefault(c => c.UniqueId == uniqueId) : null;

    private static Reply NotFound(string id) => Reply.Error("no construct with id " + id);
}
