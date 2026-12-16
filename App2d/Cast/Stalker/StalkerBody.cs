using App2d.Core.Characters.Attachments;
using App2d.Core.Collision;
using App2d.Core.Geometry.Shapes;
using System.Collections.Immutable;
using static App2d.Cast.Stalker.StalkerSkeleton;
using static App2d.Core.Rendering.Paints;

namespace App2d.Cast.Stalker;

/// <summary>The stalker's drawn body, as attachments on <see cref="StalkerSkeleton"/>.</summary>
public static class StalkerBody
{
    /// <summary>A round body on three two-part legs.</summary>
    public static ImmutableArray<Attachment> Body { get; } =
    [
        Attachment.Limb("stroke", [Hip0, Knee0], Paint("#222b32", stroke: 0.045f)),
        Attachment.Limb("stroke-2", [Knee0, Foot0], Paint("#222b32", stroke: 0.045f)),
        Attachment.Limb("stroke-3", [Hip1, Knee1], Paint("#222b32", stroke: 0.045f)),
        Attachment.Limb("stroke-4", [Knee1, Foot1], Paint("#222b32", stroke: 0.045f)),
        Attachment.Limb("stroke-5", [Hip2, Knee2], Paint("#222b32", stroke: 0.045f)),
        Attachment.Limb("stroke-6", [Knee2, Foot2], Paint("#222b32", stroke: 0.045f)),
        Attachment.Shape("ellipse", BodyUpright, Ellipse2D.Create(new(0.475f, 0.19f)), Paint("#c9e0b8", 0.045f), -0.05f,
            collision: CollisionMask.Hurt),
    ];
}
