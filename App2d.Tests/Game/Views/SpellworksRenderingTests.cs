using App2d.Core.Audio;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Textures;
using App2d.Rendering;
using App2d.Simulation.Player;
using App2d.Tests.Rendering;
using App2d.Views.Audio;
using App2d.Views.Hero;

namespace App2d.Tests.Game.Views;

[Collection("Graphics")]
public sealed class SpellworksRenderingTests
{
    [Fact]
    public void OverlappingImpactsKeepTheirOwnOriginsAndExpireIndependently()
    {
        using var graphics = new GraphicsTestContext(width: 256, height: 128);
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        using var textures = new TextureCache2D(TestAssetPath.StaticRoot);
        using var view = new SpellView(new SilentSink(), textures);

        (bool Left, bool Right) LitHalves()
        {
            renderer.BeginFrame(256, 128);
            renderer.Clear(Color4b.Transparent);
            view.Draw(renderer);
            renderer.EndFrame();
            var pixels = graphics.ReadPixels();
            bool left = false, right = false;
            for (var i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].A < 8) continue;
                if (i % 256 < 128) left = true;
                else right = true;
            }
            return (left, right);
        }

        view.Apply(default, [new EnergyBlastImpact(new(-60, 0))]);
        view.Advance(.20f);
        view.Apply(default, [new EnergyBlastImpact(new(60, 0))]);
        view.Advance(.05f);
        Assert.Equal((true, true), LitHalves());
        view.Advance(.16f);
        Assert.Equal((false, true), LitHalves());
        view.Advance(.20f);
        Assert.Equal((false, false), LitHalves());
    }

    [Fact]
    public void WorkshopPlatesLoadAndRenderOnTheGameDevice()
    {
        using var graphics = new GraphicsTestContext(width: 192, height: 192);
        using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
        using var textures = new TextureCache2D(TestAssetPath.StaticRoot);
        var fx = new Spellworks(textures);
        Assert.Equal(11, textures.Count);
        foreach (var plate in new[] {
            fx.EnergyCast, fx.EnergyFlight, fx.EnergyImpact,
            fx.StickyCast, fx.StickyFlight, fx.StickyFuse, fx.StickyImpact, fx.StickyFizzle,
            fx.HealCast, fx.HealPulse, fx.HealCancel })
        {
            Assert.NotNull(plate);
            renderer.BeginFrame(192, 192);
            renderer.Clear(Color4b.Transparent);
            plate.Draw(renderer, default, .36f);
            renderer.EndFrame();
            var pixels = graphics.ReadPixels();
            Assert.Contains(pixels, color => color.A > 45);
            Assert.Equal(Color4b.Transparent, pixels[0]);
        }
    }

    [Fact]
    public void FlightUsesTheRightCellAndMirrorsAroundTheHitBoxWhileMissingClipsStillDraw()
    {
        var root = Directory.CreateTempSubdirectory("app2d-spellworks-");
        try
        {
            // Only frame 7 has any paint: a green head at 72% and a half-alpha blue tail.
            var folder = root.CreateSubdirectory("effects/spellworks");
            using var sheet = new Bitmap(6 * 32, 2 * 32);
            using (var paint = Graphics.FromImage(sheet))
            {
                using var tail = new SolidBrush(Color.FromArgb(128, Color.Blue));
                paint.FillRectangle(tail, 32 + 9, 32 + 13, 8, 6);
                paint.FillRectangle(Brushes.Lime, 32 + 20, 32 + 13, 6, 6);
            }
            sheet.Save(Path.Combine(folder.FullName, "energy-flight.png"), System.Drawing.Imaging.ImageFormat.Png);

            using var graphics = new GraphicsTestContext();
            using var renderer = new Renderer2D(new Camera2D(), graphics.Device);
            using var textures = new TextureCache2D(root.FullName);
            using var view = new SpellView(new SilentSink(), textures);
            // 25 units at 100 units/s puts each shot 7.5 frames into its 12-frame loop.
            var spells = new SpellState
            {
                Blasts = [new(default, new(8, 30), new(100, 0), new(-17, 30)),
                          new(default, new(8, -30), new(-100, 0), new(33, -30))],
                StickyBlasts = [new(default, new(-34, 0), new(100, 0), default)]
            };
            view.Apply(new PlayerState { Spells = spells }, []);
            renderer.BeginFrame(128, 128);
            renderer.Clear(Color4b.Transparent);
            view.Draw(renderer);
            renderer.EndFrame();
            var pixels = graphics.ReadPixels();
            Color4b At(int x, int y) => pixels[y * 128 + x];
            Assert.Equal(Color4b.Lime, At(72, 34));
            Assert.Equal(Color4b.Lime, At(72, 94));
            Assert.Equal(new Color4b(0, 0, 128, 128), At(42, 34));
            Assert.Equal(At(42, 34), At(102, 94));
            Assert.Equal(Color4b.Transparent, At(102, 34));
            Assert.Equal(Color4b.Transparent, At(42, 94));
            Assert.True(At(30, 64).R > 230 && At(30, 64).A == 255); // Original ember.
            Assert.Equal(1, textures.Count);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private sealed class SilentSink : ISoundEffectSink2D<SoundEffect>
    {
        public void Play(SoundEffect effect) { }
    }
}
