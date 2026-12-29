using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HullShaper.Core;
using UnityEngine;
using static HullShaper.Mod.Testing.Words;

namespace HullShaper.Mod.Testing;

/// <summary>The body editor: its toolbar, a scripted pointer, typing in number fields, and the options for beams and import.</summary>
internal sealed class EditorCommands(BodyEditor editor) : ICommandSet
{
    private readonly ScriptedPointer _pointer = new();

    public CommandStep? Find(string[] words) => words switch
    {
        ["editor-scripted"] => _ =>
        {
            editor.Pointer = _pointer;
            return Reply.Ok();
        },
        ["editor-pointer", "move", var x, var y, var snapping] => WhileShown(() => _pointer.MoveTo(ScreenPosition(x, y), Words.Enum<SnapStep>(snapping))),
        ["editor-pointer", "down", var x, var y, var toggle] => WhileShown(() => _pointer.Press(ScreenPosition(x, y), addsToSelection: toggle == "toggle", isDoubleClick: false)),
        ["editor-pointer", "double", var x, var y] => WhileShown(() => _pointer.Press(ScreenPosition(x, y), addsToSelection: false, isDoubleClick: true)),
        ["editor-pointer", "up"] => WhileShown(_pointer.Release),
        ["editor-pointer", "cancel"] => WhileShown(_pointer.PressRight),
        ["editor-click", var command] => WhileShown(() => editor.Panel.Click(Words.Enum<PanelCommand>(command))),
        ["editor-type", var text] => WithSession(session =>
        {
            foreach (char c in text) session.Type(c);
        }),
        ["editor-text-key", var key, var extend] => WithSession(session => session.Press(Words.Enum<TextKey>(key), extend == "extend")),
        ["editor-apply-amounts"] => WithSession(session => session.ApplyAmounts()),
        ["editor-next-amount"] => WithSession(session => session.NextAmount(backwards: false)),
        ["editor-delete"] => WithSession(session => session.DeleteSelected()),
        ["editor-caret-place", var field, var position] => _ => editor.Panel.Amounts.ScreenPositionOf(Int(field), Int(position)) is { } at
            ? Reply.Ok(Text($"{at.x} {at.y}"))
            : Reply.Error("the amount isn't shown"),
        ["editor-project", var x, var y, var z] => WithView(view => view.ToScreen(Point(x, y, z)) is { } at
            ? Reply.Ok(Text($"{at.X} {at.Y}"))
            : Reply.Error("the point is behind the camera")),
        ["editor-state"] => _ => Reply.Ok(State()),
        ["toggle-materials"] => WhileShown(editor.Panel.BeamBar.MaterialList.Toggle),
        ["shows-materials"] => _ => Reply.Ok($"{editor.Panel.BeamBar.MaterialList.IsOpen}"),
        ["beam-options", var material, var fill, var thickness, var direction] => WhileShown(() => SetBeams(
            material.Replace('_', ' '), Number(fill), thickness == "solid" ? null : Int(thickness), Words.Enum<Axis>(direction))),
        ["import-choose", var file] => WithImporter(importer =>
        {
            importer.Choose(file);
            return Reply.Ok();
        }),
        ["import-options", var forward, var up, var length] => WithImporter(importer =>
        {
            importer.SetOptions(new ImportOptions(Words.Enum<ModelAxis>(forward), Words.Enum<ModelAxis>(up), Number(length)));
            return Reply.Ok();
        }),
        ["import-state"] => WithImporter(importer => Reply.Ok(State(importer))),
        ["import-wait"] => constructs => editor.Beams.OpenImporter is { IsBusy: true } ? null : WithImporter(importer => Reply.Ok(State(importer)))(constructs),
        ["body-drawn"] => _ => Reply.Ok(editor.ShownBody() is { } body ? $"{body.Construct.GetName()} faces {body.WithFaces}" : "none"),
        ["body-draw-time"] => _ => editor.ShownBody() is { } body && Camera.main is { } camera
            ? Reply.Ok(DrawTimes(body.Mesh, new UnityView(camera, body.Construct)))
            : Reply.Error("no body is shown"),
        _ => null,
    };

    private CommandStep WhileShown(Action act) => _ =>
    {
        if (!editor.IsShown) return Reply.Error("the editor isn't shown: enter build mode and show the mouse cursor");
        act();
        return Reply.Ok();
    };

    private CommandStep WithSession(Action<EditorSession> act) => _ =>
    {
        if (editor.Session is not { } session) return Reply.Error("the vehicle has no body");
        act(session);
        return Reply.Ok();
    };

    private CommandStep WithView(Func<UnityView, Reply> act) => _ =>
        editor.Focus is { } focus && Camera.main is { } camera ? act(new UnityView(camera, focus.Construct)) : Reply.Error("not in build mode");

    private CommandStep WithImporter(Func<ModelImporter, Reply> act) => _ =>
        editor.Beams.OpenImporter is { } importer ? act(importer) : Reply.Error("the import bar isn't open");

    private void SetBeams(string material, double fill, int? thickness, Axis direction)
    {
        BeamOptions options = editor.Beams.Options;
        options.Material = BeamMaterial.All.FirstOrDefault(m => string.Equals(m.Name, material, StringComparison.OrdinalIgnoreCase))
            ?? throw new FormatException("no material called " + material);
        options.FillThreshold = fill;
        options.ShellThickness = thickness;
        options.Direction = direction;
    }

    private IEnumerable<string> State()
    {
        yield return $"shown {editor.IsShown}";
        yield return "message " + editor.Panel.Message;
        yield return $"body {editor.Session is not null}";
        if (editor.Session is not { } session) yield break;
        yield return $"tool {session.Tool}";
        yield return $"gizmo {session.GizmoMode}";
        yield return $"extrude {session.ExtrudeArmed}";
        yield return $"bodies {session.BodyCount}";
        yield return "selection " + string.Join(" ", session.Selection.Items);
        yield return "amounts " + string.Join(", ", session.Amounts);
        yield return "prompt " + session.Prompt;
        yield return "notice " + session.Notice?.Text;
        yield return "build-mirror " + Text(editor.Focus?.Mirror ?? Core.Symmetry.None);
        yield return $"mirror-refused {editor.MirrorIsRefused}";
        yield return "beams " + (editor.Focus is { } focus ? Describe(editor.Beams.PreviewOn(BodyModule.Of(focus.Construct))) : "off");
        foreach (string line in Summary(session.Mesh)) yield return line;
    }

    private static IEnumerable<string> State(ModelImporter importer) =>
    [
        "files " + string.Join(",", importer.Files),
        "file " + importer.File,
        "options " + importer.Options,
        "status " + importer.Status,
        $"busy {importer.IsBusy}",
        "progress " + (importer.Progress is { } progress ? Text($"{progress.Fraction:0.00} {progress.Stage}") : "none"),
        "beams " + Describe(importer.Beams),
    ];

    private static string Describe(BeamMesh? beams) => beams is { Layout: var layout }
        ? $"{layout.Beams.Count} cells {layout.CellCount} lengths {string.Join(",", layout.Beams.GroupBy(b => b.Length).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"))}"
        : "off";

    /// <summary>Milliseconds that drawing a body takes: the first frame, a later frame, and a later frame without the faces and their grid.</summary>
    private static IEnumerable<string> DrawTimes(BodyMesh mesh, UnityView view)
    {
        const int Repeats = 21;
        using var renderer = new BodyRenderer();
        yield return Text($"first {Time(withFaces: true):0.00}");
        yield return Text($"later {Median(withFaces: true):0.00}");
        yield return Text($"without-faces {Median(withFaces: false):0.00}");

        double Median(bool withFaces) => Enumerable.Range(0, Repeats).Select(_ => Time(withFaces)).OrderBy(t => t).ElementAt(Repeats / 2);
        double Time(bool withFaces)
        {
            var watch = Stopwatch.StartNew();
            renderer.Draw(mesh, view, withFaces);
            return watch.Elapsed.TotalMilliseconds;
        }
    }
}
