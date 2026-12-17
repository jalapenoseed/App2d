using App2d.Core;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Meshes.Tessellation;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Textures;
using App2d.Core.Validation;
using Microsoft.Xna.Framework.Graphics;
using System.Numerics;
using GpuTexture = Microsoft.Xna.Framework.Graphics.Texture2D;
using Texture2D = App2d.Core.Rendering.Textures.Texture2D;
using XnaMatrix = Microsoft.Xna.Framework.Matrix;
using XnaVector2 = Microsoft.Xna.Framework.Vector2;
using XnaVector3 = Microsoft.Xna.Framework.Vector3;

namespace App2d.Rendering;

/// <summary>Ordered GPU triangle batches using MonoGame's XNA graphics API.</summary>
public sealed partial class Renderer2D : IDisposable
{
    private readonly Camera2D _camera;
    private readonly GraphicsDevice _device;
    private readonly BasicEffect _effect;
    private readonly FontAtlas2D _font = new();
    private readonly VertexPositionColorTexture[] _vertices = new VertexPositionColorTexture[8190];
    private readonly Dictionary<Texture2D, Residency> _textures = [];
    private readonly LinkedList<Texture2D> _recentTextures = [];
    private readonly Dictionary<SamplerKey, SamplerState> _samplers = [];
    private GpuTexture? _batchTexture;
    private SamplerState? _batchSampler;
    private int _vertexCount;
    private long _textureBytes;
    private bool _frameActive;
    private bool _disposed;
    private float _effectTime;

    /// <summary>The view captured at the start of the frame, or the current parallax view while drawing a layer.</summary>
    public FrameView2D View { get; private set; }

    public Renderer2D(Camera2D camera, GraphicsDevice device)
    {
        _camera = Ensure.RequireNotNull(camera);
        _device = Ensure.RequireNotNull(device);
        _effect = new BasicEffect(device) { VertexColorEnabled = true, World = XnaMatrix.Identity, View = XnaMatrix.Identity };
    }

    public void BeginFrame(int width, int height) => BeginFrame(width, height, 0f);

    /// <summary>Captures the view and the time in seconds used by this frame's animated render effects.</summary>
    public void BeginFrame(int width, int height, float timeSeconds)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Ensure.ThrowIf(_frameActive, "EndFrame must be called before beginning another frame.");
        Ensure.Positive(width);
        Ensure.Positive(height);
        _effectTime = Ensure.Finite(timeSeconds);
        _camera.SetViewport(width, height);
        View = _camera.GetFrameView();
        _device.Viewport = new Viewport(0, 0, width, height);
        _effect.Projection = XnaMatrix.CreateOrthographicOffCenter(0, width, height, 0, 0, 1);
        _frameActive = true;
    }

    public void EndFrame()
    {
        RequireFrame();
        Flush();
        _batchTexture = null;
        _batchSampler = null;
        // Trim only after submission, so a queued batch never references an evicted texture.
        while (_textureBytes > TextureMemoryBudget2D.GpuResourceCacheBytes && _recentTextures.First is { } oldest)
        {
            ReleaseTexture(oldest.Value);
        }
        _meshes.Trim(MeshCacheBudgetBytes);

        _frameActive = false;
    }

    public void Clear(Color4b color)
    {
        RequireFrame();
        Flush();
        _device.Clear(color);
    }

    /// <summary>Device pixels per world unit for the current camera, for strokes that should scale with zoom.</summary>
    public float PixelsPerWorldUnit => _frameActive ? View.PixelsPerWorldUnit : _camera.PixelsPerWorldUnit;

    /// <summary>Draws everything in the scene, in the scene's order.</summary>
    public void Draw(Scene2D scene)
    {
        RequireFrame();
        Ensure.RequireNotNull(scene).Draw(this);
    }

    public void Draw(WorldObject2D worldObject)
    {
        RequireFrame();
        if (!worldObject.IsVisible || IsCulled(worldObject.WorldBounds))
        {
            return;
        }

        DrawMaterial(worldObject.Shape, View.LocalToDevice(worldObject.Matrix), worldObject.LocalBounds, worldObject.Shader);
    }

    private void SelectMaterial(IShader2D shader)
    {
        switch (shader)
        {
            case SpriteShader2D sprite:
                SelectTexture(sprite.Texture, new SamplerKey(TextureAddressMode.Clamp, TextureAddressMode.Clamp, sprite.FilterMode));
                break;
            case TextureShader2D tile:
                SelectTexture(tile.Texture, new SamplerKey(tile.TileModeX, tile.TileModeY, tile.FilterMode));
                break;
            default:
                SelectBatch(null, null);
                break;
        }
    }

    private void SelectTexture(Texture2D texture, SamplerKey key)
    {
        ObjectDisposedException.ThrowIf(texture.IsDisposed, texture);
        if (!_textures.TryGetValue(texture, out var resident))
        {
            var gpu = new GpuTexture(_device, texture.Width, texture.Height, false, SurfaceFormat.Color);
            try
            {
                var pixels = texture.CopyPixels();
                for (var i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = Color4b.FromNonPremultiplied(pixels[i].R, pixels[i].G, pixels[i].B, pixels[i].A);
                }

                gpu.SetData(pixels);
            }
            catch
            {
                gpu.Dispose();
                throw;
            }
            resident = new Residency(gpu, _recentTextures.AddLast(texture), (long)texture.Width * texture.Height * 4);
            _textures.Add(texture, resident);
            texture.Disposed += ReleaseTexture;
            _textureBytes += resident.Bytes;
        }
        else
        {
            _recentTextures.Remove(resident.Node);
            _recentTextures.AddLast(resident.Node);
        }
        if (!_samplers.TryGetValue(key, out var sampler))
        {
            sampler = new SamplerState { AddressU = key.X, AddressV = key.Y, Filter = key.Filter };
            _samplers.Add(key, sampler);
        }
        SelectBatch(resident.Texture, sampler);
    }

    private void SelectBatch(GpuTexture? texture, SamplerState? sampler)
    {
        if (_batchTexture == texture && _batchSampler == sampler)
        {
            return;
        }

        Flush();
        _batchTexture = texture;
        _batchSampler = sampler;
    }

    private void Flush()
    {
        if (_vertexCount == 0)
        {
            return;
        }

        SetMaterialState();
        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            ApplyBatchSampler();

            _device.DrawUserPrimitives(PrimitiveType.TriangleList, _vertices, 0, _vertexCount / 3);
        }
        _vertexCount = 0;
    }

    private void SetMaterialState()
    {
        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = DepthStencilState.None;
        _device.RasterizerState = RasterizerState.CullNone;
        _effect.TextureEnabled = _batchTexture is not null;
        _effect.Texture = _batchTexture;
    }

    private void ApplyBatchSampler()
    {
        if (_batchSampler is not null)
        {
            _device.SamplerStates[0] = _batchSampler;
        }
    }

    private void Triangle(VertexPositionColorTexture a, VertexPositionColorTexture b, VertexPositionColorTexture c)
    {
        if (_vertexCount + 3 > _vertices.Length)
        {
            Flush();
        }

        _vertices[_vertexCount++] = a;
        _vertices[_vertexCount++] = b;
        _vertices[_vertexCount++] = c;
    }

    private static VertexPositionColorTexture Vertex(Vector2f point, Color4b color, Vector2f uv = default) =>
        new(new XnaVector3(point.X, point.Y, 0),
            Color4b.FromNonPremultiplied(color.R, color.G, color.B, color.A), new XnaVector2(uv.X, uv.Y));

    private static VertexPositionColorTexture MaterialVertex(Vector2f local, Matrix3x2 matrix, Rect2f bounds, IShader2D shader)
    {
        var uv = Vector2f.Zero;
        switch (shader)
        {
            case SpriteShader2D sprite:
                uv = (local - bounds.Min) / bounds.Size;
                if (sprite.FlipX)
                {
                    uv = uv with { X = 1f - uv.X };
                }

                if (!sprite.FlipY)
                {
                    uv = uv with { Y = 1f - uv.Y };
                }

                break;
            case TextureShader2D tile:
                // Preserve local-origin tiling; unlike sprites, tiled images use positive local Y.
                uv = tile.ImageOrigin is { } origin
                    ? new Vector2f(local.X - origin.X, origin.Y - local.Y) / tile.TileSize
                    : local / tile.TileSize;
                break;
        }
        return Vertex(Vector2f.Transform(local, matrix), shader.GetVertexColor(local, bounds), uv);
    }

    public void DrawScreenRoundedRectangle(ScreenRectangle2D bounds, float radius, Color4b color, float strokeWidth = 0f)
    {
        RequireFrame();
        Ensure.NonNegative(radius);
        Ensure.NonNegative(strokeWidth);
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        SelectBatch(null, null);
        Span<Vector2f> points = stackalloc Vector2f[36];
        var count = VertexGenerator2D.WriteRoundedRectangle(points,
            new(bounds.Left, bounds.Top), new(bounds.Right, bounds.Bottom), radius);
        if (strokeWidth > 0)
        {
            StrokePolygon(points[..count], Matrix3x2.Identity, color, strokeWidth);
        }
        else
        {
            var center = Vertex(new Vector2f(bounds.MidX, bounds.MidY), color);
            for (var i = 0; i < count; i++)
            {
                Triangle(center, Vertex(points[i], color), Vertex(points[(i + 1) % count], color));
            }
        }
    }

    public void DrawScreenLabel(string text, Vector2f topLeft)
    {
        Ensure.NotNullOrWhiteSpace(text);
        DrawScreenRoundedRectangle(new(topLeft.X, topLeft.Y, topLeft.X + _font.Measure(text) + 28f, topLeft.Y + _font.LineHeight + 18f),
            9f, DebugTheme.LabelBackground);
        DrawScreenText(text, topLeft + new Vector2f(14, 9 + _font.Ascent), DebugTheme.LabelText);
    }

    /// <summary>Measures the widest line in device pixels at the requested atlas scale.</summary>
    public float MeasureScreenText(string text, float scale = 1f)
    {
        Ensure.NotNull(text);
        Ensure.Positive(scale);
        return _font.Measure(text) * scale;
    }

    public void DrawScreenText(string text, Vector2f baseline, Color4b color) => DrawScreenText(text, baseline, color, 1f);

    /// <summary>
    /// Word-wraps text to a device-pixel width using measured glyph advances. Explicit line breaks are preserved;
    /// long words are split without dropping characters. Excess lines end in an ellipsis that fits the width.
    /// A glyph wider than the width occupies a line by itself.
    /// </summary>
    public string WrapScreenText(string text, float width, float scale = 1f, int maxLines = int.MaxValue)
    {
        Ensure.NotNull(text);
        Ensure.Positive(width);
        Ensure.Positive(scale);
        Ensure.Positive(maxLines);
        return ScreenTextWrapping2D.Wrap(text, width / scale, maxLines, _font.Advance);
    }

    /// <summary>Draws wrapped text from the first line's baseline, with the font's scaled line spacing.</summary>
    public void DrawScreenTextWrapped(string text, Vector2f baseline, float width, Color4b color,
        float scale = 1f, int maxLines = int.MaxValue)
    {
        RequireFrame();
        var wrapped = WrapScreenText(text, width, scale, maxLines);
        if (!string.IsNullOrWhiteSpace(wrapped)) DrawScreenText(wrapped, baseline, color, scale);
    }

    /// <summary>Draws text at a device-space baseline, scaling the existing font atlas without changing the camera.</summary>
    public void DrawScreenText(string text, Vector2f baseline, Color4b color, float scale)
    {
        RequireFrame();
        Ensure.NotNullOrWhiteSpace(text);
        Ensure.Positive(scale);
        SelectTexture(_font.Texture, new(TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureFilter.Linear));
        var cursor = baseline - new Vector2f(4, _font.Ascent + 4) * scale;
        foreach (var character in text)
        {
            if (character == '\n')
            {
                cursor = new(baseline.X - 4 * scale, cursor.Y + _font.LineHeight * scale);
                continue;
            }
            var glyph = _font.GetGlyph(character);
            TexturedQuad(new(cursor.X, cursor.Y, cursor.X + glyph.Bounds.Width * scale, cursor.Y + glyph.Bounds.Height * scale),
                glyph.Bounds, _font.Texture.Width, _font.Texture.Height, color);
            cursor = cursor with { X = cursor.X + glyph.Advance * scale };
        }
    }

    private void TexturedQuad(ScreenRectangle2D bounds, ScreenRectangle2D source, int width, int height, Color4b color)
    {
        var a = Vertex(new(bounds.Left, bounds.Top), color, new(source.Left / width, source.Top / height));
        var b = Vertex(new(bounds.Right, bounds.Top), color, new(source.Right / width, source.Top / height));
        var c = Vertex(new(bounds.Right, bounds.Bottom), color, new(source.Right / width, source.Bottom / height));
        var d = Vertex(new(bounds.Left, bounds.Bottom), color, new(source.Left / width, source.Bottom / height));
        Triangle(a, b, c);
        Triangle(a, c, d);
    }

    private void StrokePolygon(ReadOnlySpan<Vector2f> points, Matrix3x2 matrix, Color4b color, float width)
    {
        foreach (var segment in MeshTopology.Segments(points))
        {
            StrokeSegment(segment, matrix, color, width);
        }
    }

    private void StrokeSegment(Segment<Vector2f, float> segment, Matrix3x2 matrix, Color4b color, float width)
    {
        var (start, end) = segment.TransformedBy(matrix);
        Line(start, end, color, width);
    }

    private void Line(Vector2f start, Vector2f end, Color4b color, float width,
        LineCap2D startCap = LineCap2D.Butt, LineCap2D endCap = LineCap2D.Butt)
    {
        Span<Vector2f> vertices = stackalloc Vector2f[StrokeTessellation2D.MaximumSegmentVertices];
        var count = StrokeTessellation2D.WriteSegment(vertices, start, end, width, startCap, endCap);
        foreach (var triangle in MeshTopology.TriangleList(vertices[..count]))
        {
            Triangle(Vertex(triangle.A, color), Vertex(triangle.B, color), Vertex(triangle.C, color));
        }
    }

    private bool IsCulled(Rect2f worldBounds) => worldBounds.IsFinite && !worldBounds.Intersects(View.VisibleWorldBounds);
    private Rect2f GetVisibleLocalBounds(Matrix3x2 matrix)
    {
        if (!Matrix3x2.Invert(matrix, out var inverse))
        {
            Ensure.Throw("Cannot render a shape with a singular transform.");
        }

        return View.TargetBounds.TransformedBy(inverse);
    }
    private void RequireFrame()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Ensure.ThrowIf(!_frameActive, "BeginFrame must be called before drawing.");
    }

    private void ReleaseTexture(Texture2D texture)
    {
        if (!_textures.Remove(texture, out var resident))
        {
            return;
        }

        if (_batchTexture == resident.Texture)
        {
            Flush();
            _batchTexture = null;
        }
        texture.Disposed -= ReleaseTexture;
        _textureBytes -= resident.Bytes;
        _recentTextures.Remove(resident.Node);
        resident.Texture.Dispose();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        DisposeCharacters();
        _meshes.Dispose();
        _vertexCount = 0;
        _batchTexture = null;
        while (_recentTextures.First is { } node)
        {
            ReleaseTexture(node.Value);
        }

        foreach (var sampler in _samplers.Values)
        {
            sampler.Dispose();
        }

        _font.Dispose();
        _effect.Dispose();
        _disposed = true;
    }

    private readonly record struct SamplerKey(TextureAddressMode X, TextureAddressMode Y, TextureFilter Filter);
    private sealed record Residency(GpuTexture Texture, LinkedListNode<Texture2D> Node, long Bytes);
}
