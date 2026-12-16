using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Kinematics;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Characters;
using App2d.Rendering;
using Microsoft.Xna.Framework.Graphics;

namespace App2d.Tests.Rendering;

[Collection("Graphics")]
public sealed class CharacterEffectCullingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VertexEffectsCanMoveOffscreenCharacterArtIntoView(bool skinned)
    {
        using var graphics = new GraphicsTestContext(DepthFormat.Depth24);
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        var skeleton = new Skeleton2D(new Joint2D("root", Skeleton2D.NoParent, default)) { Mounts = [Mount2D.On("body", 0)] };
        var character = new CharacterVisual2D { Pose = CharacterPose.Rest(skeleton).At(new(100, 0), false) };
        var wave = new WaveEffect2D(new(-100, 0), default, 0, MathF.PI / 2);
        var shape = SimplePolygon2D.Create([new(-4, -4), new(4, -4), new(0, 4)]);
        var paint = new RenderMaterial2D { Fill = "#ff0000" };
        character.Drawn.Add(skinned
            ? Attachment.Skin("wing", shape, [.. shape.Vertices.ToArray().Select(p => new SkinCorner(0, p))], paint, effects: [wave])
            : Attachment.Shape("badge", 0, shape, paint, effects: [wave]));

        renderer.BeginFrame(128, 128);
        Assert.False(character.WorldBounds.Intersects(renderer.View.VisibleWorldBounds));
        renderer.Clear(Color4b.White);
        renderer.Draw(character);
        renderer.EndFrame();

        Assert.Equal(Color4b.Red, graphics.ReadPixels()[64 * 128 + 64]);
    }
}
