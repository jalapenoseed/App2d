using App2d.Core.Kinematics;

namespace App2d.Cast.Skeletons;

/// <summary>A four-legged body seen from the side, facing +X: body, head and tail, and a near and a far pair of legs that IK places on the ground.</summary>
public static class QuadrupedSkeleton
{
    public const JointId
        Body = (JointId)0, BodyUp = (JointId)1, Head = (JointId)2, HeadUp = (JointId)3, Tail = (JointId)4, TailUp = (JointId)5, FarHindRoot = (JointId)6, FarHindJoint = (JointId)7, FarHindFoot = (JointId)8, FarFrontRoot = (JointId)9,
        FarFrontJoint = (JointId)10, FarFrontFoot = (JointId)11, NearHindRoot = (JointId)12, NearHindJoint = (JointId)13, NearHindFoot = (JointId)14, NearFrontRoot = (JointId)15, NearFrontJoint = (JointId)16,
        NearFrontFoot = (JointId)17;
    /// <summary>Indices into the skeleton's limbs.</summary>
    public const LimbId FarHind = (LimbId)0, FarFront = (LimbId)1, NearHind = (LimbId)2, NearFront = (LimbId)3;
    /// <summary>Indices into the skeleton's mounts.</summary>
    public const MountId
        HeadArt = (MountId)0, BodyArt = (MountId)1, TailToTailUp = (MountId)2, FarHindRootToFarHindJoint = (MountId)3, FarHindJointToFarHindFoot = (MountId)4, FarHindFootUpright = (MountId)5,
        FarFrontRootToFarFrontJoint = (MountId)6, FarFrontJointToFarFrontFoot = (MountId)7, FarFrontFootUpright = (MountId)8, NearHindRootToNearHindJoint = (MountId)9,
        NearHindJointToNearHindFoot = (MountId)10, NearHindFootUpright = (MountId)11, NearFrontRootToNearFrontJoint = (MountId)12, NearFrontJointToNearFrontFoot = (MountId)13,
        NearFrontFootUpright = (MountId)14, BodyToBodyUp = (MountId)15, HeadToHeadUp = (MountId)16;

    /// <summary>The standard quadruped.</summary>
    public static Skeleton2D Skeleton { get; } = Build(1f);

    /// <summary>The baby triceratops: the same joints at seven tenths of the size. It has its own clips.</summary>
    public static Skeleton2D Baby { get; } = Build(0.7f);

    private static Skeleton2D Build(float scale) => new(
        new("body", Skeleton2D.NoParent, new(new Vector2f(-0.25f, 0.92f) * scale)),
        new("body-up", Body, new(new Vector2f(0f, 0.5f) * scale)),
        new("head", Body, new(new Vector2f(0.97f, -0.06f) * scale)),
        new("head-up", Head, new(new Vector2f(0f, 0.5f) * scale)),
        new("tail", Body, new(new Vector2f(-0.79f, 0.06f) * scale)),
        new("tail-up", Tail, new(new Vector2f(0f, 0.5f) * scale)),
        new("far-hind-root", Body, new(new Vector2f(-0.47f, -0.08f) * scale, -1.1723f)) { Layer = 0.16f * scale },
        new("far-hind-joint", FarHindRoot, new(new Vector2f(0.4123f, 0f) * scale, -0.7694f)),
        new("far-hind-foot", FarHindJoint, new(new Vector2f(0.3863f, 0f) * scale, 1.9417f)),
        new("far-front-root", Body, new(new Vector2f(0.63f, -0.08f) * scale, -1.8767f)) { Layer = 0.16f * scale },
        new("far-front-joint", FarFrontRoot, new(new Vector2f(0.3985f, 0f) * scale, 0.6768f)),
        new("far-front-foot", FarFrontJoint, new(new Vector2f(0.3863f, 0f) * scale, 1.1999f)),
        new("near-hind-root", Body, new(new Vector2f(-0.7f, -0.08f) * scale, -1.1723f)) { Layer = -0.12f * scale },
        new("near-hind-joint", NearHindRoot, new(new Vector2f(0.4123f, 0f) * scale, -0.7694f)),
        new("near-hind-foot", NearHindJoint, new(new Vector2f(0.3863f, 0f) * scale, 1.9417f)),
        new("near-front-root", Body, new(new Vector2f(0.4f, -0.08f) * scale, -1.8767f)) { Layer = -0.12f * scale },
        new("near-front-joint", NearFrontRoot, new(new Vector2f(0.3985f, 0f) * scale, 0.6768f)),
        new("near-front-foot", NearFrontJoint, new(new Vector2f(0.3863f, 0f) * scale, 1.1999f)))
    {
        Limbs = [new(FarHindFoot, -1), new(FarFrontFoot, 1), new(NearHindFoot, -1), new(NearFrontFoot, 1)],
        Mounts = [
            Mount2D.Aimed("head-art", Head, HeadUp), Mount2D.Aimed("body-art", Body, BodyUp), Mount2D.Aimed("tail-to-tail-up", Tail, TailUp),
            Mount2D.Aimed("far-hind-root-to-far-hind-joint", FarHindRoot, FarHindJoint),
            Mount2D.Aimed("far-hind-joint-to-far-hind-foot", FarHindJoint, FarHindFoot), Mount2D.Upright("far-hind-foot-upright", FarHindFoot),
            Mount2D.Aimed("far-front-root-to-far-front-joint", FarFrontRoot, FarFrontJoint),
            Mount2D.Aimed("far-front-joint-to-far-front-foot", FarFrontJoint, FarFrontFoot), Mount2D.Upright("far-front-foot-upright", FarFrontFoot),
            Mount2D.Aimed("near-hind-root-to-near-hind-joint", NearHindRoot, NearHindJoint),
            Mount2D.Aimed("near-hind-joint-to-near-hind-foot", NearHindJoint, NearHindFoot), Mount2D.Upright("near-hind-foot-upright", NearHindFoot),
            Mount2D.Aimed("near-front-root-to-near-front-joint", NearFrontRoot, NearFrontJoint),
            Mount2D.Aimed("near-front-joint-to-near-front-foot", NearFrontJoint, NearFrontFoot),
            Mount2D.Upright("near-front-foot-upright", NearFrontFoot), Mount2D.Aimed("body-to-body-up", Body, BodyUp),
            Mount2D.Aimed("head-to-head-up", Head, HeadUp)],
    };
}
