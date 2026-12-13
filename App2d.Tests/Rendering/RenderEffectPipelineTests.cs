using App2d.Core.Geometry.Shapes;
using App2d.Core.Rendering;
using App2d.Rendering;
using System.Collections.Immutable;
using System.Numerics;

namespace App2d.Tests.Rendering;

[Collection("Graphics")]
public sealed class RenderEffectPipelineTests
{
    [Fact]
    public void PosedMeshEffectsComposePositionAndColorBeforeSubmission()
    {
        var mesh = new LayeredMesh(3);
        mesh.Layer = 4;
        mesh.Triangle(new Vector3f(0, 0, 1), new(2, 0, 2), new(0, 2, 3), Color4b.Blue);
        var originalVersion = mesh.Version;

        mesh.ApplyVertexEffects([new ShiftX(), new TintShiftedVertices()], 2);

        Assert.Equal(new Vector3f(2, 0, 1), mesh.Min);
        Assert.Equal(new Vector3f(4, 2, 3), mesh.Max);
        Assert.Equal(Color4b.Blue, mesh.Vertices[0].Color);
        Assert.Equal(Color4b.Orange, mesh.Vertices[1].Color);
        Assert.Equal(4f, mesh.Vertices[1].Layer);
        Assert.True(mesh.Version > originalVersion);
    }

    [Fact]
    public void TwoDrawsShareLocalMarkingsAndComposeVertexEffectsBeforePlacement()
    {
        using var graphics = new GraphicsTestContext();
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        var shape = Rectangle2D.FromSize(20, 20);
        var rightHalf = new RightHalf();
        RenderMaterial2D material = new() { Fill = "#0000ff" };
        ImmutableArray<RenderEffect2D> effects =
        [
            new WaveEffect2D(new(5, 0), Vector2f.Zero, 1),
            rightHalf,
            new DoubleX()
        ];

        renderer.BeginFrame(128, 128, MathF.PI / 2);
        renderer.Clear(Color4b.White);
        renderer.Draw(shape, material, effects);
        renderer.Draw(shape, material, Matrix3x2.CreateTranslation(0, 32), effects);
        renderer.EndFrame();

        var pixels = graphics.ReadPixels();
        foreach (var y in new[] { 64, 32 })
        {
            Color4b At(int x) => pixels[y * 128 + x];
            // Local X first shifts by 5, then doubles: left edge -10, center 10, right edge 30.
            Assert.Equal(Color4b.White, At(52));
            Assert.Equal(Color4b.Blue, At(56));
            Assert.Equal(Color4b.Blue, At(72));
            Assert.Equal(Color4b.Red, At(76));
            Assert.Equal(Color4b.Red, At(92));
            Assert.Equal(Color4b.White, At(96));
        }
        Assert.Equal(1, rightHalf.Preparations);
    }

    private sealed record DoubleX : VertexEffect2D
    {
        public override Vector2f Deform(Vector2f point, float time) => new(2 * point.X, point.Y);
    }

    private sealed record ShiftX : MeshVertexEffect2D
    {
        public override LayeredVertex Apply(LayeredVertex vertex, float time) =>
            vertex with { Position = vertex.Position + new Vector3f(time, 0, 0) };
    }

    private sealed record TintShiftedVertices : MeshVertexEffect2D
    {
        public override LayeredVertex Apply(LayeredVertex vertex, float time) =>
            vertex.Position.X > time ? vertex with { Color = Color4b.Orange } : vertex;
    }

    private sealed record RightHalf : MarkingEffect2D
    {
        public int Preparations { get; private set; }

        public override void Prepare(Shape2D shape, List<PaintPatch> output)
        {
            Preparations++;
            output.Add(new("#ff0000", [new(0, -20), new(20, -20), new(20, 20), new(0, 20)]));
        }
    }
}
