using App2d.Core.Characters.Attachments;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace App2d.Core.Rendering;

/// <summary>Paints the visible attachments of a posed character into its depth-layered mesh.</summary>
public static class AttachmentPainter
{
    public static void Paint(LayeredMesh mesh, PosedSkeleton2D pose, ImmutableArray<Attachment> attachments, float time = 0) =>
        Paint(mesh, pose, attachments.AsSpan(), time);

    [OverloadResolutionPriority(1)]
    public static void Paint(LayeredMesh mesh, PosedSkeleton2D pose, ReadOnlySpan<Attachment> attachments, float time = 0)
    {
        foreach (var attachment in attachments) attachment.Paint(mesh, pose, time);
        mesh.Layer = 0;
    }

    public static void Paint(this Attachment attachment, LayeredMesh mesh, PosedSkeleton2D pose, float time = 0)
    {
        var state = attachment.StateSlot is { } slot ? pose.StateOf(slot) : null;
        if (!attachment.ShownIn(state)) return;
        // A character is painted on its own clock, so that what is drawn depends on the pose alone. One without a clock
        // is painted on the caller's.
        var clock = pose.Clock != 0 ? pose.Clock : time;
        if (attachment.Posed is { } posed)
        {
            posed.Paint(mesh, pose, attachment, clock);
            return;
        }
        var context = new RenderContext(clock, state);
        var mount = attachment.Mount;
        attachment.Visual.Paint(mesh, attachment.Place(pose.MountFrame(mount)), pose.MountLayer(mount) + attachment.Layer, in context);
    }
}
