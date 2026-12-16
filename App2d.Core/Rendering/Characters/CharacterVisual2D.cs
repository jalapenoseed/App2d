using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;
using App2d.Rendering;
using System.Collections.Immutable;

namespace App2d.Core.Rendering.Characters;

/// <summary>
/// A character as it is drawn: a pose and the attachments painted on it. Whoever plays the character hands over the same pose its
/// colliders were placed from, so what is drawn is what was hit. <see cref="Pose"/>'s transform places and orients the character,
/// and <see cref="Scale"/> turns character units into world units.
/// </summary>
public sealed class CharacterVisual2D : IRenderable2D
{
    public CharacterPose? Pose { get; set; }
    /// <summary>The attachments painted on the pose. Whoever plays the character clears and refills this list each frame.</summary>
    public List<Attachment> Drawn { get; } = [];
    /// <summary>Live effects applied in order to the complete posed mesh.</summary>
    public ImmutableArray<MeshVertexEffect2D> VertexEffects { get; set; } = [];
    /// <summary>A live blade trail in the character's own space, drawn behind it.</summary>
    public BladeSwoosh? Swoosh { get; set; }
    /// <summary>Additional dynamic trails or overlays drawn into the character's depth layer before its attachments.</summary>
    public List<IMeshOverlay> Underlays { get; } = [];
    /// <summary>World units per character unit.</summary>
    public float Scale
    {
        get;
        set => field = Ensure.Positive(value);
    } = 1f;
    public bool IsVisible { get; set; } = true;
    /// <summary>The character's undeformed drawing extent around its feet, in its own units.</summary>
    public Rect2f Extent { get; set; } = Rect2f.Create(new(-6, -4), new(6, 8));

    /// <summary>Places the character's own space into world units: its pose transform scaled by <see cref="Scale"/>.</summary>
    public Similarity2D LocalToWorld => Pose is { } pose
        ? (Scale == 1f ? pose.Transform : pose.Transform.ScaledBy(Scale))
        : Similarity2D.FromScale(Scale);

    /// <summary>The part of the world <see cref="Extent"/> covers.</summary>
    public Rect2f WorldBounds => Extent.TransformedBy(LocalToWorld.ToMatrix());

    internal bool MayDrawIn(Rect2f visibleBounds)
    {
        if (WorldBounds.Intersects(visibleBounds) || !VertexEffects.IsDefaultOrEmpty) return true;
        foreach (var piece in Drawn)
        {
            if (piece.Visual.HasVertexEffects) return true;
        }
        return false;
    }

    public void Draw(Renderer2D renderer) => Ensure.RequireNotNull(renderer).Draw(this);
}
