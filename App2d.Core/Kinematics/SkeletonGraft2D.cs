using App2d.Core.Mathematics.Transforms;
using System.Collections.Immutable;

namespace App2d.Core.Kinematics;

/// <summary>
/// One skeleton with part of another attached to it: a horse's body with a person from the waist up where its neck was.
/// Branches are cut off either skeleton by naming the joint each starts at. The guest's root is then fixed to a joint of the
/// host, and the guest is scaled about that root. The maps give each original joint, limb and mount its number in the new
/// skeleton, or <c>None</c> for what was cut off, so clips and drawn pieces made for either skeleton can be renumbered for
/// this one. The host's joints, limbs and mounts come first and in their own order, so a host with nothing cut off keeps
/// every number it had.
/// </summary>
public sealed class SkeletonGraft2D
{
    /// <param name="host">The skeleton that carries the other. Its travel scale is kept.</param>
    /// <param name="hostCut">The joints whose branches are cut off the host.</param>
    /// <param name="guest">The skeleton attached. Its first joint must be its only root.</param>
    /// <param name="guestCut">The joints whose branches are cut off the guest.</param>
    /// <param name="onto">The host joint the guest's root is attached to.</param>
    /// <param name="at">Where the guest's root rests, in the axes of <paramref name="onto"/>.</param>
    /// <param name="scale">The guest's size; 1 keeps it.</param>
    /// <param name="layer">How far the guest sits in front of (negative) or behind the joint it is attached to.</param>
    /// <param name="guestPrefix">Put before the names of the guest's joints and mounts, for when both skeletons use a name.</param>
    public SkeletonGraft2D(Skeleton2D host, ReadOnlySpan<JointId> hostCut, Skeleton2D guest, ReadOnlySpan<JointId> guestCut, JointId onto, RigidTransform2D at, float scale = 1, float layer = 0, string guestPrefix = "")
    {
        var joints = new List<Joint2D>();
        var hostJoints = Keep(host, hostCut, 0);
        var guestJoints = Keep(guest, guestCut, hostJoints.Count(j => j != JointId.None));
        var root = hostJoints[(int)onto];
        if (root == JointId.None) throw new ArgumentException("The guest cannot be attached to a joint that was cut off.", nameof(onto));
        for (var i = 0; i < host.Count; i++)
        {
            if (hostJoints[i] == JointId.None) continue;
            var joint = host.Joints[i];
            joints.Add(joint with { Parent = Renumber(joint.Parent, hostJoints) });
        }
        for (var i = 0; i < guest.Count; i++)
        {
            if (guestJoints[i] == JointId.None) continue;
            var joint = guest.Joints[i] with { Name = guestPrefix + guest.Joints[i].Name };
            if (joint.Parent == Skeleton2D.NoParent && i != 0) throw new ArgumentException("The guest must have one root, and it must be its first joint.", nameof(guest));
            joints.Add(i == 0
                ? joint with { Parent = root, Rest = at, MoveScale = joint.MoveScale * scale, Layer = joint.Layer + layer }
                : joint with { Parent = Renumber(joint.Parent, guestJoints), Rest = new(joint.Rest.Translation * scale, joint.Rest.Rotation), MoveScale = joint.MoveScale * scale });
        }

        var limbs = new List<Limb2D>();
        var mounts = new List<Mount2D>();
        Host = new([.. hostJoints], Limbs(host, hostJoints, 1, limbs), Mounts(host, hostJoints, 1, "", mounts));
        Guest = new([.. guestJoints], Limbs(guest, guestJoints, scale, limbs), Mounts(guest, guestJoints, scale, guestPrefix, mounts));
        Skeleton = new(joints.ToArray()) { Limbs = [.. limbs], Mounts = [.. mounts], TravelScale = host.TravelScale };
    }

    public Skeleton2D Skeleton { get; }
    /// <summary>Where the host's joints, limbs and mounts are in <see cref="Skeleton"/>.</summary>
    public SkeletonMap2D Host { get; }
    /// <summary>Where the guest's joints, limbs and mounts are in <see cref="Skeleton"/>.</summary>
    public SkeletonMap2D Guest { get; }

    /// <summary>Each joint's new number, counting on from <paramref name="first"/>; a joint under a cut is gone.</summary>
    private static JointId[] Keep(Skeleton2D skeleton, ReadOnlySpan<JointId> cut, int first)
    {
        var map = new JointId[skeleton.Count];
        for (var i = 0; i < map.Length; i++)
        {
            var parent = skeleton.Joints[i].Parent;
            map[i] = cut.Contains((JointId)i) || parent != Skeleton2D.NoParent && map[(int)parent] == JointId.None ? JointId.None : (JointId)first++;
        }
        return map;
    }

    private static JointId Renumber(JointId joint, JointId[] joints) => joint == JointId.None ? JointId.None : joints[(int)joint];

    /// <summary>A limb or mount stays when every joint it names stays.</summary>
    private static bool Stays(JointId[] joints, params ReadOnlySpan<JointId> named)
    {
        foreach (var joint in named)
        {
            if (joint != JointId.None && joints[(int)joint] == JointId.None) return false;
        }
        return true;
    }

    private static ImmutableArray<LimbId> Limbs(Skeleton2D skeleton, JointId[] joints, float scale, List<Limb2D> limbs)
    {
        var map = new LimbId[skeleton.Limbs.Length];
        for (var i = 0; i < map.Length; i++)
        {
            var limb = skeleton.Limbs[i];
            map[i] = Stays(joints, limb.End, limb.Frame) ? (LimbId)limbs.Count : LimbId.None;
            if (map[i] != LimbId.None) limbs.Add(new(Renumber(limb.End, joints), limb.Bend, Renumber(limb.Frame, joints), limb.TargetScale * scale));
        }
        return [.. map];
    }

    private static ImmutableArray<MountId> Mounts(Skeleton2D skeleton, JointId[] joints, float scale, string prefix, List<Mount2D> mounts)
    {
        var map = new MountId[skeleton.Mounts.Length];
        for (var i = 0; i < map.Length; i++)
        {
            var mount = skeleton.Mounts[i];
            map[i] = Stays(joints, mount.At, mount.Turn, mount.Toward) ? (MountId)mounts.Count : MountId.None;
            if (map[i] != MountId.None)
            {
                mounts.Add(new(prefix + mount.Name, Renumber(mount.At, joints), Renumber(mount.Turn, joints), Renumber(mount.Toward, joints),
                    new(mount.Local.Translation * scale, mount.Local.Rotation), mount.Layer));
            }
        }
        return [.. map];
    }
}
