using System.Collections.Generic;

namespace HullShaper.Mod.Testing;

internal sealed class Reply
{
    private Reply(string outcome, IEnumerable<string> data)
    {
        Outcome = outcome;
        Data = data;
    }

    public string Outcome { get; }
    public IEnumerable<string> Data { get; }

    public static Reply Ok(params string[] data) => new("ok", data);
    public static Reply Ok(IEnumerable<string> data) => new("ok", data);
    public static Reply Error(string message) => new("error " + message, []);
}
