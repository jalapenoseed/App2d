using App2d.Core.Animation;
using App2d.Cast.Skeletons;
using static App2d.Cast.Skeletons.PersonSkeleton;

namespace App2d.Cast.Clips;

/// <summary>The attacks and stances of the enemies built on the person skeleton. Values are changes from rest, in the skeleton's own units.</summary>
public static class EnemyClips
{
    private static readonly Interpolator<Vector2f, float> Straight = Interpolation.Default<Vector2f, float>();
    private static readonly Interpolator<Vector2f, float> Smooth = Interpolation.Default<Vector2f, float>().WithProgress(Easingf.Smooth);
    private static readonly Interpolator<float, float> StraightTurn = Interpolation.ShortestAngle<float>();
    private static readonly Interpolator<float, float> SmoothTurn = Interpolation.ShortestAngle<float>().WithProgress(Easingf.Smooth);

    private static Interpolator<Vector2f, float> Cubic(Vector2f c1, Vector2f c2) => Interpolation.Cubic(c1, c2);

    public static SkeletonClip2D ClubCavemanSlam { get; } = new("club-caveman-slam", 1.8f)
    {
        Joints =
        [
            new(Hips,
                Move: new(Smooth,
                    new(0f, new(-0.008f, -0.032f)), new(0.55f, new(-0.048f, -0.016f)), new(0.7f, new(-0.048f, -0.016f), Straight),
                    new(0.78f, new(0.064f, -0.176f)), new(0.95f, new(0.064f, -0.192f)), new(1.35f, new(0.064f, -0.192f)),
                    new(1.8f, new(-0.008f, -0.032f)))),
            new(Chest,
                Move: new(Smooth,
                    new(0f, new(0.0195f, -0.0003f)), new(0.55f, new(-0.1608f, -0.0202f)),
                    new(0.7f, new(-0.1796f, -0.0253f), Straight), new(0.78f, new(0.2531f, -0.0513f)),
                    new(0.95f, new(0.265f, -0.0565f)), new(1.35f, new(0.265f, -0.0565f)), new(1.8f, new(0.0195f, -0.0003f))),
                Turn: new(SmoothTurn,
                    new(0f, -0.03f), new(0.55f, 0.25f), new(0.7f, 0.28f, StraightTurn), new(0.78f, -0.4f), new(0.95f, -0.42f), new(1.35f, -0.42f),
                    new(1.8f, -0.03f))),
            new(Head,
                Move: new(Smooth,
                    new(0f, new(-0.0076f, -0.0001f)), new(0.55f, new(0.0076f, -0.0001f)),
                    new(0.7f, new(0.0114f, -0.0002f), Straight), new(0.78f, new(-0.0455f, -0.0027f)),
                    new(0.95f, new(-0.053f, -0.0037f)), new(1.35f, new(-0.053f, -0.0037f)),
                    new(1.8f, new(-0.0076f, -0.0001f)))),
            new(RightShoulder,
                Turn: new(SmoothTurn,
                    new(0f, 0.33f), new(0.55f, 2.15f), new(0.7f, 2.27f, StraightTurn), new(0.78f, -0.5f), new(0.95f, -0.63f), new(1.35f, -0.63f),
                    new(1.8f, 0.33f))),
        ],
        Limbs =
        [
            new(LeftArm,
                Target: new(Smooth,
                    new(0f, new(0.038f, 0.0518f)), new(0.55f, new(-0.0444f, 0.1892f)), new(0.7f, new(-0.0363f, 0.194f), Straight),
                    new(0.78f, new(-0.0584f, 0.2037f)), new(0.95f, new(-0.0678f, 0.1951f)), new(1.35f, new(-0.0678f, 0.1951f)),
                    new(1.8f, new(0.038f, 0.0518f)))),
            new(RightArm,
                Target: new(Smooth,
                    new(0f, new(0.0138f, 0.0317f)), new(0.55f, new(0.3195f, 0.291f)), new(0.7f, new(0.2908f, 0.223f), Straight),
                    new(0.78f, new(0.3858f, 0.6457f)), new(0.95f, new(0.3978f, 0.6872f)), new(1.35f, new(0.3978f, 0.6872f)),
                    new(1.8f, new(0.0138f, 0.0317f)))),
        ],
        Mounts =
        [
            new(SwordHand, Track.Of<Vector3f>(
                new(0f, new(0.4189f, 0f, 0f)), new(0.55f, new(0.733f, -0.2443f, 0f)), new(0.7f, new(0.733f, -0.2443f, 0f)),
                new(0.78f, new(0.3142f, 0f, 0f)), new(1.35f, new(0.3142f, 0f, 0f)), new(1.8f, new(0.4189f, 0f, 0f)))),
        ],
        Contacts = [new(LeftLeg, 0f, 1.8f, new(-0.112f, 0f)), new(RightLeg, 0f, 1.8f, new(0.112f, 0f))],
        Markers = [new("windup", 0.1f), new("strike", 0.78f), new("recover", 0.95f)],
        AttachmentStates = [PersonFace.State(Track.Held<string>(new(0f, "focused"), new(0.5f, "determined"), new(0.78f, "angry")))],
    };

    public static SkeletonClip2D HammerSlam { get; } = new("person-hammer-slam", 1.5f)
    {
        Joints =
        [
            new(Hips,
                Move: new(Smooth,
                    new(0f, new(-0.008f, -0.032f)), new(0.55f, new(-0.048f, -0.016f)), new(0.7f, new(-0.048f, -0.016f), Straight),
                    new(0.78f, new(0.064f, -0.176f)), new(0.95f, new(0.064f, -0.192f)), new(1.5f, new(-0.008f, -0.032f)))),
            new(Chest,
                Move: new(Smooth,
                    new(0f, new(0.0195f, -0.0003f)), new(0.55f, new(-0.1608f, -0.0202f)),
                    new(0.7f, new(-0.1796f, -0.0253f), Straight), new(0.78f, new(0.2531f, -0.0513f)),
                    new(0.95f, new(0.265f, -0.0565f)), new(1.5f, new(0.0195f, -0.0003f))),
                Turn: new(SmoothTurn,
                    new(0f, -0.03f), new(0.55f, 0.25f), new(0.7f, 0.28f, StraightTurn), new(0.78f, -0.4f), new(0.95f, -0.42f), new(1.5f, -0.03f))),
            new(Head,
                Move: new(Smooth,
                    new(0f, new(-0.0076f, -0.0001f)), new(0.55f, new(0.0076f, -0.0001f)),
                    new(0.7f, new(0.0114f, -0.0002f), Straight), new(0.78f, new(-0.0455f, -0.0027f)),
                    new(0.95f, new(-0.053f, -0.0037f)), new(1.5f, new(-0.0076f, -0.0001f)))),
            new(RightShoulder,
                Turn: new(SmoothTurn,
                    new(0f, 0.33f), new(0.55f, 2.15f), new(0.7f, 2.27f, StraightTurn), new(0.78f, -0.5f), new(0.95f, -0.63f), new(1.5f, 0.33f))),
        ],
        Limbs =
        [
            new(LeftArm,
                Target: new(Smooth,
                    new(0f, new(0.038f, 0.0518f)), new(0.55f, new(-0.0444f, 0.1892f)), new(0.7f, new(-0.0363f, 0.194f), Straight),
                    new(0.78f, new(-0.0584f, 0.2037f)), new(0.95f, new(-0.0678f, 0.1951f)), new(1.5f, new(0.038f, 0.0518f)))),
            new(RightArm,
                Target: new(Smooth,
                    new(0f, new(0.0138f, 0.0317f)), new(0.55f, new(0.3195f, 0.291f)), new(0.7f, new(0.2908f, 0.223f), Straight),
                    new(0.78f, new(0.3858f, 0.6457f)), new(0.95f, new(0.3978f, 0.6872f)), new(1.5f, new(0.0138f, 0.0317f)))),
        ],
        Mounts =
        [
            new(SwordHand, Track.Of<Vector3f>(
                new(0f, new(0.4189f, 0f, 0f)), new(0.55f, new(0.733f, -0.2443f, 0f)), new(0.7f, new(0.733f, -0.2443f, 0f)),
                new(0.78f, new(0.3142f, 0f, 0f)), new(0.95f, new(0.3142f, 0f, 0f)), new(1.5f, new(0.4189f, 0f, 0f)))),
        ],
        Contacts = [new(LeftLeg, 0f, 1.5f, new(-0.112f, 0f)), new(RightLeg, 0f, 1.5f, new(0.112f, 0f))],
        Markers = [new("windup", 0.1f), new("strike", 0.78f), new("recover", 0.95f)],
        AttachmentStates = [PersonFace.State(Track.Held<string>(new(0f, "focused"), new(0.5f, "determined"), new(0.78f, "angry")))],
    };

    public static SkeletonClip2D Thrust { get; } = new("person-thrust", 0.9f)
    {
        Joints =
        [
            new(Hips,
                Move: new(Smooth,
                    new(0f, new(0f, 0f)), new(0.32f, new(-0.032f, -0.024f)), new(0.42f, new(0.072f, -0.04f), Straight),
                    new(0.58f, new(0.072f, -0.04f)), new(0.9f, new(0f, 0f)))),
            new(Chest, Turn: new(SmoothTurn, new(0f, 0f), new(0.32f, 0.14f), new(0.42f, -0.16f, StraightTurn), new(0.58f, -0.16f), new(0.9f, 0f))),
        ],
        Limbs =
        [
            new(LeftArm,
                Target: new(Smooth,
                    new(0f, new(0f, 0f)), new(0.32f, new(0.12f, 0.1f)), new(0.42f, new(-0.18f, 0.12f), Straight), new(0.58f, new(-0.18f, 0.12f)),
                    new(0.9f, new(0f, 0f)))),
            new(RightArm,
                Target: new(Smooth,
                    new(0f, new(0f, 0f)), new(0.32f, new(-0.33f, 0.35f)), new(0.42f, new(0.57f, 0.5f), Straight), new(0.58f, new(0.57f, 0.5f)),
                    new(0.9f, new(0f, 0f)))),
        ],
        Contacts = [new(LeftLeg, 0f, 0.9f, new(0f, 0f)), new(RightLeg, 0f, 0.9f, new(0f, 0f))],
        Markers = [new("windup", 0.05f), new("strike", 0.4f), new("recover", 0.58f)],
        AttachmentStates = [PersonFace.State(Track.Held<string>(new(0f, "focused"), new(0.36f, "determined"), new(0.7f, "focused")))],
    };

    private const float Grab = .35f, Release = 1.14f;

    public static SkeletonClip2D RockThrowerThrow { get; } = new("rock-thrower-throw", 1.85f)
    {
        Joints =
        [
            new(Hips,
                Move: new(Smooth,
                    new(0f, new(-0.008f, -0.032f)), new(0.8f, new(0f, 0f)), new(1.05f, new(0f, 0f), Straight), new(1.14f, new(0.064f, -0.064f)),
                    new(1.3f, new(0.064f, -0.064f)), new(1.85f, new(-0.008f, -0.032f)))),
            new(Chest,
                Move: new(Smooth,
                    new(0f, new(0.0195f, -0.0003f)), new(0.8f, new(0f, 0f)), new(1.05f, new(0f, 0f), Straight),
                    new(1.14f, new(0.2531f, -0.0513f)), new(1.3f, new(0.265f, -0.0565f)), new(1.85f, new(0.0195f, -0.0003f))),
                Turn: new(SmoothTurn,
                    new(0f, -0.03f), new(0.8f, 0f), new(1.05f, 0f, StraightTurn), new(1.14f, -0.28f), new(1.3f, -0.28f), new(1.85f, -0.03f))),
            new(Head,
                Move: new(Smooth,
                    new(0f, new(-0.0076f, -0.0001f)), new(0.8f, new(0f, 0f)), new(1.05f, new(0f, 0f), Straight),
                    new(1.14f, new(-0.0455f, -0.0027f)), new(1.3f, new(-0.053f, -0.0037f)),
                    new(1.85f, new(-0.0076f, -0.0001f)))),
        ],
        Limbs =
        [
            new(LeftArm,
                Target: new(Smooth,
                    new(0f, new(0.038f, 0.0518f)), new(0.8f, new(0.03f, 1.5f)), new(1.05f, new(0.03f, 1.5f), Straight),
                    new(1.14f, new(-0.0584f, 0.2037f)), new(1.3f, new(-0.0678f, 0.1951f)), new(1.85f, new(0.038f, 0.0518f)))),
            new(RightArm,
                Target: new(Smooth,
                    new(0f, new(0.0138f, 0.0317f)), new(0.35f, new(-0.32f, -0.18f)), new(0.8f, new(-0.03f, 1.5f)),
                    new(1.05f, new(-0.03f, 1.5f), Straight), new(1.14f, new(0.3858f, 0.6457f)), new(1.3f, new(0.3978f, 0.6872f)),
                    new(1.85f, new(0.0138f, 0.0317f)))),
        ],
        Contacts = [new(LeftLeg, 0f, 1.85f, new(-0.112f, 0f)), new(RightLeg, 0f, 1.85f, new(0.112f, 0f))],
        Markers = [new("search", 0.15f), new("grab", Grab), new("lift", 0.55f), new("aim", 0.8f), new("release", Release), new("recover", 1.3f)],
        AttachmentStates =
        [
            PersonFace.State(Track.Held<string>(new(0f, "focused"), new(0.8f, "determined"), new(Release, "angry"))),
            new(ThrownItem.Slot, Track.Held<string>(new(0, ""), new(Grab, ThrownItem.Held), new(Release, "")))
        ],
    };

    public static SkeletonClip2D ShieldDefenderBash { get; } = new("shield-defender-bash", 0.9f)
    {
        Joints =
        [
            new(Hips,
                Move: new(Smooth,
                    new(0f, new(0f, 0f)), new(0.22f, new(-0.032f, -0.036f)), new(0.34f, new(0.092f, -0.052f), Straight),
                    new(0.52f, new(0.092f, -0.052f)), new(0.9f, new(0f, 0f)))),
            new(Chest, Turn: new(SmoothTurn, new(0f, 0f), new(0.22f, 0.09f), new(0.34f, -0.18f, StraightTurn), new(0.52f, -0.18f), new(0.9f, 0f))),
        ],
        Limbs =
        [
            new(LeftArm,
                Target: new(Smooth,
                    new(0f, new(0.5f, 0.12f)), new(0.14f, new(0.28f, 0.1f)), new(0.24f, new(0.28f, 0.1f), Straight),
                    new(0.34f, new(0.86f, 0.18f)), new(0.52f, new(0.86f, 0.18f)), new(0.9f, new(0.5f, 0.12f)))),
            new(RightArm,
                Target: new(Smooth, new(0f, new(0f, 0f)), new(0.24f, new(-0.08f, 0.08f)), new(0.34f, new(-0.14f, 0.14f)),
                    new(0.52f, new(-0.14f, 0.14f)), new(0.9f, new(0f, 0f)))),
        ],
        Mounts =
        [
            new(LeftGrip, Track.Of<Vector3f>(
                new(0f, new(0f, -1.16f, 0f)),
                new(0.14f, new(0.12f, -0.72f, -0.08f)),
                new(0.24f, new(0.12f, -0.72f, -0.08f)),
                new(0.34f, new(0f, -1.25f, 0f)),
                new(0.52f, new(0f, -1.22f, 0f)),
                new(0.9f, new(0f, -1.16f, 0f)))),
        ],
        Contacts = [new(LeftLeg, 0f, 0.9f, new(0f, 0f)), new(RightLeg, 0f, 0.9f, new(0f, 0f))],
        Markers = [new("pullback", 0.12f), new("strike", 0.34f), new("recover", 0.52f)],
        AttachmentStates = [PersonFace.State(Track.Held<string>(new(0f, "focused"), new(0.24f, "determined"), new(0.34f, "angry"), new(0.65f, "focused")))],
    };

    public static SkeletonClip2D ShieldDefenderIdle { get; } = new("shield-defender-idle", 2f, loop: true)
    {
        Joints =
        [
            new(Hips, Move: new(Smooth, new(0f, new(0f, 0f)), new(1f, new(0f, -0.0096f)), new(2f, new(0f, 0f)))),
            new(Chest, Turn: new(SmoothTurn, new(0f, 0f), new(1f, 0.018f), new(2f, 0f))),
        ],
        Limbs =
        [
            new(LeftArm, Target: new(Smooth, new(0f, new(0.5f, 0.12f)), new(2f, new(0.5f, 0.12f)))),
            new(RightArm, Target: new(Smooth, new(0f, new(0f, 0f)), new(1f, new(0.01f, 0.02f)), new(2f, new(0f, 0f)))),
        ],
        Mounts = [new(LeftGrip, Track.Constant(new Vector3f(0f, -1.16f, 0f)))],
        Contacts = [new(LeftLeg, 0f, 2f, new(0f, 0f)), new(RightLeg, 0f, 2f, new(0f, 0f))],
    };

    /// <summary>The person's walk with the shield held out in front.</summary>
    public static SkeletonClip2D ShieldDefenderWalk { get; } = new("shield-defender-walk", 1.2f, loop: true)
    {
        Joints = PersonClips.PersonWalk.Joints,
        Limbs = [new(LeftArm, Target: Track.Constant(new Vector2f(0.5f, 0.12f))), .. PersonClips.PersonWalk.Limbs.Where(limb => limb.Limb != LeftArm)],
        Mounts = [new(LeftGrip, Track.Constant(new Vector3f(0f, -1.16f, 0f)))],
        Contacts = PersonClips.PersonWalk.Contacts,
        Travel = PersonClips.PersonWalk.Travel,
    };
}
