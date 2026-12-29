namespace HullShaper.Core.Tests;

internal sealed class TestDocument(BodyMesh initial) : IMeshDocument
{
    private readonly Stack<BodyMesh> _before = new();

    public BodyMesh Current { get; private set; } = initial;
    public int UndoSteps => _before.Count;

    public void Commit(BodyMesh mesh)
    {
        _before.Push(Current);
        Current = mesh;
    }

    public void Amend(BodyMesh mesh) => Current = mesh;

    public void Remove() => Commit(BodyMesh.Empty(Current.Symmetry));

    public void Undo() => Current = _before.Pop();
}
