using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using System.Numerics;

namespace App2d.Core.Characters.Attachments;

/// <summary>
/// A skeleton in a pose, as painting needs it: every joint's transform in the skeleton's own space, and optionally each
/// joint's place in the drawing order, how each mount is turned out of the plane, and any active slot states and clock.
/// </summary>
public readonly ref struct PosedSkeleton2D(
    Skeleton2D skeleton,
    ReadOnlySpan<RigidTransform2D> world,
    ReadOnlySpan<float> layers = default,
    ReadOnlySpan<Quaternion> mountRotations = default,
    IReadOnlyDictionary<string, string>? states = null,
    float clock = 0)
{
    public Skeleton2D Skeleton { get; } = skeleton;
    public ReadOnlySpan<RigidTransform2D> World { get; } = world;
    public ReadOnlySpan<float> Layers { get; } = layers;
    /// <summary>Each mount's rotation out of the plane, as a unit quaternion; the identity lies flat.</summary>
    public ReadOnlySpan<Quaternion> MountRotations { get; } = mountRotations;
    public IReadOnlyDictionary<string, string>? States { get; } = states;
    public float Clock { get; } = clock;

    /// <summary>The state selected for <paramref name="slot"/>, or null when unkeyed.</summary>
    public string? StateOf(string slot) => States is not null && States.TryGetValue(slot, out var state) ? state : null;

    /// <summary>A joint's place in the drawing order; smaller is nearer the viewer.</summary>
    public float LayerOf(JointId joint) => Layers.IsEmpty ? Skeleton.RestLayers[(int)joint] : Layers[(int)joint];

    /// <summary>A mount's place in the drawing order: its joint's, plus the mount's own offset.</summary>
    public float MountLayer(MountId mount) => LayerOf(Skeleton.Mounts[(int)mount].At) + Skeleton.Mounts[(int)mount].Layer;

    /// <summary>A mount's 2D frame in the skeleton's plane.</summary>
    public Frame2D MountFrame2D(MountId mount) => Skeleton.Mounts[(int)mount].World(World).ToFrame();

    /// <summary>Whether a mount lies flat in the skeleton's plane rather than being turned out into 3D.</summary>
    public bool IsMountPlanar(MountId mount) => MountRotations.IsEmpty || MountRotations[(int)mount] == Quaternion.Identity;

    /// <summary>
    /// How far a mount's face is tipped away from the viewer, in radians: 0 lies flat in the skeleton's plane, a quarter turn
    /// is edge-on. Spinning the mount within the plane does not change it.
    /// </summary>
    public float MountTilt(MountId mount) => IsMountPlanar(mount) ? 0 : MathF.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitZ, MountRotations[(int)mount]).Z, -1, 1));

    /// <summary>
    /// A mount's frame for drawing: flat in the skeleton's plane, unless its rotation tips it out. This is the only place a
    /// pose becomes 3D, and only for what is drawn on that mount.
    /// </summary>
    public Frame3D MountFrame(MountId mount)
    {
        var flat = Frame3D.FromPlanar(MountFrame2D(mount));
        return IsMountPlanar(mount) ? flat : Frame3D.FromQuaternion(MountRotations[(int)mount]).Then(flat);
    }
}
