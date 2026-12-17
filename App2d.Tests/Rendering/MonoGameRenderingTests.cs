using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Textures;
using App2d.Rendering;
using Microsoft.Xna.Framework.Graphics;
using Texture2D = App2d.Core.Rendering.Textures.Texture2D;

namespace App2d.Tests.Rendering;

[Collection("Graphics")]
public sealed class MonoGameRenderingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TriangleRendersFilledAndWithAnOutline(bool overlay)
    {
        using var graphics = new GraphicsTestContext();
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        var triangle = Triangle2D.Create(new(-16, -12), new(16, -12), new(0, 16));
        var item = new WorldObject2D(triangle, new SolidColorShader(Color4b.Lime));
        renderer.BeginFrame(128, 128);
        renderer.Clear(Color4b.Transparent);
        if (overlay)
        {
            renderer.Draw(item, RenderMaterial2D.FromColors(Color4b.Lime, Color4b.White));
        }
        else
        {
            renderer.Draw(item);
        }

        renderer.EndFrame();

        var pixels = graphics.ReadPixels();
        Assert.Equal(Color4b.Lime, pixels[64 * 128 + 64]);
        if (overlay)
        {
            Assert.Equal(Color4b.White, pixels[76 * 128 + 64]);
        }

        Assert.Equal(Color4b.Transparent, pixels[84 * 128 + 64]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HalfSpacesStillRenderWithObjectOwnedBoundsAndRejectSprites(bool overlay)
    {
        using var texture = CreateTexture();
        using var graphics = new GraphicsTestContext();
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        var halfSpace = HalfSpace2D.Create(Vector2f.UnitY, 0);
        var item = new WorldObject2D(halfSpace, new SolidColorShader(Color4b.Blue));
        renderer.BeginFrame(128, 128);
        renderer.Clear(Color4b.Transparent);
        if (overlay)
        {
            renderer.Draw(item, RenderMaterial2D.FromColors(Color4b.Blue, Color4b.White));
        }
        else
        {
            renderer.Draw(item);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            renderer.Draw(new WorldObject2D(halfSpace, new SpriteShader2D(texture, TextureFilter.Point))));
        renderer.EndFrame();

        var pixels = graphics.ReadPixels();
        Assert.Equal(Rect2f.CreateUnbounded(new(float.NegativeInfinity), new(float.PositiveInfinity, 0)), item.LocalBounds);
        Assert.Equal(Color4b.Blue, pixels[80 * 128 + 64]);
        Assert.Equal(Color4b.Transparent, pixels[48 * 128 + 64]);
    }

    [Fact]
    public void SharedContoursRenderRoundPrimitivesInWorldAndScreenCoordinates()
    {
        using var graphics = new GraphicsTestContext();
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        renderer.BeginFrame(128, 128);
        renderer.Clear(Color4b.Transparent);
        renderer.Draw(new WorldObject2D(Circle2D.Create(12, new(-30, 20)), new SolidColorShader(Color4b.Lime)));
        renderer.Draw(new WorldObject2D(Capsule2.Create(new(10, 20), new(35, 20), 8), new SolidColorShader(Color4b.Blue)));
        renderer.DrawScreenRoundedRectangle(new(10, 95, 60, 120), 10, Color4b.Red);
        renderer.DrawWorldCircle(new(0, -10), 8, Color4b.White);
        renderer.EndFrame();

        var pixels = graphics.ReadPixels();
        Assert.Equal(Color4b.Lime, pixels[44 * 128 + 34]);
        Assert.Equal(Color4b.Transparent, pixels[44 * 128 + 48]);
        Assert.Equal(Color4b.Blue, pixels[44 * 128 + 80]);
        Assert.Equal(Color4b.Blue, pixels[44 * 128 + 103]);
        Assert.Equal(Color4b.Transparent, pixels[55 * 128 + 80]);
        Assert.Equal(Color4b.Red, pixels[107 * 128 + 35]);
        Assert.Equal(Color4b.Transparent, pixels[95 * 128 + 10]);
        Assert.Equal(Color4b.White, pixels[74 * 128 + 72]);
        Assert.Equal(Color4b.Transparent, pixels[74 * 128 + 64]);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void SpritePreservesImageOrientationAndFlips(bool flipX, bool flipY)
    {
        using var texture = CreateTexture();
        using var graphics = new GraphicsTestContext();
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        var sprite = new SpriteShader2D(texture, TextureFilter.Point) { FlipX = flipX, FlipY = flipY };
        renderer.BeginFrame(128, 128);
        renderer.Clear(Color4b.Transparent);
        renderer.Draw(new WorldObject2D(Rectangle2D.FromSize(64, 64), sprite));
        renderer.EndFrame();
        var pixels = graphics.ReadPixels();
        Color4b[] expected = [Color4b.Red, Color4b.Lime, Color4b.Blue, Color4b.Yellow];
        for (var y = 0; y < 2; y++)
        {
            for (var x = 0; x < 2; x++)
            {
                Assert.Equal(expected[(flipY ? 1 - y : y) * 2 + (flipX ? 1 - x : x)], pixels[(48 + 32 * y) * 128 + 48 + 32 * x]);
            }
        }
    }

    [Fact]
    public void TextureUploadPreservesChannelsAndBlendsStraightAlphaOnce()
    {
        using var texture = CreateTexture(translucent: true);
        Assert.Equal(new Color4b(255, 0, 0, 128), texture.CopyPixels()[0]);
        using var graphics = new GraphicsTestContext();
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        renderer.BeginFrame(128, 128);
        renderer.Clear(Color4b.Blue);
        renderer.Draw(new WorldObject2D(Rectangle2D.FromSize(128, 128), new SpriteShader2D(texture, TextureFilter.Point)));
        renderer.EndFrame();
        var color = graphics.ReadPixels()[16 * 128 + 16];
        Assert.InRange(color.R, (byte)127, (byte)129);
        Assert.Equal(0, color.G);
        Assert.InRange(color.B, (byte)126, (byte)128);
        Assert.Equal(255, color.A);
    }

    [Fact]
    public void TiledTextureRepeatsAtLocalOriginAndKeepsItsOriginalYConvention()
    {
        using var texture = CreateTexture();
        using var graphics = new GraphicsTestContext();
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        renderer.BeginFrame(128, 128);
        renderer.Clear(Color4b.Transparent);
        renderer.Draw(new WorldObject2D(Rectangle2D.FromSize(64, 64),
            new TextureShader2D(texture, new Vector2f(32), filterMode: TextureFilter.Point)));
        renderer.EndFrame();
        var pixels = graphics.ReadPixels();
        Assert.Equal(Color4b.Blue, pixels[40 * 128 + 40]);
        Assert.Equal(pixels[40 * 128 + 40], pixels[40 * 128 + 72]);
        Assert.Equal(pixels[40 * 128 + 40], pixels[72 * 128 + 40]);
    }

    [Fact]
    public void TiledTextureWithImageOriginDrawsUprightFromThatCorner()
    {
        using var texture = CreateTexture();
        using var graphics = new GraphicsTestContext();
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        renderer.BeginFrame(128, 128);
        renderer.Clear(Color4b.Transparent);
        renderer.Draw(new WorldObject2D(Rectangle2D.FromSize(64, 64),
            new TextureShader2D(texture, new Vector2f(64), filterMode: TextureFilter.Point, imageOrigin: new Vector2f(-32, 32))));
        renderer.EndFrame();
        var pixels = graphics.ReadPixels();
        Assert.Equal(Color4b.Red, pixels[40 * 128 + 40]);
        Assert.Equal(Color4b.Lime, pixels[40 * 128 + 88]);
        Assert.Equal(Color4b.Blue, pixels[88 * 128 + 40]);
    }

    [Fact]
    public void GradientAndLayerOrderSurviveMaterialBatchChanges()
    {
        using var graphics = new GraphicsTestContext();
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        var scene = new Scene2D
        {
            { new WorldObject2D(Rectangle2D.FromSize(64, 64), new SolidColorShader(Color4b.Lime)), 1 },
            new WorldObject2D(Rectangle2D.FromSize(96, 96), new LinearGradientShader(Color4b.Red, Color4b.Blue))
        };
        renderer.BeginFrame(128, 128);
        renderer.Clear(Color4b.Transparent);
        renderer.Draw(scene);
        renderer.EndFrame();
        var pixels = graphics.ReadPixels();
        Assert.Equal(Color4b.Lime, pixels[64 * 128 + 64]);
        Assert.True(pixels[20 * 128 + 64].R > pixels[20 * 128 + 64].B);
        Assert.True(pixels[108 * 128 + 64].B > pixels[108 * 128 + 64].R);
    }

    [Fact]
    public void ResizeAndTextureUnloadLeaveRendererUsable()
    {
        using var texture = CreateTexture();
        using var graphics = new GraphicsTestContext();
        var camera = new Camera2D();
        using var renderer = new Renderer2D(camera, graphics.Device);
        renderer.BeginFrame(128, 128);
        renderer.Draw(new WorldObject2D(Rectangle2D.FromSize(64, 64), new SpriteShader2D(texture, TextureFilter.Point)));
        renderer.EndFrame();
        texture.Dispose();
        renderer.BeginFrame(64, 96);
        renderer.Clear(Color4b.Blue);
        renderer.DrawScreenRoundedRectangle(new(4, 4, 40, 40), 8, Color4b.Red);
        renderer.DrawScreenText("HUD — 120", new(4, 80), Color4b.White);
        renderer.EndFrame();
        Assert.Equal(new Vector2f(64, 96), camera.ViewportSize);
        Assert.Equal(Color4b.Red, graphics.ReadPixels()[20 * 128 + 20]);
        Assert.Throws<ObjectDisposedException>(() => texture.CopyPixels());
    }

    private static Texture2D CreateTexture(bool translucent = false)
    {
        var path = Path.Combine(Path.GetTempPath(), $"app2d-render-{Guid.NewGuid():N}.png");
        try
        {
            using var bitmap = new Bitmap(2, 2);
            bitmap.SetPixel(0, 0, Color.FromArgb(translucent ? 128 : 255, 255, 0, 0));
            bitmap.SetPixel(1, 0, Color.Lime);
            bitmap.SetPixel(0, 1, Color.Blue);
            bitmap.SetPixel(1, 1, Color.Yellow);
            bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            return Texture2D.Load(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
