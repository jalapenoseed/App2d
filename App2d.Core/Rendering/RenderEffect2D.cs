using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace App2d.Core.Rendering;

/// <summary>An optional rendering operation described in the artwork's own coordinates.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ClippedMarkingsEffect), "clippedMarkings")]
[JsonDerivedType(typeof(EllipticalSpotsEffect), "ellipticalSpots")]
[JsonDerivedType(typeof(WaveEffect2D), "wave")]
public abstract record RenderEffect2D : IValidatable
{
    /// <summary>Re-expresses effect parameters when the artwork itself is scaled, mirrored or otherwise transformed.</summary>
    public virtual RenderEffect2D Transformed(Similarity2D transform) => this;

    public virtual void Validate() { }
}

/// <summary>Prepares colored regions in the shape's rest space. Rendering clips them to the shape and moves them with it.</summary>
public abstract record MarkingEffect2D : RenderEffect2D
{
    /// <summary>Appends markings in paint order. The renderer retains this result across poses.</summary>
    public abstract void Prepare(Shape2D shape, List<PaintPatch> output);
}

/// <summary>Moves a surface vertex before final placement. Rigid shapes use artwork-local XY and skinned shapes use posed character-local XY. Time is in seconds.</summary>
public abstract record VertexEffect2D : RenderEffect2D
{
    public abstract Vector2f Deform(Vector2f point, float time);
}

/// <summary>A runtime effect on emitted character vertices in posed character-local space before GPU submission.</summary>
public abstract record MeshVertexEffect2D : RenderEffect2D
{
    public abstract LayeredVertex Apply(LayeredVertex vertex, float time);
}

/// <summary>A colored convex shape in the artwork's own coordinates.</summary>
[method: JsonConstructor]
public sealed record PaintPatch(string Fill, ConvexShape2D Shape) : IValidatable
{
    /// <summary>A hand-drawn polygon with its corners in perimeter order, in either winding.</summary>
    public PaintPatch(string fill, ImmutableArray<Vector2f> corners) : this(fill, ConvexPolygon2D.Create(corners)) { }

    /// <summary>Depth separation between successive markings.</summary>
    internal const float Lift = .00001f;

    public void Validate()
    {
        ColorExtensions.FromHexRgb(Fill);
        Ensure.RequireNotNull(Shape).Validate();
    }
}

/// <summary>Hand-drawn regions of color clipped to the shape under them.</summary>
public sealed record ClippedMarkingsEffect(ImmutableArray<PaintPatch> Markings) : MarkingEffect2D
{
    public override void Validate()
    {
        Ensure.ThrowIf(Markings.IsDefault, "Missing markings.", nameof(Markings));
        foreach (var marking in Markings) Ensure.RequireNotNull(marking).Validate();
    }

    public override void Prepare(Shape2D shape, List<PaintPatch> output)
    {
        Validate();
        output.AddRange(Markings.AsSpan());
    }

    public override RenderEffect2D Transformed(Similarity2D transform) => this with
    {
        Markings = [.. Markings.Select(marking => marking with { Shape = marking.Shape.Transform(transform) })]
    };
}
