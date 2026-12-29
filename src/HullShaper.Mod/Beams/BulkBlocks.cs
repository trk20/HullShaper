using System;
using System.Collections.Generic;
using System.Linq;
using BrilliantSkies.Common.Colliders.Chunks;
using BrilliantSkies.Common.Modules;
using BrilliantSkies.Core.Timing;
using BrilliantSkies.Core.Types;
using BrilliantSkies.Ftd.Constructs.Modules.All.Colliders;
using BrilliantSkies.Ftd.Constructs.Modules.All.Damage;
using BrilliantSkies.Ftd.Constructs.Modules.All.Shell;
using BrilliantSkies.Modding.Types;
using UnityEngine;

namespace HullShaper.Mod;

/// <summary>
/// Adds and removes many blocks on a construct at once. For each block, the game makes a physics box for every cell and
/// searches its lists of outermost blocks. Here <see cref="Finish"/> rebuilds both once, as loading a vehicle does, so
/// new blocks can't be hit until then. The check for disconnected blocks is paused until this is disposed, so that it
/// doesn't drop parts that are half built.
/// </summary>
internal sealed class BulkBlocks : IDisposable
{
    private readonly MainConstruct _construct;
    private readonly ConstructBasics _basics;
    private readonly ConstructableColliders _colliders;
    private readonly AllConstructShell _shell;
    private readonly ConstructableDamage _disconnectionCheck;
    private readonly IReadOnlyList<IAllConstructModule<AllConstruct, Block, BlockPart>> _modules;
    private readonly IReadOnlyList<IMainConstructModule<MainConstruct, Block, BlockPart>> _mainModules;
    private bool _added;

    public BulkBlocks(MainConstruct construct)
    {
        _construct = construct;
        _basics = construct.ModuleDictionary.Get<ConstructBasics>();
        _colliders = construct.ModuleDictionary.Get<ConstructableColliders>();
        _shell = construct.ModuleDictionary.Get<AllConstructShell>();
        _disconnectionCheck = construct.ModuleDictionary.Get<ConstructableDamage>();
        _modules = [.. construct.ModuleDictionary.All().Where(m => m != _colliders && m != _shell)];
        _mainModules = construct.MainModuleDictionary.All();
        GameEvents.Pool.LastPhase.RemoveJob(_disconnectionCheck);
    }

    public void Add(ItemDefinition item, Vector3i at, Quaternion rotation, int colour)
    {
        Block block = _basics.InitialiseBlock(item.SpawnBlock(), at, rotation, isDamaged: false, newPlacement: true, colour);
        block.InitialiseAfterFirstPlaced(isPlacedAsPrefab: false);
        block.FinalOptionalInitialisationStage();
        foreach (var module in _modules) module.BlockAdded(block, Added.Added);
        foreach (var module in _mainModules) module.BlockAdded(block, Added.Added);
        _added = true;
    }

    public void Remove(IList<Block> blocks)
    {
        // The game's own removal updates colliders and the shell for each block, which is slow. Taking the blocks out of
        // both first leaves it nothing to update.
        EmptyShell();
        foreach (Block block in blocks)
            foreach (Vector3i cell in block.LocalPositions)
                if (_colliders.ColliderArray.TryGetChunk(cell, out ColliderChunk chunk, out int x, out int y, out int z))
                    chunk.Occupied[ColliderBoxCover.ColumnIndex(x, y)] &= ~(1u << z);
        _basics.PermanentlyRemoveBlocks(blocks, destroyBlocks: true);
    }

    public void Finish()
    {
        // This merges cells into large boxes, and drops the boxes of cells that are no longer occupied.
        _colliders.LinkUpExternallyAfterBlocksInitialising();
        _construct.PlatformPhysics.CollidersChanged();
        EmptyShell();
        _shell.LinkUpExternallyAfterBlocksInitialising();
        _disconnectionCheck.DoDamageCalcs = true;
        if (!_added) return;
        foreach (SubConstruct below in _basics.AllSubconstructsBelowUs) below.HullBlockAdded();
        _construct.DesignChanged(DesignChangeType.BlockAdd);
    }

    public void Dispose()
    {
        if (!_construct.Destroyed) GameEvents.Pool.LastPhase.AddJob(_disconnectionCheck);
    }

    private void EmptyShell()
    {
        foreach (var (side, storage) in _shell.Sides)
        {
            foreach (BlockInShell outermost in _shell.SidesList[side]) outermost.B.ShellFlag &= ~side.DirectionToFlag();
            storage.Clear();
            // The game reads the old list on a worker thread, so it is replaced instead of cleared.
            _shell.SidesList[side] = [];
            foreach (float[] totals in new[] { _shell.RadarCrossSection, _shell.SonarCrossSection, _shell.SurfaceArea, _shell.AboveWaterSurfaceArea })
                totals[(int)side] = 0;
        }
    }
}
