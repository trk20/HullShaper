using System;
using System.Collections.Generic;

namespace HullShaper.Core;

/// <summary>Edit whose amounts can be typed: a gizmo drag or a shape being drawn.</summary>
internal interface IEditInProgress
{
    IReadOnlyList<Amount> Amounts { get; }

    bool IsTyping { get; }

    string SelectedText { get; }

    Refusal? Refusal { get; }

    void EditAmounts(Action<TypedAmounts> edit);
}
