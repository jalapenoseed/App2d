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

namespace App2d.Core.Rendering;

/// <summary>One corner of a stretched <see cref="PosedGraphic.Skin"/>: a point in a mount's axes, with a layer offset over that mount's.</summary>
public readonly record struct SkinCorner(MountId Mount, Vector2f Point, float Layer = 0);

/// <summary>Displaces a 3D solid's local vertices using the live skeleton pose while preserving mesh topology.</summary>
public delegate void SolidPoseDeform(MountId mount, PosedSkeleton2D pose, Span<Vector3f> vertices, float time);

/// <summary>
/// Artwork that needs the whole posed <see cref="Skeleton2D"/> to draw, where a <see cref="RenderGraphic"/> on one mount will
/// not do: a curved stroke through several joints, a polygon stretched across several mounts, or a solid the pose deforms.
/// The <see cref="Attachment"/> that carries it says where it sits: its mount, layer and local transform.
/// </summary>
public abstract record PosedGraphic
{
    public virtual bool HasVertexEffects => false;

    public abstract void Paint(LayeredMesh mesh, PosedSkeleton2D pose, Attachment on, float time);

    /// <summary>
    /// Re-indexes joints and mounts through a <see cref="SkeletonGraft2D"/> map; returns null when any anchor was removed.
    /// A <paramref name="scale"/> other than 1 is taken into the graphic itself. An <see cref="Attachment"/> on a mount
    /// passes 1 and carries the scale in its own transform, so the scale is never applied twice.
    /// </summary>
    public abstract PosedGraphic? Renumbered(SkeletonMap2D map, float scale = 1);

    /// <summary>Traces resting 2D points in skeleton space so character height can be measured without exposing render internals.</summary>
    public virtual void TraceRest(Skeleton2D skeleton, ReadOnlySpan<RigidTransform2D> restWorld, List<Vector2f> points, Similarity2D localTransform) { }

    public abstract PosedGraphic MapStyle(Func<RenderMaterial2D, RenderMaterial2D> mapMaterial, Func<RenderEffect2D, RenderEffect2D>? mapEffect = null);

    /// <summary>A smooth ribbon through two or more joints, interpolating joint layers along its length.</summary>
    public static PosedGraphic Limb(ImmutableArray<JointId> joints, RenderMaterial2D material, float softness = 1, int sections = 20)
    {
        Ensure.ThrowIf(joints.IsDefault || joints.Length < 2, "A limb graphic needs at least two joints.");
        Ensure.NotNull(material);
        return new LimbPathGraphic(joints, material, softness, sections);
    }

    /// <summary>A polygon whose corners ride on different skeleton mounts, stretching markings and vertices with the pose.</summary>
    public static PosedGraphic Skin(SimplePolygon2D outline, ImmutableArray<SkinCorner> corners, RenderMaterial2D material, ImmutableArray<RenderEffect2D> effects = default)
    {
        Ensure.NotNull(outline);
        Ensure.ThrowIf(corners.IsDefault || corners.Length != outline.Vertices.Length, "Skin corners must match outline vertex count.");
        Ensure.NotNull(material);
        return new SkinnedPolygonGraphic(outline, corners, material, effects.IsDefault ? [] : effects);
    }

    /// <summary>A 3D solid on the attachment's mount whose vertices the skeleton pose moves each frame (such as a robe skirt or cape).</summary>
    public static PosedGraphic DeformSolid(IndexedMesh3D solid, RenderMaterial2D material, SolidPoseDeform deform)
    {
        Ensure.NotNull(solid);
        Ensure.NotNull(material);
        Ensure.NotNull(deform);
        return new DeformableSolidGraphic(solid, material, deform);
    }

    internal sealed record LimbPathGraphic(ImmutableArray<JointId> Joints, RenderMaterial2D Material, float Softness, int Sections) : PosedGraphic
    {
        public override void Paint(LayeredMesh mesh, PosedSkeleton2D pose, Attachment on, float time)
        {
            var previous = mesh.Layer;
            mesh.Layer = 0;
            var width = Material.StrokeWidth ?? 0;
            var offset = on.LocalTransform.Translation;
            if (Joints.Length == 2)
            {
                PaintSegment(mesh, JointPoint(pose.World, Joints[0], offset), JointPoint(pose.World, Joints[1], offset), Material,
                    pose.LayerOf(Joints[0]) + on.Layer, pose.LayerOf(Joints[1]) + on.Layer);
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
                jointLayers[i] = pose.LayerOf(Joints[i]) + on.Layer;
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

        public override PosedGraphic? Renumbered(SkeletonMap2D map, float scale = 1)
        {
            foreach (var joint in Joints)
                if (map[joint] == JointId.None) return null;
            return this with { Joints = [.. Joints.Select(j => map[j])] };
        }

        public override void TraceRest(Skeleton2D skeleton, ReadOnlySpan<RigidTransform2D> restWorld, List<Vector2f> points, Similarity2D localTransform)
        {
            var offset = localTransform.Translation;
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

        public override PosedGraphic MapStyle(Func<RenderMaterial2D, RenderMaterial2D> mapMaterial, Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            this with { Material = mapMaterial(Material) };
    }

    internal sealed record SkinnedPolygonGraphic(SimplePolygon2D Outline, ImmutableArray<SkinCorner> Corners, RenderMaterial2D Material, ImmutableArray<RenderEffect2D> Effects) : PosedGraphic
    {
        private Derived<Rect2f> _restBounds;

        // Get-only: the kept rest bounds are worked out from the outline, so `with` must not be able to change it.
        public SimplePolygon2D Outline { get; } = Outline;

        public override bool HasVertexEffects => RenderGraphic.HasAnyVertexEffect(Effects);
        private Rect2f RestBounds => _restBounds.TryGet(out var bounds) ? bounds : _restBounds.Set(Rect2f.FromPoints(Outline.Vertices));

        public override void Paint(LayeredMesh mesh, PosedSkeleton2D pose, Attachment on, float time)
        {
            var previous = mesh.Layer;
            mesh.Layer = 0;
            var surface = Effects.IsDefaultOrEmpty ? null : PreparedSurface2D.For(Outline, Effects);
            var count = Corners.Length;
            Span<Vector3f> points = count <= 128 ? stackalloc Vector3f[count] : new Vector3f[count];
            Span<float> layers = count <= 128 ? stackalloc float[count] : new float[count];
            var transform = on.LocalTransform;
            for (var i = 0; i < count; i++)
            {
                var corner = Corners[i];
                var point = pose.Skeleton.Mounts[(int)corner.Mount].World(pose.World).TransformPoint(transform.TransformPoint(corner.Point));
                points[i] = new(surface?.DeformPoint(point, time) ?? point, 0);
                layers[i] = pose.MountLayer(corner.Mount) + corner.Layer + on.Layer;
            }
            if (Material.FillColor is { } fill)
            {
                if (Material.GradientEndColor is { } bottom)
                {
                    var rest = Outline.Vertices;
                    var bounds = RestBounds;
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
            foreach (var corner in Corners)
                if (map[corner.Mount] == MountId.None) return null;
            var effects = Effects;
            if (scale != 1 && !effects.IsDefaultOrEmpty)
            {
                var transform = Similarity2D.FromScale(scale);
                effects = [.. effects.Select(effect => effect.Transformed(transform))];
            }
            ImmutableArray<SkinCorner> corners = [.. Corners.Select(c => c with { Mount = map[c.Mount], Point = c.Point * scale })];
            return scale == 1
                ? this with { Corners = corners, Effects = effects }
                : new SkinnedPolygonGraphic(Outline.Scale(scale), corners, Material, effects);
        }

        public override PosedGraphic MapStyle(Func<RenderMaterial2D, RenderMaterial2D> mapMaterial, Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            this with
            {
                Material = mapMaterial(Material),
                Effects = mapEffect is null || Effects.IsDefaultOrEmpty ? Effects : [.. Effects.Select(mapEffect)]
            };
    }

    internal sealed record DeformableSolidGraphic(IndexedMesh3D Solid, RenderMaterial2D Material, SolidPoseDeform Deform) : PosedGraphic
    {
        public override bool HasVertexEffects => true;

        public override void Paint(LayeredMesh mesh, PosedSkeleton2D pose, Attachment on, float time)
        {
            var count = Solid.Vertices.Count;
            Span<Vector3f> vertices = count <= 512 ? stackalloc Vector3f[count] : new Vector3f[count];
            for (var i = 0; i < count; i++) vertices[i] = Solid.Vertices[i];
            Deform(on.Mount, pose, vertices, time);
            RenderGraphic.PaintSolid(mesh, Solid, on.Place(pose.MountFrame(on.Mount)), Material, pose.MountLayer(on.Mount) + on.Layer, vertices);
        }

        public override PosedGraphic? Renumbered(SkeletonMap2D map, float scale = 1)
        {
            // The deform works on the solid's own vertices, so a scale cannot be taken into the solid.
            Ensure.ThrowIf(scale != 1, "A deformable solid is scaled by the attachment that mounts it.");
            return this;
        }

        public override PosedGraphic MapStyle(Func<RenderMaterial2D, RenderMaterial2D> mapMaterial, Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            this with { Material = mapMaterial(Material) };
    }
}
