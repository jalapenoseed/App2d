using App2d.Core.Animation;
using App2d.Core.Characters.Attachments;
using App2d.Core.Kinematics;
using App2d.Core.Rendering;
using System.Collections.Immutable;

namespace App2d.Cast.Skeletons;

/// <summary>
/// The pterosaur's two wings on the back of another skeleton. Nothing is cut off the host, so the graft keeps its numbering:
/// every joint, limb and mount of the host has the same number in <see cref="Skeleton"/>, and the host's clips, art, masks
/// and colliders are used as they are. The wings add their own joints after the host's.
/// </summary>
public sealed class Wings
{
    /// <summary>A person with wings on the chest.</summary>
    public static Wings OnPerson { get; } = new(PersonSkeleton.Skeleton, PersonSkeleton.Chest, new(-.06f, -.3f), 1.4f, "#ece6d6", "#d3ccba", "#b3aa96");

    /// <summary>A centaur with wings on the horse's withers, behind the rider.</summary>
    public static Wings OnCentaur { get; } = new(Centaur.Skeleton, Centaur.Graft.Host[QuadrupedSkeleton.Body], new(.12f, .2f), 2.3f, "#5a4a52", "#463a41", "#33292f");

    private readonly SkeletonGraft2D _graft;

    /// <param name="onto">The host joint that carries the wings.</param>
    /// <param name="at">Where the wings' root rests, in the axes of <paramref name="onto"/>.</param>
    /// <param name="scale">The wings' size; 1 is the pterosaur's.</param>
    public Wings(Skeleton2D host, JointId onto, Vector2f at, float scale, string near, string far, string markings)
    {
        _graft = new(host, [], PterosaurSkeleton.Skeleton,
            [PterosaurSkeleton.BodyUp, PterosaurSkeleton.Head, PterosaurSkeleton.NearLeg, PterosaurSkeleton.FarLeg], onto, new(at), scale, .2f, "wing-");
        Art = [.. Attachment.Renumbered([.. PterosaurBody.Body.Where(piece => piece.Name is "far-wing" or "near-wing")], _graft.Guest, scale)
            .Select(piece => piece is not SkinnedShape wing ? piece : wing with
            {
                Material = wing.Material with { Fill = wing.Name == "near-wing" ? near : far },
                Effects = [.. wing.Effects.Select(effect => effect is ClippedMarkingsEffect marks
                    ? marks with { Markings = [.. marks.Markings.Select(mark => mark with { Fill = markings })] }
                    : effect)],
            })];
    }

    /// <summary>The host with the wings' joints after its own.</summary>
    public Skeleton2D Skeleton => _graft.Skeleton;

    /// <summary>The two wings. They go before the host's body, which is drawn over where they join.</summary>
    public ImmutableArray<Attachment> Art { get; }

    /// <summary>
    /// A looping clip of the host's with the wings beating through it. The beat is the pterosaur's hover, about once a second,
    /// stretched so that a whole number of beats fills the loop.
    /// </summary>
    public SkeletonClip2D Beating(SkeletonClip2D clip)
    {
        var beat = PterosaurClips.PterosaurHover.Renumbered(_graft.Guest);
        var beats = Math.Max(1, (int)MathF.Round(clip.Duration / beat.Duration));
        var stretch = clip.Duration / (beats * beat.Duration);
        return new($"{clip.Name}-winged", clip.Duration, clip.Loop)
        {
            Joints = [.. clip.Joints, .. beat.Joints.Select(track => track with { Move = Repeat(track.Move, beat.Duration, beats, stretch), Turn = Repeat(track.Turn, beat.Duration, beats, stretch) })],
            Limbs = clip.Limbs,
            Mounts = clip.Mounts,
            Contacts = clip.Contacts,
            Markers = clip.Markers,
            Travel = clip.Travel,
            AttachmentStates = clip.AttachmentStates,
        };
    }

    /// <summary>A track that loops in <paramref name="period"/>, played that many times end to end, with its times stretched.</summary>
    private static Track<T>? Repeat<T>(Track<T>? track, float period, int times, float stretch) => track is null ? null :
        new(track.Rule, [.. Enumerable.Range(0, times).SelectMany(turn => track.Keys.Where(key => turn == 0 || key.Time > 0).Select(key => key with { Time = (key.Time + turn * period) * stretch }))]);
}
