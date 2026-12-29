using System.Diagnostics.CodeAnalysis;

namespace HullShaper.Core;

public sealed class EditResult
{
    private EditResult(BodyMesh? mesh, Refusal? refusal, double reached)
    {
        Mesh = mesh;
        Refusal = refusal;
        Reached = reached;
    }

    public BodyMesh? Mesh { get; }
    public Refusal? Refusal { get; }

    /// <summary>The fraction of a move that was made before it stopped at a surface and joined it.</summary>
    internal double Reached { get; }

    [MemberNotNullWhen(true, nameof(Mesh))]
    [MemberNotNullWhen(false, nameof(Refusal))]
    public bool IsApplied => Mesh is not null;

    internal static EditResult Applied(BodyMesh mesh, double reached = 1) => new(mesh, null, reached);

    public static implicit operator EditResult(Refusal refusal) => new(null, refusal, 0);
}
