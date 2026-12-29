using System.Collections.Generic;
using BrilliantSkies.Core.Types;
using HullShaper.Core;

namespace HullShaper.Mod;

internal static class OccupiedCells
{
    /// <summary>Includes the bases of subobjects, such as turrets.</summary>
    public static HashSet<Cell> Of(MainConstruct construct)
    {
        var cells = new HashSet<Cell>();
        foreach (Block block in construct.AllBasics.AliveAndDead.Blocks)
            foreach (Vector3i at in block.LocalPositions)
                cells.Add(new Cell(at.x, at.y, at.z));
        foreach (SubConstruct subobject in construct.AllBasics.SubConstructList)
        {
            int count = 1;
            for (int i = 0; i < count; i++)
            {
                Vector3i at = subobject.GetPosition(i, ref count);
                cells.Add(new Cell(at.x, at.y, at.z));
            }
        }
        return cells;
    }
}
