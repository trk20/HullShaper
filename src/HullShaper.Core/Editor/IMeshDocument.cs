namespace HullShaper.Core;

/// <summary>Keeps the mesh that an editor session edits. Each commit is an undo step.</summary>
public interface IMeshDocument
{
    BodyMesh Current { get; }

    void Commit(BodyMesh mesh);

    /// <summary>Change the result of the last commit, as part of the same undo step.</summary>
    void Amend(BodyMesh mesh);

    /// <summary>Remove all of the bodies, as an undo step.</summary>
    void Remove();
}
