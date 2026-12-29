using System;
using System.Collections.Generic;
using System.Linq;
using BrilliantSkies.Ftd.Avatar.Build;
using BrilliantSkies.Ui.Consoles.Examples;
using BrilliantSkies.Ui.Displayer;
using InControl;
using UnityEngine;
using static HullShaper.Mod.Testing.Words;

namespace HullShaper.Mod.Testing;

/// <summary>The game's build mode: entering and leaving it, its camera, mirror, marker, undo and build tool, and the player's keys.</summary>
internal sealed class BuildModeCommands(BodyEditor editor, FrameSpreadWork blockWork) : ICommandSet
{
    private const int StillFramesToSettle = 10, FramesToSeeKeys = 5;
    private const float FreezeAltitude = 60;

    public CommandStep? Find(string[] words) => words switch
    {
        ["build-on", var id] => BuildOn(id),
        ["build-off"] => InBuildMode(build =>
        {
            build.StopBuildMode(StopBuildModeType.ManualInOut);
            return Reply.Ok();
        }),
        ["build-mirror", var mode] => InBuildMode(build => SetMirror(build, mode)),
        ["build-camera", var yaw, var pitch] => TurnCamera(Float(yaw), Float(pitch), null),
        ["build-camera", var yaw, var pitch, var distance] => TurnCamera(Float(yaw), Float(pitch), Float(distance)),
        ["build-marker"] => InBuildMode(build => Reply.Ok(build.GetBuildMarkerLocalPosition() is var at ? $"{at.x} {at.y} {at.z}" : "")),
        ["build-undo"] => InBuildMode(build => Undo(build, undo: true)),
        ["build-redo"] => InBuildMode(build => Undo(build, undo: false)),
        ["blocks-wait"] => _ => blockWork.Progress is null ? Reply.Ok() : null,
        ["blocks-progress"] => _ => Reply.Ok(blockWork.Progress is { } progress ? Text($"{progress.Fraction:0.00} {progress.Stage}") : "none"),
        ["held-block"] => InBuildMode(build => Reply.Ok(build.BuildingWith.Item?.DisplayName.ToString() ?? "none")),
        ["held-prefab"] => InBuildMode(build => Reply.Ok(HeldPrefab(build))),
        ["keys", .. var held] => HoldKeys(held),
        ["middle-click"] => MiddleClick(),
        ["open-key-options"] => _ => OpenKeyOptions(),
        _ => null,
    };

    private static CommandStep InBuildMode(Func<cBuild, Reply> act) => _ =>
        cBuild.GetSingleton() is { } build && build.IsActive() ? act(build) : Reply.Error("not in build mode");

    /// <summary>Replies once the editor is on the construct with the mouse cursor shown.</summary>
    private CommandStep BuildOn(string id)
    {
        bool started = false;
        int steadyFrames = 0;
        return Constructs.UntilReply(id, construct =>
        {
            if (!started)
            {
                if (construct.AllBasics.AliveAndDead.Blocks.FirstOrDefault() is not { } block) return Reply.Error("the construct has no blocks to build on");
                cBuild.GetSingleton().SwapToBuildOnThis(block);
                // At a set altitude, because freezing otherwise lifts the vehicle a little at a time until it clears the waves, which moves it under the pointer.
                construct.Settings.UseCustomFreezeHeight = true;
                construct.Settings.FreezeHeight = FreezeAltitude;
                ConstructableChangeSync.Instance.FreezeVehicle(construct, freezeIt: true);
                GamePrivates.ShowCursorInBuildMode();
                started = true;
                return null;
            }
            steadyFrames = editor.IsShown && editor.Focus?.Construct == construct ? steadyFrames + 1 : 0;
            return steadyFrames >= StillFramesToSettle ? Reply.Ok() : null;
        });
    }

    /// <summary>Turn the build mirror off, or on through the middle of the vehicle's blocks, as its keys do.</summary>
    private static Reply SetMirror(cBuild build, string mode)
    {
        var mirror = build.buildMarker.mirror;
        switch (mode)
        {
            case "off": mirror.TurnMirrorOff(); break;
            case "vertical": mirror.TurnCentralMirrorOn(build.GetC(), byBlockCount: false); break;
            case "horizontal": mirror.SetHorizontalMirrorCentral(build.GetC()); break;
            default: return Reply.Error("the mirror mode is off, vertical or horizontal");
        }
        return Reply.Ok();
    }

    /// <summary>
    /// Turns the camera around the build marker. Yaw is from the vehicle's heading, and pitch is how far the camera looks down.
    /// Replies once the camera has stopped moving.
    /// </summary>
    private static CommandStep TurnCamera(float yaw, float pitch, float? distance)
    {
        bool isTurned = false;
        Vector3 lastPosition = Vector3.positiveInfinity;
        int stillFrames = 0;
        return _ =>
        {
            if (cBuild.GetSingleton() is not { buildCameraMode: { } camera } build || !build.IsActive()) return Reply.Error("not in build mode");
            if (!isTurned)
            {
                camera.x = yaw;
                camera.y = pitch;
                if (distance is { } metres) GamePrivates.SetZoom(camera, metres);
                isTurned = true;
                return null;
            }
            Vector3 position = Camera.main.transform.position;
            stillFrames = (position - lastPosition).sqrMagnitude < 1e-6f ? stillFrames + 1 : 0;
            lastPosition = position;
            return stillFrames >= StillFramesToSettle ? Reply.Ok() : null;
        };
    }

    private static Reply Undo(cBuild build, bool undo)
    {
        build.UndoOrRedo(undoPressed: undo, redoPressed: !undo);
        return Reply.Ok();
    }

    private static string HeldPrefab(cBuild build)
    {
        var held = build.BuildingWith;
        if (held.Mode != BuildingWithMode.Prefab || !held.Prefab.IsValid) return "none";
        var size = held.Prefab.Dimensions;
        return Text($"blocks {held.Prefab.Blueprint.BlockIds.Length} size {size.x} {size.y} {size.z} name {held.Prefab.Name}");
    }

    /// <summary>Lets go of any other keys. Replies after both the game and the mod have seen the keys.</summary>
    private static CommandStep HoldKeys(IReadOnlyList<string> names)
    {
        int frames = 0;
        return _ =>
        {
            if (frames == 0) ScriptedKeyboard.Install().Held = [.. names.Select(Words.Enum<Key>)];
            return ++frames > FramesToSeeKeys ? Reply.Ok() : null;
        };
    }

    /// <summary>Shows or hides the mouse cursor, then waits for the editor to see it.</summary>
    private CommandStep MiddleClick()
    {
        bool? shown = null;
        return _ =>
        {
            if (shown is null)
            {
                shown = !StaticOptionsManager.ShowMouseCursor;
                StaticOptionsManager.SetMouseCursorActive(shown.Value, MouseCursorModeChangeSource.Manual);
                return null;
            }
            return editor.Focus?.CursorShown == shown ? Reply.Ok() : null;
        };
    }

    private static Reply OpenKeyOptions()
    {
        var menu = new FtdOptionsMenuUi(new OptionsMenu());
        menu.ActivateGui(GuiActivateType.Stack);
        return menu.Windows[0].SelectMatchingScreen(screen => screen is BodyKeysScreen) ? Reply.Ok() : Reply.Error("the options menu has no tab for the mod's keys");
    }
}
