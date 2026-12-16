using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Curves;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Geometry.Transforms;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace App2d.Core.Rendering;

/// <summary>One corner of a stretched <see cref="PosedGraphic.Skin"/>: a point in a mount's axes, with a layer offset over that mount's.</summary>
public readonly record struct SkinCorner(MountId Mount, Vector2f Point, float Layer = 0);

/// <summary>Displaces a 3D solid's local vertices using the live skeleton pose while preserving mesh topology.</summary>
public delegate void SolidPoseDeform(MountId mount, PosedSkeleton2D pose, Span<Vector3f> vertices, float time);

/// <summary>
/// Visual artwork bound to a <see cref="Skeleton2D"/>: a local <see cref="RenderGraphic"/> on one mount, a curved stroke
/// through multiple joints, a stretched polygon skin across multiple mounts, or a pose-deformed 3D cloth solid.
/// </summary>
public abstract record PosedGraphic
{
    public static PosedGraphic Empty { get; } = new EmptyPosedGraphic();

    public virtual bool IsEmpty => false;
    public virtual bool HasVertexEffects => false;
    public virtual string? StateSlot => null;

    public virtual bool HasState(string state) => false;

    public abstract void Paint(
        LayeredMesh mesh,
        PosedSkeleton2D pose,
        float time = 0,
        float layerOffset = 0,
        Similarity2D localTransform = default);

    /// <summary>
    /// Re-indexes joints and mounts through a <see cref="SkeletonGraft2D"/> map; returns null when any anchor was removed.
    /// A <paramref name="scale"/> other than 1 is taken into the graphic itself. An <see cref="Attachment"/> on a mount
    /// passes 1 and carries the scale in its own transform, so the scale is never applied twice.
    /// </summary>
    public abstract PosedGraphic? Renumbered(SkeletonMap2D map, float scale = 1);

    /// <summary>Traces resting 2D points in skeleton space so character height can be measured without exposing render internals.</summary>
    public virtual void TraceRest(
        Skeleton2D skeleton,
        ReadOnlySpan<RigidTransform2D> restWorld,
        List<Vector2f> points,
        Similarity2D localTransform = default) { }

    public virtual PosedGraphic MapStyle(
        Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
        Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) => this;

    // --- Factories ---

    public static PosedGraphic Mount(MountId mount, RenderGraphic graphic, float layer = 0, string? stateSlot = null)
    {
        Ensure.NotNull(graphic);
        return graphic.IsEmpty ? Empty : new MountedGraphic(mount, graphic, layer, stateSlot);
    }

    /// <summary>A smooth ribbon through two or more joints, interpolating joint layers along its length.</summary>
    public static PosedGraphic Limb(
        ImmutableArray<JointId> joints,
        RenderMaterial2D material,
        float layer = 0,
        float softness = 1,
        int sections = 20)
    {
        Ensure.ThrowIf(joints.IsDefault || joints.Length < 2, "A limb graphic needs at least two joints.");
        Ensure.NotNull(material);
        return new LimbPathGraphic(joints, material, layer, softness, sections);
    }

    /// <summary>A polygon whose corners ride on different skeleton mounts, stretching markings and vertices with the pose.</summary>
    public static PosedGraphic Skin(
        SimplePolygon2D outline,
        ImmutableArray<SkinCorner> corners,
        RenderMaterial2D material,
        float layer = 0,
        ImmutableArray<RenderEffect2D> effects = default)
    {
        Ensure.NotNull(outline);
        Ensure.ThrowIf(corners.IsDefault || corners.Length != outline.Vertices.Length, "Skin corners must match outline vertex count.");
        Ensure.NotNull(material);
        return new SkinnedPolygonGraphic(outline, corners, material, layer, effects.IsDefault ? [] : effects);
    }

    /// <summary>A 3D solid on a mount whose vertices deform each frame from the skeleton pose (such as a robe skirt or cape).</summary>
    public static PosedGraphic DeformSolid(
        MountId mount,
        IndexedMesh3D solid,
        RenderMaterial2D material,
        SolidPoseDeform? deform = null,
        float layer = 0)
    {
        Ensure.NotNull(solid);
        Ensure.NotNull(material);
        return new DeformableSolidGraphic(mount, solid, material, deform, layer);
    }

    [OverloadResolutionPriority(1)]
    public static PosedGraphic Group(params ReadOnlySpan<PosedGraphic> items)
    {
        var list = new List<PosedGraphic>(items.Length);
        foreach (var item in items)
        {
            Ensure.NotNull(item);
            if (!item.IsEmpty) list.Add(item);
        }
        return list.Count switch
        {
            0 => Empty,
            1 => list[0],
            _ => new GroupPosedGraphic([.. list])
        };
    }

    public static PosedGraphic Group(ImmutableArray<PosedGraphic> items) =>
        items.IsDefaultOrEmpty ? Empty : Group(items.AsSpan());

    internal static Similarity2D EffectiveTransform(Similarity2D transform) =>
        transform == default ? Similarity2D.Identity : transform;

    private sealed record EmptyPosedGraphic : PosedGraphic
    {
        public override bool IsEmpty => true;
        public override void Paint(LayeredMesh mesh, PosedSkeleton2D pose, float time = 0, float layerOffset = 0, Similarity2D localTransform = default) { }
        public override PosedGraphic? Renumbered(SkeletonMap2D map, float scale = 1) => this;
    }

    internal sealed record MountedGraphic(
        MountId At,
        RenderGraphic Graphic,
        float Layer,
        string? Slot) : PosedGraphic
    {
        public override bool HasVertexEffects => Graphic.HasVertexEffects;
        public override string? StateSlot => Slot;
        public override bool HasState(string state) => Slot is not null && Graphic.HasState(state);

        public override void Paint(
            LayeredMesh mesh,
            PosedSkeleton2D pose,
            float time = 0,
            float layerOffset = 0,
            Similarity2D localTransform = default)
        {
            string? state = null;
            var effectiveTime = time != 0 ? time : pose.Clock;
            if (Slot is not null)
            {
                state = pose.StateOf(Slot);
                if (state is { Length: 0 }) return;
                if (pose.Clock != 0) effectiveTime = pose.Clock;
            }
            var context = new RenderContext(effectiveTime, state);
            var totalLayer = pose.MountLayer(At) + Layer + layerOffset;
            var transform = EffectiveTransform(localTransform);
            if (Graphic.IsPlanar && pose.IsMountPlanar(At))
            {
                Graphic.Paint(mesh, RenderGraphic.Place(pose.MountFrame2D(At), transform), totalLayer, in context);
                return;
            }
            Graphic.Paint(mesh, RenderGraphic.Place(pose.MountFrame(At), transform), totalLayer, in context);
        }

        public override PosedGraphic? Renumbered(SkeletonMap2D map, float scale = 1) =>
            map[At] == MountId.None ? null : this with
            {
                At = map[At],
                Graphic = scale == 1 ? Graphic : Graphic.Transformed(Similarity2D.FromScale(scale))
            };

        public override void TraceRest(
            Skeleton2D skeleton,
            ReadOnlySpan<RigidTransform2D> restWorld,
            List<Vector2f> points,
            Similarity2D localTransform = default)
        {
            var frame = RenderGraphic.Place(skeleton.Mounts[(int)At].World(restWorld).ToFrame(), EffectiveTransform(localTransform));
            Graphic.TraceOutline(frame, points);
        }

        public override PosedGraphic MapStyle(
            Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
            Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            this with { Graphic = Graphic.MapStyle(mapMaterial, mapEffect) };
    }

    internal sealed record LimbPathGraphic(
        ImmutableArray<JointId> Joints,
        RenderMaterial2D Material,
        float Layer,
        float Softness,
        int Sections) : PosedGraphic
    {
        public override void Paint(
            LayeredMesh mesh,
            PosedSkeleton2D pose,
            float time = 0,
            float layerOffset = 0,
            Similarity2D localTransform = default)
        {
            var previous = mesh.Layer;
            mesh.Layer = 0;
            var totalOffset = Layer + layerOffset;
            var width = Material.StrokeWidth ?? 0;
            var offset = EffectiveTransform(localTransform).Translation;
            if (Joints.Length == 2)
            {
                PaintSegment(mesh, JointPoint(pose.World, Joints[0], offset), JointPoint(pose.World, Joints[1], offset), Material,
                    pose.LayerOf(Joints[0]) + totalOffset, pose.LayerOf(Joints[1]) + totalOffset);
                mesh.Layer = previous;
                return;
            }
            var count = Joints.Length;
            Span<Vector2f> corners = count <= 128 ? stackalloc Vector2f[count] : new Vector2f[count];
            Span<float> distance = count <= 128 ? stackalloc float[count] : new float[count];
            Span<float> trim = count <= 128 ? stackalloc float[count] : new float[count];
            Span<float> jointLayers = count <= 128 ? stackalloc float[count] : new float[count];
            for (var i = 0; i < count; i++)
            {
                corners[i] = JointPoint(pose.World, Joints[i], offset);
                jointLayers[i] = pose.LayerOf(Joints[i]) + totalOffset;
            }
            var curve = RoundedPolylineCurve2D.Borrow(corners, Softness, distance, trim);
            var capacity = curve.SampleCapacity(Sections);
            Span<float> samples = capacity <= 128 ? stackalloc float[capacity] : new float[capacity];
            var amounts = curve.SampleParameters(Sections, samples);
            Span<Vector2f> points = amounts.Length <= 128 ? stackalloc Vector2f[amounts.Length] : new Vector2f[amounts.Length];
            Span<float> layers = amounts.Length <= 128 ? stackalloc float[amounts.Length] : new float[amounts.Length];
            for (var i = 0; i < amounts.Length; i++)
            {
                (points[i], layers[i]) = curve.EvaluateWithAttribute(jointLayers, amounts[i]);
            }
            if (Material.Edge is { } edge) mesh.Ribbon(points, layers, edge.Color, width + edge.Width * 2);
            if (Material.FillColor is { } ink && width > 0)
            {
                var first = mesh.Count;
                mesh.Ribbon(points, layers, ink, width);
                mesh.ApplyGradient(first, Material, ink, Vector3f.UnitY);
            }
            mesh.Layer = previous;
        }

        // A limb runs through joint origins, and a point has no direction or size: of a local transform only the offset
        // applies, taken in each joint's own axes.
        private static Vector2f JointPoint(ReadOnlySpan<RigidTransform2D> world, JointId joint, Vector2f offset) =>
            offset == Vector2f.Zero ? world[(int)joint].Translation : world[(int)joint].TransformPoint(offset);

        private static void PaintSegment(LayeredMesh mesh, Vector2f from, Vector2f to, RenderMaterial2D material, float fromLayer, float toLayer)
        {
            var width = material.StrokeWidth ?? 0;
            if (material.Edge is { } edge) mesh.Line(from, to, width + edge.Width * 2, edge.Color, fromLayer, toLayer);
            if (material.FillColor is { } ink && width > 0)
            {
                var first = mesh.Count;
                mesh.Line(from, to, width, ink, fromLayer, toLayer);
                mesh.ApplyGradient(first, material, ink, Vector3f.UnitY);
            }
        }

        public override PosedGraphic? Renumbered(SkeletonMap2D map, float scale = 1) =>
            Joints.Any(j => map[j] == JointId.None) ? null : this with { Joints = [.. Joints.Select(j => map[j])] };

        public override void TraceRest(
            Skeleton2D skeleton,
            ReadOnlySpan<RigidTransform2D> restWorld,
            List<Vector2f> points,
            Similarity2D localTransform = default)
        {
            var offset = EffectiveTransform(localTransform).Translation;
            if (Joints.Length == 2)
            {
                points.Add(JointPoint(restWorld, Joints[0], offset));
                points.Add(JointPoint(restWorld, Joints[1], offset));
                return;
            }
            var corners = new Vector2f[Joints.Length];
            for (var i = 0; i < corners.Length; i++) corners[i] = JointPoint(restWorld, Joints[i], offset);
            var curve = RoundedPolylineCurve2D.Create(corners, Softness);
            foreach (var amount in curve.SampleParameters(Sections)) points.Add(curve.Evaluate(amount));
        }

        public override PosedGraphic MapStyle(
            Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
            Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            this with { Material = mapMaterial(Material) };
    }

    internal sealed record SkinnedPolygonGraphic(
        SimplePolygon2D Outline,
        ImmutableArray<SkinCorner> Corners,
        RenderMaterial2D Material,
        float Layer,
        ImmutableArray<RenderEffect2D> Effects) : PosedGraphic
    {
        public override bool HasVertexEffects => RenderGraphic.HasAnyVertexEffect(Effects);

        public override void Paint(
            LayeredMesh mesh,
            PosedSkeleton2D pose,
            float time = 0,
            float layerOffset = 0,
            Similarity2D localTransform = default)
        {
            var previous = mesh.Layer;
            mesh.Layer = 0;
            var effectiveTime = time != 0 ? time : pose.Clock;
            var surface = Effects.IsDefaultOrEmpty ? null : PreparedSurface2D.For(Outline, Effects);
            var count = Corners.Length;
            Span<Vector3f> points = count <= 128 ? stackalloc Vector3f[count] : new Vector3f[count];
            Span<float> layers = count <= 128 ? stackalloc float[count] : new float[count];
            var totalOffset = Layer + layerOffset;
            var transform = EffectiveTransform(localTransform);
            for (var i = 0; i < count; i++)
            {
                var corner = Corners[i];
                var point = pose.Skeleton.Mounts[(int)corner.Mount].World(pose.World).TransformPoint(transform.TransformPoint(corner.Point));
                points[i] = new(surface?.DeformPoint(point, effectiveTime) ?? point, 0);
                layers[i] = pose.MountLayer(corner.Mount) + corner.Layer + totalOffset;
            }
            if (Material.FillColor is { } fill)
            {
                if (Material.GradientEndColor is { } bottom)
                {
                    var rest = Outline.Vertices;
                    var bounds = Rect2f.FromPoints(rest);
                    foreach (var index in Outline.Mesh.Indices)
                    {
                        var color = LinearGradientShader.SampleY(fill, bottom, rest[index].Y, bounds.Min.Y, bounds.Max.Y);
                        mesh.Vertex(points[index], color, layer: layers[index]);
                    }
                }
                else
                {
                    foreach (var (a, b, c) in MeshTopology.Triangles(Outline.Mesh.Indices))
                        mesh.Triangle(points[a], points[b], points[c], fill, layers[a], layers[b], layers[c]);
                }
            }
            surface?.Emit(mesh, points, layers);
            if (Material.Edge is { } edge)
                mesh.Polygon(points, layers, null, edge.Color, edge.Width);
            mesh.Layer = previous;
        }

        public override PosedGraphic? Renumbered(SkeletonMap2D map, float scale = 1)
        {
            if (Corners.Any(c => map[c.Mount] == MountId.None)) return null;
            var effects = Effects;
            if (scale != 1 && !effects.IsDefaultOrEmpty)
            {
                var transform = Similarity2D.FromScale(scale);
                effects = [.. effects.Select(effect => effect.Transformed(transform))];
            }
            return this with
            {
                Outline = scale == 1 ? Outline : Outline.Scale(scale),
                Corners = [.. Corners.Select(c => c with { Mount = map[c.Mount], Point = c.Point * scale })],
                Effects = effects
            };
        }

        public override PosedGraphic MapStyle(
            Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
            Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            this with
            {
                Material = mapMaterial(Material),
                Effects = mapEffect is null || Effects.IsDefaultOrEmpty ? Effects : [.. Effects.Select(mapEffect)]
            };
    }

    internal sealed record DeformableSolidGraphic(
        MountId At,
        IndexedMesh3D Solid,
        RenderMaterial2D Material,
        SolidPoseDeform? Deform,
        float Layer) : PosedGraphic
    {
        public override bool HasVertexEffects => Deform is not null;

        public override void Paint(
            LayeredMesh mesh,
            PosedSkeleton2D pose,
            float time = 0,
            float layerOffset = 0,
            Similarity2D localTransform = default)
        {
            var totalLayer = pose.MountLayer(At) + Layer + layerOffset;
            var placement = RenderGraphic.Place(pose.MountFrame(At), EffectiveTransform(localTransform));
            var effectiveTime = time != 0 ? time : pose.Clock;
            if (Deform is { } deform)
            {
                var count = Solid.Vertices.Count;
                Span<Vector3f> vertices = count <= 512 ? stackalloc Vector3f[count] : new Vector3f[count];
                for (var i = 0; i < count; i++) vertices[i] = Solid.Vertices[i];
                deform(At, pose, vertices, effectiveTime);
                RenderGraphic.PaintSolid(mesh, Solid, placement, Material, totalLayer, vertices);
                return;
            }
            RenderGraphic.PaintSolid(mesh, Solid, placement, Material, totalLayer);
        }

        public override PosedGraphic? Renumbered(SkeletonMap2D map, float scale = 1)
        {
            // The deform works on the solid's own vertices, so a scale cannot be taken into the solid.
            Ensure.ThrowIf(scale != 1, "A deformable solid is scaled by the attachment that mounts it.");
            return map[At] == MountId.None ? null : this with { At = map[At] };
        }

        public override PosedGraphic MapStyle(
            Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
            Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            this with { Material = mapMaterial(Material) };
    }

    internal sealed record GroupPosedGraphic(ImmutableArray<PosedGraphic> Items) : PosedGraphic
    {
        private readonly bool _hasVertexEffects = Items.Any(static i => i.HasVertexEffects);

        // Get-only: whether there are vertex effects is worked out from the items.
        public ImmutableArray<PosedGraphic> Items { get; } = Items;

        public override bool HasVertexEffects => _hasVertexEffects;

        public override bool HasState(string state)
        {
            foreach (var item in Items)
                if (item.HasState(state)) return true;
            return false;
        }

        public override void Paint(
            LayeredMesh mesh,
            PosedSkeleton2D pose,
            float time = 0,
            float layerOffset = 0,
            Similarity2D localTransform = default)
        {
            foreach (var item in Items) item.Paint(mesh, pose, time, layerOffset, localTransform);
        }

        public override PosedGraphic? Renumbered(SkeletonMap2D map, float scale = 1)
        {
            var kept = ImmutableArray.CreateBuilder<PosedGraphic>(Items.Length);
            foreach (var item in Items)
            {
                if (item.Renumbered(map, scale) is { } mapped) kept.Add(mapped);
            }
            return kept.Count == 0 ? null : Group(kept.ToImmutable());
        }

        public override void TraceRest(
            Skeleton2D skeleton,
            ReadOnlySpan<RigidTransform2D> restWorld,
            List<Vector2f> points,
            Similarity2D localTransform = default)
        {
            foreach (var item in Items) item.TraceRest(skeleton, restWorld, points, localTransform);
        }

        public override PosedGraphic MapStyle(
            Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
            Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            new GroupPosedGraphic([.. Items.Select(item => item.MapStyle(mapMaterial, mapEffect))]);
    }
}
