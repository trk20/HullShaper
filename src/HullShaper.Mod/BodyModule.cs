using BrilliantSkies.Common.Modules;
using BrilliantSkies.Core.Id;
using BrilliantSkies.Core.JsonPlus;
using BrilliantSkies.Core.Logger;
using BrilliantSkies.Modding;
using HullShaper.Core;

namespace HullShaper.Mod;

public interface IBodyModuleRestricted : IRestrictedModuleInterface;

public interface IBodyModule : IBodyModuleRestricted, IFullModuleInterface
{
    BodyModule Module { get; }
}

/// <summary>
/// Construct module that holds a vehicle's bodies. 
/// The game creates one for each main construct and saves it in the construct's blueprint data. 
/// Making, editing and removing bodies are steps in the construct's undo list.
/// </summary>
[ConstructModule(typeof(IBodyModule), typeof(IBodyModuleRestricted))]
public sealed class BodyModule(MainConstruct construct) : MainConstructModule(construct), IBodyModule, IMeshDocument
{
    private const string SaveKey = "HullShaper.Mesh";

    private readonly BodyMesh _emptyMesh = BodyMesh.Empty(Symmetry.None);
    private BodyEditCommand? _lastEdit;
    private string? _unreadableSave;

    public BodyModule Module => this;
    public MainConstruct Construct => _construct;
    public BodyMesh? Mesh { get; private set; }

    public Refusal? LoadProblem { get; private set; }

    // An undo can remove the bodies while an editor session is still open on them.
    BodyMesh IMeshDocument.Current => Mesh ?? _emptyMesh;

    public bool CanUndoChanges => BodyEditCommand.CanRecord(_construct);

    public static BodyModule Of(MainConstruct construct) => construct.MainModuleDictionary.GetInterface<IBodyModule>().Module;

    public void Commit(BodyMesh mesh) => Change(mesh);

    public void Amend(BodyMesh mesh)
    {
        Mesh = mesh;
        _lastEdit?.Amend(mesh);
    }

    public void Remove() => Change(null);

    public void SetWithoutUndo(BodyMesh? mesh) => Mesh = mesh;

    private void Change(BodyMesh? mesh)
    {
        BodyMesh? before = Mesh;
        if (ReferenceEquals(before, mesh)) return;
        Mesh = mesh;
        _lastEdit = BodyEditCommand.Record(_construct, this, before, mesh);
    }

    public override void Save(MiscDataSerialisation serialiser)
    {
        // Data that couldn't be loaded is saved again unchanged, so that it isn't lost.
        if ((Mesh is { } mesh ? MeshFile.Write(mesh) : _unreadableSave) is { } json) serialiser.DumpBytes(SaveKey, json);
    }

    public override void LoadPublicAfterBlocks(MiscDataSerialisation serialiser, ConfigurationManagerComponentLinker linker)
    {
        if (!serialiser.JsonDictionary.TryGetValue(SaveKey, out string json)) return;
        EditResult loaded = MeshFile.Read(json);
        Mesh = loaded.Mesh;
        LoadProblem = loaded.Refusal;
        if (loaded.IsApplied) return;
        _unreadableSave = json;
        AdvLogger.LogWarning($"[HullShaper] the saved body of {_construct.GetName()} couldn't be loaded: {loaded.Refusal}", LogOptions.None);
    }

    protected override void CleanUp(CleanUpPhase phase) { }
}
