using BrilliantSkies.Ftd.Avatar.Build.UndoRedo;
using HullShaper.Core;

namespace HullShaper.Mod;

/// <summary>Step in a construct's undo list that changes its bodies from one mesh to another. A null mesh is no bodies.</summary>
internal sealed class BodyEditCommand : Command
{
    private readonly BodyModule _module;
    private readonly BodyMesh? _before;
    private BodyMesh? _after;

    private BodyEditCommand(MainConstruct main, BodyModule module, BodyMesh? before, BodyMesh? after)
    {
        construct = new SafeConstruct(main);
        _module = module;
        _before = before;
        _after = after;
    }

    public override string Name => "Body edit";

    public static bool CanRecord(MainConstruct main) => main.undoRedo is not null && !IsClient;

    public static BodyEditCommand? Record(MainConstruct main, BodyModule module, BodyMesh? before, BodyMesh? after)
    {
        if (!CanRecord(main)) return null;
        var edit = new BodyEditCommand(main, module, before, after);
        edit.Apply();
        return edit;
    }

    public void Amend(BodyMesh after) => _after = after;

    // The first execution is the edit itself, which the module has already made. Later ones are redos.
    public override void Execute()
    {
        if (!IsFirstExecute) _module.SetWithoutUndo(_after);
        base.Execute();
    }

    public override void Undo()
    {
        _module.SetWithoutUndo(_before);
        base.Undo();
    }

    public override string GetDescription() => _after is null ? "Removing the body" : _before is null ? "Making the body" : "Body edit";

    protected override void ApplyClient() { }

    protected override void ApplyHost() => Container.Register(this);
}
