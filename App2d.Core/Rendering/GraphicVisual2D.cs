using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;
using App2d.Rendering;
using System.Collections.Immutable;

namespace App2d.Core.Rendering;

/// <summary>
/// A standalone <see cref="IRenderable2D"/> that draws any <see cref="RenderGraphic"/> (flat 2D shapes, curves, 2.5D extrusions,
/// or shaded 3D solids) in a <see cref="Scene2D"/> without needing a skeleton or pose.
/// </summary>
public sealed class GraphicVisual2D : IRenderable2D
{
    public GraphicVisual2D(RenderGraphic? graphic = null)
    {
        Graphic = graphic ?? RenderGraphic.Empty;
    }

    public RenderGraphic Graphic
    {
        get;
        set => field = Ensure.RequireNotNull(value);
    }

    /// <summary>Places the graphic's local coordinates in the world (before <see cref="Scale"/>).</summary>
    public Similarity2D Transform
    {
        get;
        set
        {
            value.Validate();
            field = value;
        }
    } = Similarity2D.Identity;

    /// <summary>Optional 3D rotation out of the screen plane around the graphic's origin.</summary>
    public System.Numerics.Quaternion Rotation3D { get; set; } = System.Numerics.Quaternion.Identity;

    /// <summary>World units per graphic unit.</summary>
    public float Scale
    {
        get;
        set => field = Ensure.Positive(value);
    } = 1f;

    public string? State { get; set; }
    public ImmutableArray<MeshVertexEffect2D> VertexEffects { get; set; } = [];
    public bool IsVisible { get; set; } = true;

    public Similarity2D LocalToWorld => Scale == 1f ? Transform : Transform.ScaledBy(Scale);

    public Rect2f WorldBounds => Graphic.Bounds.IsFinite
        ? Graphic.Bounds.TransformedBy(LocalToWorld.ToMatrix())
        : Rect2f.Create(new(-4, -4), new(4, 4)).TransformedBy(LocalToWorld.ToMatrix());

    internal bool MayDrawIn(Rect2f visibleBounds) =>
        !Graphic.IsEmpty && (WorldBounds.Intersects(visibleBounds) || !VertexEffects.IsDefaultOrEmpty || Graphic.HasVertexEffects);

    public void Draw(Renderer2D renderer) => Ensure.RequireNotNull(renderer).Draw(this);
}
