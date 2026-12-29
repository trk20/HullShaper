namespace HullShaper.Core;

/// <summary>Text field for a value of an edit. Several fields can show the same value in different units, such as a size and a scale factor.</summary>
/// <param name="Value">Index of the edit's value that the field shows.</param>
/// <param name="PerValue">What the value is multiplied by to give the number in the field.</param>
internal readonly record struct AmountField(string Name, Axis? Axis, string Unit, int Value, double PerValue = 1, bool AllowsNegative = false)
{
    public static AmountField Distance(Axis axis, int value) => new(axis.ToString(), axis, " m", value, AllowsNegative: true);
    public static AmountField Size(Axis axis, int value, double perValue = 1) => new(axis.ToString(), axis, " m", value, perValue);
    public static AmountField Length(int value) => new("", null, " m", value);
    public static AmountField Factor(int value) => new("×", null, "", value);
    public static AmountField Angle(int value) => new("", null, "°", value, AllowsNegative: true);
}
