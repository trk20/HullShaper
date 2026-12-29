using System;
using System.IO;
using System.Linq;
using HullShaper.Core;
using static HullShaper.Mod.Testing.Words;

namespace HullShaper.Mod.Testing;

/// <summary>Edits that go straight to a construct's bodies, without the editor.</summary>
internal sealed class BodyCommands : ICommandSet
{
    public CommandStep? Find(string[] words) => words switch
    {
        ["body-box", var id, var symmetry, var x0, var y0, var z0, var x1, var y1, var z1] =>
            Constructs.On(id, construct => Commit(BodyModule.Of(construct), BodyMesh.Box(Symmetry(symmetry), Point(x0, y0, z0), Point(x1, y1, z1)))),
        ["body-load", var id, var path] => Constructs.On(id, construct => File.Exists(path)
            ? Commit(BodyModule.Of(construct), MeshFile.Read(File.ReadAllText(path)))
            : Reply.Error("no file at " + path)),
        ["body-save", var id, var path] => OnMesh(id, (_, mesh) =>
        {
            File.WriteAllText(path, MeshFile.Write(mesh));
            return Reply.Ok(path);
        }),
        ["body-info", var id] => OnMesh(id, (_, mesh) => Reply.Ok(Summary(mesh))),
        ["body-mesh", var id] => OnMesh(id, (_, mesh) => Reply.Ok(
            mesh.Vertices.Select(v => Text($"v {v.Key} {v.Value.X} {v.Value.Y} {v.Value.Z}"))
                .Concat(mesh.Faces.Select(f => $"f {f.Key} {string.Join(" ", f.Value.Loop)}")))),
        ["body-move", var id, var dx, var dy, var dz, .. var vertices] => Edit(id, mesh => mesh.Move(vertices.Select(Int), Point(dx, dy, dz))),
        ["body-extrude", var id, var dx, var dy, var dz, .. var faces] => Edit(id, mesh => mesh.Extrude(faces.Select(Int), Point(dx, dy, dz))),
        ["body-draw", var id, var face, var kind, .. var coordinates] => Edit(id, mesh => mesh.Draw(Int(face), Shape(kind, coordinates))),
        ["body-remove", var id] => OnMesh(id, (module, _) =>
        {
            module.Remove();
            return Reply.Ok();
        }),
        _ => null,
    };

    private static CommandStep Edit(string id, Func<BodyMesh, EditResult> edit) => OnMesh(id, (module, mesh) => Commit(module, edit(mesh)));

    private static CommandStep OnMesh(string id, Func<BodyModule, BodyMesh, Reply> act) => Constructs.On(id, construct =>
        BodyModule.Of(construct) is { Mesh: { } mesh } module ? act(module, mesh) : Reply.Error("the construct has no body"));

    private static Reply Commit(BodyModule module, EditResult result)
    {
        if (!result.IsApplied) return Reply.Error("refused " + result.Refusal.Reason);
        module.Commit(result.Mesh);
        return Reply.Ok(Summary(result.Mesh));
    }
}
