using App2d.Core.Geometry.Shapes;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Textures;
using App2d.Rendering;
using App2d.Simulation.Player;
using Microsoft.Xna.Framework.Graphics;
using Texture2D = App2d.Core.Rendering.Textures.Texture2D;

namespace App2d.Views.Hero;

/// <summary>
/// Optional Spellworks sheets. The shared texture cache owns the decoded PNGs and the renderer
/// premultiplies their straight-alpha colors on upload. Each missing clip keeps its vector art.
/// </summary>
internal sealed class Spellworks(TextureCache2D? textures)
{
    public Clip? EnergyCast { get; } = Clip.Load(textures, "energy-cast", 18, 64);
    public Clip? EnergyFlight { get; } = Clip.Load(textures, "energy-flight", 12, 96, .72f);
    public Clip? EnergyImpact { get; } = Clip.Load(textures, "energy-impact", 12, 96);
    public Clip? StickyCast { get; } = Clip.Load(textures, "sticky-cast", 12, 64);
    public Clip? StickyFlight { get; } = Clip.Load(textures, "sticky-flight", 12, 96, .72f);
    public Clip? StickyFuse { get; } = Clip.Load(textures, "sticky-fuse", 45, 64);
    public Clip? StickyImpact { get; } = Clip.Load(textures, "sticky-impact", 18, 160);
    public Clip? StickyFizzle { get; } = Clip.Load(textures, "sticky-fizzle", 6, 48);
    public Clip? HealCast { get; } = Clip.Load(textures, "heal-cast", 30, 96);
    public Clip? HealPulse { get; } = Clip.Load(textures, "heal-pulse", 18, 112);
    public Clip? HealCancel { get; } = Clip.Load(textures, "heal-cancel", 6, 64);

    internal sealed class Clip
    {
        private const int Columns = 6;
        private readonly WorldObject2D _quad;
        private readonly TextureShader2D[] _frames;

        public static Clip? Load(TextureCache2D? cache, string key, int count, float size, float anchorX = .5f)
        {
            if (cache is null) return null;
            var path = $"effects/spellworks/{key}.png";
            if (!File.Exists(Path.Combine(cache.ContentRoot, path))) return null;
            Texture2D sheet;
            try
            {
                sheet = cache.Load(path);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine($"Cannot load {path}: {error.Message}");
                return null;
            }
            var cell = sheet.Width / Columns;
            var rows = (count + Columns - 1) / Columns;
            if (cell < 2 || sheet.Width != Columns * cell || sheet.Height != rows * cell) return null;
            return new Clip(sheet, cell, count, size, anchorX);
        }

        private Clip(Texture2D sheet, int cell, int count, float size, float anchorX)
        {
            // Keep the anchor at local zero so a leftward shot mirrors about its hit box.
            var rect = AxisAlignedRectangle2D.FromSize(size, size, new((.5f - anchorX) * size, 0));
            var topLeft = new Vector2f(-anchorX * size, size * .5f);
            // Map the rectangle edges to texel centers so linear filtering cannot sample another frame.
            var unitsPerPixel = size / (cell - 1);
            var extent = new Vector2f(sheet.Width, sheet.Height) * unitsPerPixel;
            _frames = new TextureShader2D[count];
            for (var i = 0; i < count; i++)
            {
                var x = i % Columns * cell + .5f;
                var y = i / Columns * cell + .5f;
                var origin = topLeft + new Vector2f(-x, y) * unitsPerPixel;
                _frames[i] = new(sheet, extent, TextureAddressMode.Clamp, TextureAddressMode.Clamp, imageOrigin: origin);
            }
            _quad = new(rect, _frames[0]);
        }

        public void Draw(Renderer2D renderer, Vector2f position, float progress, bool mirror = false)
        {
            _quad.Position = position;
            _quad.Scale = mirror ? new(-1, 1) : Vector2f.One;
            _quad.Shader = _frames[Math.Clamp((int)(progress * _frames.Length), 0, _frames.Length - 1)];
            renderer.Draw(_quad);
        }

        public void DrawFlight(Renderer2D renderer, ShotState shot)
        {
            // Both spells fly horizontally. Derive the loop phase from this shot's own travel,
            // so two projectiles in flight at once don't share a clock or keep ticking on pause.
            var cycles = shot.Velocity.X == 0 ? 0 : (shot.Position.X - shot.Origin.X) / (shot.Velocity.X * .4f);
            Draw(renderer, shot.Position, cycles - MathF.Floor(cycles), shot.Velocity.X < 0);
        }
    }
}
