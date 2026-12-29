using UnityEngine;
using UnityEngine.Rendering;

namespace HullShaper.Mod;

/// <summary>
/// Render queues of the editor's meshes, in the order that they are drawn. They are late in the transparent range, so that
/// the bodies' depth doesn't hide the game's own see-through things, such as the block being placed.
/// </summary>
internal enum DrawOrder
{
    Beams = (int)RenderQueue.Overlay - 210,
    BodyDepth = (int)RenderQueue.Overlay - 200,
    BodyFaces,
    BodyGrid,
    BodyHiddenLines,
    BodyLines,
    Overlay = (int)RenderQueue.Overlay,
}

/// <summary>Materials that show both sides of triangles in the colours of their vertices, blended over what is behind them.</summary>
internal static class VertexColourMaterial
{
    /// <param name="tint">Multiplies the vertex colours.</param>
    public static Material Create(DrawOrder order, Color tint, CompareFunction depthTest = CompareFunction.LessEqual, bool writesDepth = false)
    {
        var material = new Material(Shader.Find("Hidden/Internal-Colored")) { color = tint, hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)order };
        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_Cull", (int)CullMode.Off);
        material.SetInt("_ZWrite", writesDepth ? 1 : 0);
        material.SetInt("_ZTest", (int)depthTest);
        return material;
    }
}
