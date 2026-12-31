using System;
using System.IO;
using System.Linq;
using Assets.Scripts;
using Assets.Scripts.Persistence;
using BrilliantSkies.Core.FilesAndFolders;
using BrilliantSkies.Core.Types;
using BrilliantSkies.Core.UniverseRepresentation;
using BrilliantSkies.Ftd.Persistence.Inits;
using BrilliantSkies.Ftd.Planets.Instances;
using BrilliantSkies.Ftd.Planets.Instances.Headers;
using BrilliantSkies.Modding;
using BrilliantSkies.Modding.Containers;
using BrilliantSkies.Modding.Types;
using UnityEngine;
using static HullShaper.Mod.Testing.Words;

namespace HullShaper.Mod.Testing;

/// <summary>The game itself and the vehicles in it: spawning, saving, counting blocks, screenshots and quitting.</summary>
internal sealed class VehicleCommands : ICommandSet
{
    private static readonly Guid
        VehicleItem = new("e63040c9-0027-4fd3-be30-67fe3e950140"),
        TurretItem = new("05537cc1-9df6-4395-a3d4-1db6226c62b5");

    public CommandStep? Find(string[] words) => words switch
    {
        // The game's singletons are still being made early in startup, so their absence means "not yet".
        ["wait-for-designer"] => _ => ModeChanger.Instance is { IsChanging: false } && InstanceSpecification.i?.Header?.Type == InstanceType.Designer ? Reply.Ok() : null,
        ["quit-game"] => _ =>
        {
            Application.Quit();
            return Reply.Ok();
        },
        ["save-screenshot", var path] => SaveScreenshot(path),
        ["set-window-size", var width, var height] => SetWindowSize(Int(width), Int(height)),
        ["list-constructs"] => constructs => Reply.Ok(constructs.Select(Constructs.Describe)),
        ["spawn-blueprint", var path, var x, var y, var z] => _ => SpawnBlueprint(path, new Vector3(Float(x), Float(y), Float(z))),
        ["spawn-vehicle", var name, var x, var y, var z] => _ => SpawnVehicle(name, new Vector3(Float(x), Float(y), Float(z))),
        ["add-turret", var id, var x, var y, var z] => Constructs.On(id, construct => AddTurret(construct, new Vector3i(Int(x), Int(y), Int(z)))),
        ["remove-construct", var id] => Constructs.On(id, construct =>
        {
            construct.DestroyCompletely(DestroyReason.Wiped);
            return Reply.Ok();
        }),
        ["construct-blocks", var id] => Constructs.On(id, construct => Reply.Ok($"{construct.AllBasics.AliveAndDead.Count}")),
        ["save-blueprint", var id, var path] => Constructs.On(id, construct =>
            BlueprintConverter.Convert(construct) is { } blueprint && new BlueprintFile(new FilesystemFileSource(path)).Save(blueprint)
                ? Reply.Ok(path)
                : Reply.Error("game failed to save " + path)),
        _ => null,
    };

    /// <summary>Resize the game's window, and reply once it has the new size.</summary>
    private static CommandStep SetWindowSize(int width, int height)
    {
        const float LongestResize = 5;
        float start = Time.unscaledTime;
        Screen.SetResolution(width, height, FullScreenMode.Windowed);
        return _ => (Screen.width, Screen.height) == (width, height) ? Reply.Ok()
            : Time.unscaledTime - start > LongestResize ? Reply.Error($"the window is still {Screen.width} x {Screen.height}")
            : null;
    }

    /// <summary>Capture the game view, and reply once the file has stopped growing, because the game writes it after this returns.</summary>
    private static CommandStep SaveScreenshot(string path)
    {
        long lastSize = 0;
        File.Delete(path);
        ScreenCapture.CaptureScreenshot(path);
        return _ =>
        {
            var file = new FileInfo(path);
            long size = file.Exists ? file.Length : 0;
            bool isWritten = size > 0 && size == lastSize;
            lastSize = size;
            return isWritten ? Reply.Ok(path) : null;
        };
    }

    private static Reply SpawnBlueprint(string path, Vector3 framePosition)
    {
        if (!File.Exists(path)) return Reply.Error("no blueprint at " + path);
        if (new BlueprintFile(new FilesystemFileSource(path)).Load() is not { } blueprint) return Reply.Error("game failed to read " + path);
        const SpawnInstructions Instructions = SpawnInstructions.IgnoreDamage | SpawnInstructions.Creative | SpawnInstructions.KeepAiMode;
        return Spawn(new Blueprint2Construct(blueprint, Instructions) { AssignNameToForce = true }, framePosition);
    }

    /// <summary>Spawn a vehicle made of a single block at its origin, as the designer's "New vehicle" is made.</summary>
    private static Reply SpawnVehicle(string name, Vector3 framePosition) =>
        Spawn(new NewPlayerVehicleVehicleSpawning(VehicleItem, SpawnInstructions.Creative) { AssignNameToForce = true, NewVehicleName = name }, framePosition);

    private static Reply Spawn(IConstructMaker maker, Vector3 framePosition)
    {
        Vector3d position = PlanetList.MainFrame.FramePositionToUniversalPosition(framePosition);
        MainConstruct? construct = new BlueprintInitialisation().Run(new BlueprintPositioning(position, Quaternion.identity), maker, GAME_STATE.MyTeam);
        return construct is null ? Reply.Error("game failed to spawn the vehicle") : Reply.Ok(Constructs.Describe(construct));
    }

    /// <summary>Add a turret whose base is 3 m square, with its centre at a block position.</summary>
    private static Reply AddTurret(MainConstruct construct, Vector3i at)
    {
        ItemDefinition turret = Configured.i.Get<ModificationComponentContainerItem>().Find(TurretItem, out bool found);
        if (!found) return Reply.Error("the game has no such turret");
        return construct.AllBasics.AddSubConstructable(turret.LoadSubConstruct(construct.CreatorDetails.Copy()), at, Quaternion.identity, 0)
            ? Reply.Ok()
            : Reply.Error("another block is in the way");
    }
}
