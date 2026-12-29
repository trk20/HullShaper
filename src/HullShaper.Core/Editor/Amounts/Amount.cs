namespace HullShaper.Core;

/// <summary>Amount as it is shown, such as "X", "5" and " m". The text is the number, or what has been typed so far.</summary>
/// <param name="Name">Empty if the unit already says what the amount is of.</param>
/// <param name="Axis">The axis whose colour the name takes.</param>
/// <param name="Selection">Set only for the amount that is being typed in.</param>
public readonly record struct Amount(int Field, string Name, Axis? Axis, string Text, string Unit, TextSelection? Selection)
{
    public override string ToString() => $"{(Name.Length > 0 ? Name + " " : "")}{Text}{Unit}";
}
