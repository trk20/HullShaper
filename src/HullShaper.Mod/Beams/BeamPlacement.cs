using System;
using System.Linq;
using BrilliantSkies.Core;
using BrilliantSkies.Core.Constants;
using BrilliantSkies.Core.Types;
using BrilliantSkies.Ftd.Avatar.Build;
using BrilliantSkies.Ftd.Avatar.Build.UndoRedo;
using BrilliantSkies.Modding;
using BrilliantSkies.Modding.Containers;
using BrilliantSkies.Modding.Types;
using HullShaper.Core;
using UnityEngine;

namespace HullShaper.Mod;

/// <summary>Turns a beam layout into the game's blocks, either on the construct or as a prefab on the build tool.</summary>
internal static class BeamPlacement
{
    private static readonly Refusal NothingToPlace = new("No blocks to place");

    /// <summary>Placing is a single step in the construct's undo list.</summary>
    /// <param name="finished">Called when placing ends, unless it is cancelled or undone first.</param>
    /// <returns>Null if placing has started.</returns>
    public static Refusal? Place(MainConstruct construct, BeamLayout layout, BeamMaterial material, FrameSpreadWork work, Action<PlacingResult> finished)
    {
        if (layout.Beams.Count == 0) return NothingToPlace;
        // Only the game's own prefab placement is sent to the other players.
        if (!Net.IsDisconnected) return PlaceAsPrefab(construct, layout, material, finished);
        Outcome<ItemDefinition[]> items = FindItems(material);
        if (items.IsRefused) return items.Refusal;
        new PlaceBeamsCommand(construct, layout, items.Value, TurnedAlong(layout.Direction), Describe(material), work, finished).Apply();
        return null;
    }

    /// <summary>
    /// Put the beams on the build tool as a prefab, as copying blocks does, so the player can place them anywhere or
    /// save them from the game's prefab panel.
    /// </summary>
    public static Refusal? HoldAsPrefab(cBuild build, MainConstruct construct, BeamLayout layout, BeamMaterial material)
    {
        if (layout.Beams.Count == 0) return NothingToPlace;
        var (min, size) = Extent(layout);
        // The game's prefabs run up and forward from the build marker, and are centred across it.
        var offset = new Vector3(-((size.x - 1) / 2) - min.x, -min.y, -min.z);
        Outcome<Blueprint> blueprint = MakeBlueprint(construct, layout, material, offset);
        if (blueprint.IsRefused) return blueprint.Refusal;
        blueprint.Value.MaxCords = size;
        build.SetLoadPrefab(new SavedSubObject(blueprint.Value));
        return null;
    }

    /// <summary>Name for messages, such as "metal beams".</summary>
    public static string Describe(BeamMaterial material) => $"{material.Name.ToLowerInvariant()} beams";

    private static Refusal? PlaceAsPrefab(MainConstruct construct, BeamLayout layout, BeamMaterial material, Action<PlacingResult> finished)
    {
        // The layout's positions are already the construct's own, so the prefab is placed at the origin without turning.
        Outcome<Blueprint> blueprint = MakeBlueprint(construct, layout, material, offset: Vector3.zero);
        if (blueprint.IsRefused) return blueprint.Refusal;
        new PrefabCommand(blueprint.Value, construct, new Vector3i(0, 0, 0), Quaternion.identity).Apply();
        finished(new PlacingResult(layout.Beams.Count, layout.Beams.Count, Blocked: 0, Describe(material), RanOut: false, IsRepeat: false));
        return null;
    }

    private static Outcome<Blueprint> MakeBlueprint(MainConstruct construct, BeamLayout layout, BeamMaterial material, Vector3 offset)
    {
        Outcome<ItemDefinition[]> items = FindItems(material);
        if (items.IsRefused) return items.Refusal;
        Quaternion rotation = TurnedAlong(layout.Direction);
        var blueprint = new Blueprint(construct.CreatorDetails)
        {
            blueprintName = $"Body beams ({material.Name.ToLowerInvariant()})",
            BLP = [.. layout.Beams.Select(b => new Vector3(b.Start.X, b.Start.Y, b.Start.Z) + offset)],
            BCI = new int[layout.Beams.Count],
            BlockIds = [.. layout.Beams.Select(b => items.Value[b.Length - 1].ComponentId.RuntimeId)],
            GameVersion = Get.Game.VersionStringWithBuild,
            AliveCount = layout.Beams.Count,
        };
        blueprint.SetBLR([.. layout.Beams.Select(_ => rotation)]);
        return blueprint;
    }

    /// <summary>In order of length, starting with the 1 m block.</summary>
    private static Outcome<ItemDefinition[]> FindItems(BeamMaterial material)
    {
        var all = Configured.i.Get<ModificationComponentContainerItem>();
        var items = new ItemDefinition[BeamLayout.LongestBeam];
        for (int length = 1; length <= items.Length; length++)
        {
            items[length - 1] = all.Find(material.ItemFor(length), out bool exists);
            if (!exists) return new Refusal($"The game has no {material.Name.ToLowerInvariant()} block or beam {length} m long");
        }
        return items;
    }

    private static (Vector3Int Min, Vector3Int Size) Extent(BeamLayout layout)
    {
        Cell[] cells = [.. layout.Beams.SelectMany(b => Enumerable.Range(0, b.Length).Select(i => layout.CellOf(b, i)))];
        var min = new Vector3Int(cells.Min(c => c.X), cells.Min(c => c.Y), cells.Min(c => c.Z));
        var max = new Vector3Int(cells.Max(c => c.X), cells.Max(c => c.Y), cells.Max(c => c.Z));
        return (min, max - min + Vector3Int.one);
    }

    /// <summary>Beams run along their own +z.</summary>
    private static Quaternion TurnedAlong(Axis axis) => axis switch
    {
        Axis.X => Quaternion.Euler(0, 90, 0),
        Axis.Y => Quaternion.Euler(-90, 0, 0),
        _ => Quaternion.identity,
    };
}
