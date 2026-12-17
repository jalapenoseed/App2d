using App2d.Core.Animation;
using App2d.Core.Characters.Attachments;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Timing;
using System.Numerics;

namespace App2d.Core.Characters;

/// <summary>A second clip laid over the first on the joints, limbs and mounts of a mask: a sword swing over walking legs.</summary>
public readonly record struct PoseOverlay(SkeletonClip2D Clip, double Seconds, SkeletonMask2D Mask, float Weight = 1);

/// <summary>
/// A character in one pose, placed in the world. The joints are in the character's own space: facing +X, feet at the origin,
/// in the skeleton's units. <see cref="Transform"/> says where that space is (including any mirror, rotation, or scale).
/// Drawing, mounts and colliders all read this one pose, so they cannot disagree.
/// <para>
/// A pose keeps its own storage. Whoever plays a character makes one pose and samples into it again every step with
/// <see cref="Resample"/>, which allocates nothing; everything holding that pose then sees the new one. <see cref="Copy"/>
/// gives a pose that stays as it is.
/// </para>
/// </summary>
public sealed class CharacterPose
{
    private readonly RigidTransform2D[] _local, _world;
    private readonly float[] _layers;
    private readonly Quaternion[] _mountRotations;
    private Similarity2D _transform = Similarity2D.Identity;
    // Most poses select no attachment state, so this is made when first needed.
    private Dictionary<string, string>? _states;

    private CharacterPose(Skeleton2D skeleton)
    {
        Skeleton = skeleton;
        _local = skeleton.RestPose();
        _world = new RigidTransform2D[skeleton.Count];
        _layers = new float[skeleton.Count];
        _mountRotations = new Quaternion[skeleton.Mounts.Length];
        Array.Fill(_mountRotations, Quaternion.Identity);
        skeleton.ToWorld(_local, _world);
        skeleton.ToLayers(default, _layers);
    }

    public Skeleton2D Skeleton { get; }
    /// <summary>Each joint relative to its parent.</summary>
    public ReadOnlySpan<RigidTransform2D> Local => _local;
    /// <summary>Each joint in the character's own space.</summary>
    public ReadOnlySpan<RigidTransform2D> World => _world;
    /// <summary>Each joint's place in the drawing order; smaller is nearer the viewer.</summary>
    public ReadOnlySpan<float> Layers => _layers;
    /// <summary>Each mount's rotation out of the plane, as a unit quaternion; the identity lies flat.</summary>
    public ReadOnlySpan<Quaternion> MountRotations => _mountRotations;
    /// <summary>Places the character's own space in the world (in the skeleton's units), including mirror, rotation, and scale.</summary>
    public Similarity2D Transform
    {
        get => _transform;
        set
        {
            value.Validate();
            _transform = value;
        }
    }
    /// <summary>Where the feet are, in the skeleton's units.</summary>
    public Vector2f Position
    {
        get => _transform.Translation;
        set => Transform = _transform.WithTranslation(value);
    }
    /// <summary>The character's own clock when the pose was made, for independently timed attachments.</summary>
    public double Clock { get; set; }
    /// <summary>Whether the clip shows the character from behind at this moment.</summary>
    public bool SeenFromBehind { get; private set; }

    public PosedSkeleton2D Posed => new(Skeleton, _world, _layers, _mountRotations, _states, (float)Clock);

    /// <summary>A point of the character's own space, in the world.</summary>
    public Vector2f Place(Vector2f point) => _transform.TransformPoint(point);

    /// <summary>A point of the world, in the character's own space.</summary>
    public Vector2f ToLocal(Vector2f point) => _transform.InverseTransformPoint(point);

    /// <summary>A mount's frame in the character's own space, turned out of the plane as the clip turns it.</summary>
    public Frame3D MountFrame(MountId mount) => Posed.MountFrame(mount);

    /// <summary>How far a mount's face is tipped away from the viewer, in radians: 0 lies flat, a quarter turn is edge-on.</summary>
    public float MountTilt(MountId mount) => Posed.MountTilt(mount);

    /// <summary>A point given in a mount's own axes, in the character's 3D model space (preserving mount tilt).</summary>
    public Vector3f MountPoint3D(MountId mount, Vector2f point) => MountFrame(mount).TransformPoint(new(point, 0));

    /// <summary>A point given in a mount's own axes, such as a blade's tip, in the character's 2D plane. The depth is dropped.</summary>
    public Vector2f MountPoint(MountId mount, Vector2f point) => MountPoint3D(mount, point).XY;

    /// <summary>Puts this pose at a transform.</summary>
    public CharacterPose At(Similarity2D transform)
    {
        Transform = transform;
        return this;
    }

    /// <summary>Puts this pose at a position, mirrored across X when <paramref name="mirror"/> is true.</summary>
    public CharacterPose At(Vector2f position, bool mirror) => At(Similarity2D.FromTranslation(position, mirror));

    /// <summary>The state selected for a slot, or null when none is. <see cref="Attachment.Hidden"/> hides what follows the slot.</summary>
    public string? AttachmentState(string slot) => _states?.GetValueOrDefault(slot);

    /// <summary>Selects a state for a worn slot.</summary>
    public CharacterPose SetAttachmentState(string slot, string state)
    {
        (_states ??= [])[slot] = state;
        return this;
    }

    /// <summary>Whether an attachment is drawn on this pose, by the state of the slot it follows.</summary>
    public bool Shows(Attachment attachment) => attachment.ShownIn(attachment.StateSlot is { } slot ? AttachmentState(slot) : null);

    /// <summary>Hides whatever follows a slot, or lets it be drawn again with no state selected.</summary>
    public CharacterPose SetHidden(string slot, bool hidden = true)
    {
        if (hidden) SetAttachmentState(slot, Attachment.Hidden);
        else if (AttachmentState(slot) == Attachment.Hidden) _states!.Remove(slot);
        return this;
    }

    /// <summary>Takes the live attachment state of another pose of the same character: its clock and selected states.</summary>
    public CharacterPose CopyAttachmentsFrom(CharacterPose live)
    {
        Clock = live.Clock;
        _states?.Clear();
        if (live._states is { Count: > 0 } states)
        {
            _states ??= [];
            foreach (var (slot, state) in states) _states[slot] = state;
        }
        return this;
    }

    /// <summary>A pose of its own that stays as this one is now, whatever is sampled into this one later.</summary>
    public CharacterPose Copy()
    {
        var copy = new CharacterPose(Skeleton) { _transform = _transform, SeenFromBehind = SeenFromBehind };
        _local.CopyTo(copy._local, 0);
        _world.CopyTo(copy._world, 0);
        _layers.CopyTo(copy._layers, 0);
        _mountRotations.CopyTo(copy._mountRotations, 0);
        return copy.CopyAttachmentsFrom(this);
    }

    /// <summary>The skeleton at rest.</summary>
    public static CharacterPose Rest(Skeleton2D skeleton) => new(skeleton);

    /// <summary>A new pose sampled from a clip: <see cref="Resample"/> into a pose of its own.</summary>
    public static CharacterPose Sample(Skeleton2D skeleton, SkeletonClip2D clip, double seconds, bool repeat = false, ReadOnlySpan<PoseOverlay?> overlays = default,
        Func<LimbId, Vector2f, Vector2f>? plant = null, bool reversed = false, PoseTransition? transition = null) =>
        new CharacterPose(skeleton).Resample(clip, seconds, repeat, overlays, plant, reversed, transition);

    /// <summary>
    /// Samples a clip into this pose, in place: its travel is left out, because whoever moves the character owns where it is. A
    /// looping clip repeats when <paramref name="repeat"/> is set; otherwise the clip holds its last moment. The states the clip
    /// selects replace the ones the pose had, and nothing an attachment clip published is kept. Where the pose is, which way it
    /// faces and its clock are left alone.
    /// </summary>
    /// <param name="overlays">Applied in order before IK. Null entries are skipped. At half weight or above,
    /// the last layer that keys a slot or view wins.</param>
    /// <param name="plant">Given a limb and where the clip plants it, returns where it stays planted: a foot held where it landed.</param>
    /// <param name="reversed">Plays every sideways move and every turn the other way, for a hit taken from behind.</param>
    /// <param name="transition">Optional cross-fade state that eases out jumps across clip switches before IK places the limbs.</param>
    public CharacterPose Resample(SkeletonClip2D clip, double seconds, bool repeat = false, ReadOnlySpan<PoseOverlay?> overlays = default,
        Func<LimbId, Vector2f, Vector2f>? plant = null, bool reversed = false, PoseTransition? transition = null)
    {
        var skeleton = Skeleton;
        var time = Time(clip, seconds, repeat && clip.Loop);
        Span<RigidTransform2D> local = _local;
        Span<float> keyed = _layers;
        Span<Quaternion> mounts = _mountRotations;
        Span<LimbSample2D> limbs = stackalloc LimbSample2D[skeleton.Limbs.Length];
        clip.Sample(skeleton, time, local, limbs, reversed);
        clip.SampleLayers(time, keyed);
        clip.SampleMounts(time, mounts, reversed);
        _states?.Clear();
        SeenFromBehind = clip.SeenFromBehind(time);
        ApplyStates(clip, time);
        foreach (var layer in overlays)
        {
            if (layer is not { Weight: > 0 } over) continue;
            var overTime = Time(over.Clip, over.Seconds, over.Clip.Loop);
            ApplyOverlay(skeleton, over, overTime, reversed, local, limbs, keyed, mounts);
            if (over.Weight >= .5f)
            {
                ApplyStates(over.Clip, overTime);
                if (over.Clip.HasViewMarkers()) SeenFromBehind = over.Clip.SeenFromBehind(overTime);
            }
        }
        if (plant is not null)
        {
            // A limb an overlay has fully taken is not planted any more.
            for (var i = 0; i < limbs.Length; i++)
            {
                if (limbs[i] is { Planted: { } planted, Release: 0 }) limbs[i] = limbs[i] with { Planted = plant((LimbId)i, planted) };
            }
        }
        Span<LimbGoal2D> goals = stackalloc LimbGoal2D[skeleton.Limbs.Length];
        SkeletonClip2D.FrameGoals(skeleton, local, limbs, goals);
        transition?.Apply(local, goals, keyed, mounts);
        SkeletonClip2D.WorldGoals(skeleton, local, goals);
        SkeletonIk2D.Place(skeleton, local, goals);
        skeleton.ToWorld(local, _world);
        // Each keyed offset is consumed before its slot becomes the joint's final layer.
        skeleton.ToLayers(keyed, keyed);
        return this;
    }

    private void ApplyStates(SkeletonClip2D clip, float time)
    {
        foreach (var track in clip.AttachmentStates) (_states ??= [])[track.Slot] = track.State.Sample(time);
    }

    private static void ApplyOverlay(Skeleton2D skeleton, PoseOverlay over, float overTime, bool reversed, Span<RigidTransform2D> local, Span<LimbSample2D> limbs, Span<float> keyed, Span<Quaternion> mounts)
    {
        var overWeight = MathF.Min(over.Weight, 1);
        Span<RigidTransform2D> overLocal = stackalloc RigidTransform2D[skeleton.Count];
        Span<LimbSample2D> overLimbs = stackalloc LimbSample2D[skeleton.Limbs.Length];
        Span<float> overKeyed = stackalloc float[skeleton.Count];
        Span<Quaternion> overMounts = stackalloc Quaternion[skeleton.Mounts.Length];
        over.Clip.Sample(skeleton, overTime, overLocal, overLimbs, reversed);
        over.Clip.SampleLayers(overTime, overKeyed);
        over.Clip.SampleMounts(overTime, overMounts, reversed);
        SkeletonClip2D.Overlay(local, limbs, overLocal, overLimbs, over.Mask, overWeight);
        SkeletonClip2D.OverlayLayers(keyed, overKeyed, over.Mask, overWeight);
        SkeletonClip2D.OverlayMounts(mounts, overMounts, over.Mask, overWeight);
    }

    /// <summary>The time inside the clip: wrapped round a looping clip, held at the end of any other.</summary>
    public static float Time(SkeletonClip2D clip, double seconds, bool loop) =>
        (float)PlaybackClock.SampleTime(Math.Max(0, seconds), clip.Duration, loop ? PlaybackEndMode.Loop : PlaybackEndMode.Hold);
}
