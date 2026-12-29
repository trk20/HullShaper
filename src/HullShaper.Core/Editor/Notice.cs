namespace HullShaper.Core;

/// <summary>Brief message for the player. Repeats of a message are separate notices, so that they show again.</summary>
public sealed class Notice(string text)
{
    public string Text { get; } = text;
}
