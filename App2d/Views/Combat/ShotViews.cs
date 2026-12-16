using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Textures;
using App2d.Simulation.Combat;

namespace App2d.Views.Combat;

/// <summary>
/// Draws one shooter's shots in flight: an enemy's, or the player's. A shot carrying a <see cref="CharacterPart"/> (such as a
/// rock or spear) renders its standalone <see cref="RenderGraphic"/> directly with <see cref="GraphicVisual2D"/>; any other is an arrow.
/// </summary>
internal sealed class ShotViews(Scene2D scene, TextureCache2D textures) : IDisposable
{
    private readonly List<View> _views = [];

    public void Update(IReadOnlyList<Shot> flying, bool visible)
    {
        var count = visible ? flying.Count : 0;
        for (var i = 0; i < count; i++)
        {
            var shot = flying[i];
            if (i == _views.Count)
            {
                _views.Add(new(scene, textures, shot));
            }
            else if (!_views[i].Fits(shot))
            {
                _views[i].Remove();
                _views[i] = new(scene, textures, shot);
            }

            _views[i].Show(shot);
        }

        for (var i = count; i < _views.Count; i++)
        {
            _views[i].Hide();
        }
    }

    public void Dispose()
    {
        foreach (var view in _views)
        {
            view.Remove();
        }
    }

    private sealed class View
    {
        private readonly Scene2D _scene;
        private readonly CharacterPart? _part;
        private readonly Vector2f _size, _middle;
        private readonly GraphicVisual2D? _thing;
        private readonly WorldObject2D? _arrow;

        public View(Scene2D scene, TextureCache2D textures, Shot shot)
        {
            _scene = scene;
            _part = shot.Part;
            _size = shot.Size;
            if (shot.Part is { } part)
            {
                _middle = part.Bounds().Center;
                _thing = new(part.Visual) { Scale = shot.Scale };
                scene.Add(_thing, DrawLayers.Shots);
            }
            else
            {
                _arrow = ArrowVisual.Create(textures, shot.Size);
                scene.Add(_arrow, DrawLayers.Shots);
            }
        }

        public bool Fits(Shot shot) => ReferenceEquals(shot.Part, _part) && (_thing is { } thing ? thing.Scale == shot.Scale : _size == shot.Size);

        public void Show(Shot shot)
        {
            if (_thing is { } thing)
            {
                var axis = shot.Pointed && shot.Velocity.LengthSquared() > 0 ? Vector2f.Normalize(shot.Velocity) : Vector2f.UnitX;
                var middle = axis * _middle.X + new Vector2f(-axis.Y, axis.X) * _middle.Y;
                thing.Transform = Similarity2D.FromAxis(shot.Position / thing.Scale - middle, axis);
                thing.IsVisible = true;
            }
            else
            {
                _arrow!.Position = shot.Position;
                _arrow.Rotation = shot.Velocity.AngleRadians;
                _arrow.IsVisible = true;
            }
        }

        public void Hide()
        {
            if (_thing is { } thing) thing.IsVisible = false;
            if (_arrow is { } arrow) arrow.IsVisible = false;
        }

        public void Remove()
        {
            if (_thing is { } thing) _scene.Remove(thing);
            if (_arrow is { } arrow) _scene.Remove(arrow);
        }
    }
}

internal static class ArrowVisual
{
    public static WorldObject2D Create(TextureCache2D textures, Vector2f size) =>
        new(AxisAlignedRectangle2D.FromSize(size), new SpriteShader2D(textures.Load("effects/bow/arrow.png")));
}
