using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HullShaper.Core;

/// <summary>
/// Text fields for the values of an edit. The active field starts with its number selected, so typing replaces it, and
/// moving the caret first edits the number instead. The pointer sets the values that nothing is typed for.
/// </summary>
/// <param name="values">Gives the edit's current values.</param>
internal sealed class TypedAmounts(IReadOnlyList<AmountField> fields, Func<IReadOnlyList<double>> values)
{
    private const int MostCharacters = 12;

    private readonly string?[] _typed = new string?[fields.Count];
    private int _active;

    // Null while the whole number is selected, which it stays while the pointer changes it.
    private TextSelection? _selection;

    /// <summary>Placing the caret in a field already counts as typing.</summary>
    public bool IsTyping => _selection is not null || _typed.Any(t => t is not null);

    public Refusal? Refusal => fields.Where((f, i) => !f.AllowsNegative && Parsed(i) <= 0).Any() ? Refusal.NotPositive : null;

    public IReadOnlyList<Amount> Shown => [.. fields.Select((f, i) => new Amount(i, f.Name, f.Axis, TextOf(i), f.Unit, i == _active ? Selection : null))];

    public string SelectedText => TextOf(_active).Substring(Selection.Start, Selection.End - Selection.Start);

    /// <summary>Backspace deletes backwards. Characters that would leave something other than a number are ignored.</summary>
    public void Type(char c)
    {
        if (c == '\b') Delete(before: 1, after: 0);
        else Replace(Selection.Start, Selection.End, c == ',' ? "." : c.ToString());
    }

    public void Press(TextKey key, bool extend)
    {
        TextSelection now = Selection;
        int length = TextOf(_active).Length;
        switch (key)
        {
            case TextKey.Left: MoveTo(now.IsEmpty || extend ? now.Caret - 1 : now.Start, extend); break;
            case TextKey.Right: MoveTo(now.IsEmpty || extend ? now.Caret + 1 : now.End, extend); break;
            case TextKey.Home: MoveTo(0, extend); break;
            case TextKey.End: MoveTo(length, extend); break;
            case TextKey.Delete: Delete(before: 0, after: 1); break;
            case TextKey.SelectAll: _selection = new TextSelection(0, length); break;
        }
    }

    public void PlaceCaret(int field, int position, bool extend)
    {
        bool extends = extend && field == _active;
        _active = field;
        MoveTo(position, extends);
    }

    public void Next(bool backwards) => Select((_active + (backwards ? fields.Count - 1 : 1)) % fields.Count);

    public void Select(int field)
    {
        _active = field;
        _selection = null;
    }

    public double? Value(int value)
    {
        for (int i = 0; i < fields.Count; i++)
            if (fields[i].Value == value && Parsed(i) is { } number) return number / fields[i].PerValue;
        return null;
    }

    private TextSelection Selection
    {
        get
        {
            int length = TextOf(_active).Length;
            return _selection is var (anchor, caret) ? new TextSelection(Math.Min(anchor, length), Math.Min(caret, length)) : new TextSelection(0, length);
        }
    }

    private void MoveTo(int position, bool extend)
    {
        int anchor = Selection.Anchor, caret = Math.Clamp(position, 0, TextOf(_active).Length);
        _selection = new TextSelection(extend ? anchor : caret, caret);
    }

    private void Delete(int before, int after)
    {
        TextSelection now = Selection;
        if (!now.IsEmpty) Replace(now.Start, now.End, "");
        else Replace(Math.Max(0, now.Caret - before), Math.Min(TextOf(_active).Length, now.Caret + after), "");
    }

    private void Replace(int start, int end, string with)
    {
        string text = TextOf(_active), changed = text.Substring(0, start) + with + text.Substring(end);
        if (changed == text && start == end) return;
        if (with.Length > 0 && !(changed.Length <= MostCharacters && CouldBeNumber(changed, fields[_active].AllowsNegative))) return;
        for (int i = 0; i < fields.Count; i++)
            if (fields[i].Value == fields[_active].Value) _typed[i] = null;
        _typed[_active] = changed;
        _selection = new TextSelection(start + with.Length, start + with.Length);
    }

    private static bool CouldBeNumber(string text, bool allowsNegative)
    {
        string digits = allowsNegative && text.StartsWith("-", StringComparison.Ordinal) ? text.Substring(1) : text;
        return digits.All(c => c is '.' or (>= '0' and <= '9')) && digits.Count(c => c == '.') <= 1;
    }

    private string TextOf(int field)
    {
        if (_typed[field] is { } typed) return typed;
        double number = values()[fields[field].Value] * fields[field].PerValue;
        // Adding 0.0 turns -0 into 0, so that it isn't shown as "-0".
        return (Math.Round(number, 3) + 0.0).ToString("0.###", CultureInfo.InvariantCulture);
    }

    private double? Parsed(int field) =>
        double.TryParse(_typed[field], NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out double number) ? number : null;
}
