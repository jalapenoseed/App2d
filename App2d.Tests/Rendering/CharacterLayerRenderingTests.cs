using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Characters;
using App2d.Rendering;
using Microsoft.Xna.Framework.Graphics;
using System.Numerics;
using Matrix = Microsoft.Xna.Framework.Matrix;

namespace App2d.Tests.Rendering;

[Collection("Graphics")]
public sealed class CharacterLayerRenderingTests
{
    [Fact]
    public void FixedCameraEncodesLayersWithoutMovingStoredGeometry()
    {
        var drawing = new LayeredMesh
        {
            Layer = -.3f
        };
        drawing.Triangle(new(-16, -16, 0), new(16, -16, 0), new(0, 16, 0), Color4b.Red);
        drawing.Layer = .3f;
        drawing.Triangle(new(-16, -16, 0), new(16, -16, 0), new(0, 16, 0), Color4b.Blue);
        Assert.All(drawing.Vertices.ToArray(), v => Assert.Equal(0, v.Position.Z));
        Assert.Equal(0, drawing.Min.Z);
        Assert.Equal(0, drawing.Max.Z);

        using var graphics = new GraphicsTestContext();
        using var target = RenderCapture2D.CreateTarget(graphics.Device, 128, 128, DepthFormat.Depth24, 0);
        using var renderer = new PointCharacterRenderer(graphics.Device);
        using (graphics.Device.UseRenderTarget(target, Color4b.White))
            renderer.Draw(drawing, LayeredMeshRenderer.Projection(128, 128, new(64), 1), Matrix.Identity);
        var pixels = new Color4b[128 * 128];
        target.GetData(pixels);
        Assert.Equal(Color4b.Red, pixels[64 * 128 + 64]);
    }

    [Fact]
    public void LayerOrderBeatsPhysicalZBetweenLayersWhilePhysicalZResolvesReliefWithinALayer()
    {
        var drawing = new LayeredMesh
        {
            // A 3D prop reaching 1m toward the camera on a back arm layer (+0.1) must not poke through a flat torso layer (0).
            Layer = .1f
        };
        drawing.Triangle(new(-44, -16, -1), new(-12, -16, -1), new(-28, 16, -1), Color4b.Blue);
        drawing.Layer = 0;
        drawing.Triangle(new(-44, -16), new(-12, -16), new(-28, 16), Color4b.Red);

        // Within the same layer, physical Z still resolves 3D front-vs-back self-occlusion.
        drawing.Layer = .1f;
        drawing.Triangle(new(12, -16, .2f), new(44, -16, .2f), new(28, 16, .2f), Color4b.Blue);
        drawing.Triangle(new(12, -16, -.2f), new(44, -16, -.2f), new(28, 16, -.2f), Color4b.Lime);

        using var graphics = new GraphicsTestContext();
        using var target = RenderCapture2D.CreateTarget(graphics.Device, 128, 128, DepthFormat.Depth24, 0);
        using var renderer = new PointCharacterRenderer(graphics.Device);
        using (graphics.Device.UseRenderTarget(target, Color4b.White))
            renderer.Draw(drawing, LayeredMeshRenderer.Projection(128, 128, new(64), 1), Matrix.Identity);
        var pixels = new Color4b[128 * 128];
        target.GetData(pixels);
        Assert.Equal(Color4b.Red, pixels[64 * 128 + 36]);
        Assert.Equal(Color4b.Lime, pixels[64 * 128 + 92]);
    }

    [Fact]
    public void CopySpatialToMapsFlatLayersAnd3DSolidsIntoRealWorldZForPerspectiveRendering()
    {
        var pose = Core.Characters.CharacterPose.Rest(Cast.Skeletons.PersonSkeleton.Skeleton);
        var mesh = new LayeredMesh();
        AttachmentPainter.Paint(mesh, pose.Posed, Roster.Hero.Drawn(pose));

        var spatial = new TriangleMeshBuilder3D<VertexPositionColorTexture, Color4b, ColoredVertexFactory>();
        mesh.CopySpatialTo(spatial);
        Assert.Equal(mesh.Count, spatial.Count);
        Assert.True(spatial.Max.Z - spatial.Min.Z > .25f);

        using var graphics = new GraphicsTestContext(DepthFormat.Depth24);
        using var renderer = new Renderer3D(graphics.Device);
        var camera = Camera3D.Perspective(new(.4f, 1.1f, 3.2f), new(0, .9f, 0), Vector3f.UnitY, 1f);
        renderer.Clear(Color4b.Black);
        renderer.Draw(spatial, Frame3D.Identity, camera);
        Assert.Contains(graphics.ReadPixels(), pixel => pixel != Color4b.Black);
    }

    [Fact]
    public void GraphicVisual2DRendersComposite2DAnd3DGraphicsWithoutASkeleton()
    {
        var backdrop = RenderGraphic.Shape(Circle2D.Create(24f), new() { Fill = "#0000ff" }, layer: .2f);
        var relief = RenderGraphic.Extrude(Rectangle2D.FromSize(20f, 20f), new() { Fill = "#ff0000" }, 10f, layer: -.1f);
        var visual = new GraphicVisual2D(RenderGraphic.Group(backdrop, relief))
        {
            Rotation3D = Quaternion.CreateFromAxisAngle(Vector3.UnitY, .35f)
        };
        var scene = new Scene2D();
        scene.Add(visual);

        using var graphics = new GraphicsTestContext(DepthFormat.Depth24);
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        renderer.BeginFrame(128, 128);
        renderer.Clear(Color4b.White);
        scene.Draw(renderer);
        renderer.EndFrame();

        var pixels = graphics.ReadPixels();
        var center = pixels[64 * 128 + 64];
        Assert.True(center.R > 120 && center.B == 0);
        Assert.Contains(pixels, pixel => pixel == Color4b.Blue);
    }
}
