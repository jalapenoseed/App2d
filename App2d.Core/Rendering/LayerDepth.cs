using System.Runtime.CompilerServices;

namespace App2d.Core.Rendering;

/// <summary>
/// Maps a 2D draw-order layer (smaller is nearer the viewer) and a local 3D depth (+Z away from the viewer) into a single 3D Z coordinate.
/// </summary>
public readonly record struct LayerDepth(float LayerStep = 1f, float ReliefScale = .006f)
{
    /// <summary>
    /// Compresses local 3D relief inside each layer slab so 3D props self-occlude cleanly without poking through adjacent cutout layers.
    /// </summary>
    public static LayerDepth Cutout { get; } = new(1f, .006f);

    /// <summary>
    /// Preserves full 1:1 3D thickness while spacing flat 2D layers in Z by <see cref="LayerStep"/>, for real 3D cameras and perspective projection.
    /// </summary>
    public static LayerDepth Real3D { get; } = new(1f, 1f);

    /// <summary>Depth along +Z (growing away from a fixed camera looking down +Z).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float ToDepth(float layer, float localZ) => layer * LayerStep + localZ * ReliefScale;

    /// <summary>Right-handed world Z for <see cref="Renderer3D"/> and <see cref="Camera3D"/> (where +Z points toward a front camera).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float ToWorldZ(float layer, float localZ) => -ToDepth(layer, localZ);
}
