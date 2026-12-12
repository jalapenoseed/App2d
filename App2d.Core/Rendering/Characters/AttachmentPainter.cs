using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace App2d.Core.Rendering;

/// <summary>Paints the visible pieces of a posed character into its depth layer.</summary>
public static partial class AttachmentPainter
{
    public static void Paint(LayeredMesh mesh, PosedSkeleton2D pose, ImmutableArray<Attachment> attachments, float time = 0) =>
        Paint(mesh, pose, attachments.AsSpan(), time);

    [OverloadResolutionPriority(1)]
    public static void Paint(LayeredMesh mesh, PosedSkeleton2D pose, ReadOnlySpan<Attachment> attachments, float time = 0)
    {
        foreach (var attachment in attachments) attachment.Paint(mesh, pose, time);
        mesh.Layer = 0;
    }

    /// <summary>Resolves a binding against the current pose and paints its geometry at the resulting layer.</summary>
    public static void Paint(this Attachment attachment, LayeredMesh mesh, PosedSkeleton2D pose, float time = 0)
    {
        switch (attachment)
        {
            case MountedShape shape:
                mesh.Layer = pose.MountLayer(shape.Mount) + shape.Layer;
                if (shape.ExtrudedSolid is { } extrusion)
                {
                    Ensure.ThrowIf(!shape.Effects.IsDefaultOrEmpty, "Render effects require a flat surface.");
                    PaintSolid(mesh, extrusion, shape.Place(pose.MountFrame(shape.Mount)), shape.Material);
                }
                else if (pose.IsMountPlanar(shape.Mount))
                    ShapePainter2D.Paint(mesh, shape.Shape, shape.Material, shape.Place(pose.MountFrame2D(shape.Mount)), shape.Effects, time);
                else
                    ShapePainter2D.Paint(mesh, shape.Shape, shape.Material, shape.Place(pose.MountFrame(shape.Mount)), shape.Effects, time);
                break;
            case MountedSolid solid:
                mesh.Layer = pose.MountLayer(solid.Mount) + solid.Layer;
                var placement = solid.Place(pose.MountFrame(solid.Mount));
                if (solid.Deform is { } deform)
                {
                    var count = solid.Solid.Vertices.Count;
                    Span<Vector3f> vertices = count <= 512 ? stackalloc Vector3f[count] : new Vector3f[count];
                    for (var i = 0; i < count; i++) vertices[i] = solid.Solid.Vertices[i];
                    deform(solid, pose, vertices, time);
                    PaintSolid(mesh, solid.Solid, placement, solid.Material, vertices);
                }
                else
                    PaintSolid(mesh, solid.Solid, placement, solid.Material);
                break;
            case MountedPath path:
                PaintMountedPath(mesh, path, pose);
                break;
            case JointPath path:
                PaintJointPath(mesh, path, pose);
                break;
            case SkinnedShape skin:
                PaintSkin(mesh, skin, pose, time);
                break;
            default:
                throw new NotSupportedException($"Unsupported attachment type {attachment.GetType().Name}.");
        }
    }

    private static void PaintSolid(LayeredMesh mesh, IndexedMesh3D solid, Frame3D placement, RenderMaterial2D material,
        ReadOnlySpan<Vector3f> localVertices = default)
    {
        var edge = material.Edge;
        mesh.Solid(solid, placement, material.FillColor, edge?.Color, edge?.Width ?? 0, DirectionalLight3D.Props,
            gradientEnd: material.GradientEndColor, localVertices: localVertices);
    }

    private static void PaintSkin(LayeredMesh mesh, SkinnedShape skin, PosedSkeleton2D pose, float time)
    {
        mesh.Layer = 0;
        var surface = skin.Effects.IsDefaultOrEmpty ? null : PreparedSurface2D.For(skin.Outline, skin.Effects);
        var count = skin.Corners.Length;
        Span<Vector3f> points = count <= 128 ? stackalloc Vector3f[count] : new Vector3f[count];
        Span<float> layers = count <= 128 ? stackalloc float[count] : new float[count];
        for (var i = 0; i < count; i++)
        {
            var corner = skin.Corners[i];
            var point = pose.Skeleton.Mounts[(int)corner.Mount].World(pose.World).TransformPoint(corner.Point);
            points[i] = new(surface?.DeformPoint(point, time) ?? point, 0);
            layers[i] = pose.MountLayer(corner.Mount) + corner.Layer + skin.Layer;
        }
        if (skin.Material.FillColor is { } fill)
        {
            if (skin.Material.GradientEndColor is { } bottom)
            {
                var rest = skin.Outline.Vertices;
                var bounds = Rect2f.FromPoints(rest);
                foreach (var index in skin.Outline.Mesh.Indices)
                {
                    var color = LinearGradientShader.SampleY(fill, bottom, rest[index].Y, bounds.Min.Y, bounds.Max.Y);
                    mesh.Vertex(points[index], color, layer: layers[index]);
                }
            }
            else
            {
                foreach (var (a, b, c) in MeshTopology.Triangles(skin.Outline.Mesh.Indices))
                    mesh.Triangle(points[a], points[b], points[c], fill, layers[a], layers[b], layers[c]);
            }
        }
        surface?.Emit(mesh, points, layers);
        if (skin.Material.Edge is { } edge)
            mesh.Polygon(points, layers, null, edge.Color, edge.Width);
    }
}
