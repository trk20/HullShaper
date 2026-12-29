using System;
using UnityEngine;

namespace HullShaper.Mod;

/// <summary>Draws beams as see-through blocks in the material's colour, so a shell shows as hollow.</summary>
internal sealed class BeamRenderer : IDisposable
{
    private readonly Mesh _mesh = new() { name = "Beam preview", hideFlags = HideFlags.HideAndDontSave };
    private readonly Material _material = VertexColourMaterial.Create(DrawOrder.Beams, Color.white);
    private BeamMesh? _uploaded;

    public void Draw(BeamMesh beams, Color colour, Matrix4x4 constructToWorld)
    {
        if (!ReferenceEquals(_uploaded, beams))
        {
            beams.Surface.WriteTo(_mesh);
            _uploaded = beams;
        }
        _material.color = colour;
        Graphics.DrawMesh(_mesh, constructToWorld, _material, 0);
    }

    public void Dispose()
    {
        UnityEngine.Object.Destroy(_mesh);
        UnityEngine.Object.Destroy(_material);
    }
}
