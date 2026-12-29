using System;
using HullShaper.Core;

namespace HullShaper.Mod;

/// <summary>Messages for the player that are each shown for a few seconds or until a newer one replaces it.</summary>
internal sealed class Notices(Func<float> now)
{
    private const float Seconds = 3.5f;

    private (string Text, float Since)? _latest;
    private Notice? _lastFromSession;

    public string? Current => _latest is var (text, since) && now() - since < Seconds ? text : null;

    public void Add(string text) => _latest = (text, now());

    public void AddFrom(EditorSession session)
    {
        if (session.Notice is not { } notice || ReferenceEquals(notice, _lastFromSession)) return;
        _lastFromSession = notice;
        Add(notice.Text);
    }
}
