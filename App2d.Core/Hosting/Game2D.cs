using App2d.Core.Collision;
using App2d.Core.Assets;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Input;
using App2d.Core.Physics;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Textures;
using App2d.Core.Validation;
using App2d.Rendering;

namespace App2d.Core.Hosting;

public abstract class Game2D : IDisposable
{
    private float _smoothedFrameSeconds;

    protected Game2D() => DebugPanel.Section("Draw")
        .Toggle("Graphics", () => DrawGraphics, value => DrawGraphics = value, "Draw game graphics. World debug and UI remain visible when disabled.")
        .Toggle("Grid", () => DrawGrid, value => DrawGrid = value, "Overlay the world-space debug grid.")
        .Toggle("FPS", () => DrawFps, value => DrawFps = value, "Show a smoothed FPS and frame-time overlay.")
        .Toggle("Collision shapes", () => DrawCollisionShapes, value => DrawCollisionShapes = value, "Overlay every collider that is switched on: bodies, and the sensors where things hurt, guard and hit.");

    public Camera2D Camera { get; } = new();
    public ParallaxBackground2D Background { get; } = [];
    /// <summary>The physics world whose colliders the collision-shape debug overlay draws. A game sets it whenever it builds a new one.</summary>
    public PhysicsWorld2D? PhysicsWorld { get; protected set; }
    public Scene2D Scene { get; } = [];
    public TextureCache2D Textures { get; } = new(AssetPaths.Current.Runtime);
    /// <summary>Debug controls shown by the game's tool UI. Engine toggles register here; games add their own.</summary>
    public DebugPanel DebugPanel { get; } = new();
    /// <summary>Draw game graphics. World debug and UI stay visible when off.</summary>
    public bool DrawGraphics { get; set; } = true;
    public bool DrawGrid { get; set; }
    public bool DrawFps { get; set; }
    public bool DrawCollisionShapes { get; set; }
    public virtual string WindowTitle => "App2d";
    protected virtual Color4b BackgroundColor => DebugTheme.Background;
    public virtual IGameToolUi2D? ToolUi => null;

    public virtual void Initialize()
    {
    }
    public abstract void Update(FrameTime time, InputState input);
    public virtual void AdvancePresentation(FrameTime time)
    {
    }

    /// <summary>Called between BeginFrame and EndFrame. Game graphics, then world debug, then UI.</summary>
    public void RenderFrame(Renderer2D renderer, FrameTime time)
    {
        renderer.Clear(DrawGraphics ? BackgroundColor : DebugTheme.Background);
        if (DrawGraphics)
        {
            renderer.Draw(Background);
            Render(renderer);
        }

        RenderWorldDebug(renderer);
        RenderUI(renderer, time);
    }

    /// <summary>Game graphics only. The frame is already cleared; debug and UI draw afterward.</summary>
    public virtual void Render(Renderer2D renderer) => renderer.Draw(Scene);

    public virtual void Dispose()
    {
        Textures.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// The colours the collision overlay draws a collider in: one pair for what is solid, another for sensors. A game whose
    /// layers mean something can say more.
    /// </summary>
    protected virtual (Color4b Fill, Color4b Outline) DebugColors(Collider2D collider) =>
        Ensure.RequireNotNull(collider).IsSensor ? (DebugTheme.SensorFill, DebugTheme.SensorOutline) : (DebugTheme.ColliderFill, DebugTheme.ColliderOutline);

    /// <summary>World-space diagnostics over the game. Call base to include the grid and collision toggles.</summary>
    public virtual void RenderWorldDebug(Renderer2D renderer)
    {
        if (DrawGrid)
        {
            DrawDebugGrid(renderer);
        }

        if (DrawCollisionShapes && PhysicsWorld is { } physicsWorld)
        {
            // Straight from the collision system: every collider that is switched on, whoever made it and whatever for.
            var colliders = physicsWorld.CollisionSystem.Colliders;
            for (var index = 0; index < colliders.Count; index++)
            {
                var collider = colliders[index];
                if (collider.IsEnabled)
                {
                    var (fill, outline) = DebugColors(collider);
                    renderer.Draw(collider, RenderMaterial2D.FromColors(fill, outline, 2f));
                }
            }
        }
    }

    /// <summary>HUD, menus, and screen-space diagnostic labels. Call base to include the FPS display.</summary>
    public virtual void RenderUI(Renderer2D renderer, FrameTime time)
    {
        if (!DrawFps)
        {
            return;
        }

        if (time.DeltaSeconds > 0f)
        {
            _smoothedFrameSeconds = _smoothedFrameSeconds <= 0f
                ? time.DeltaSeconds
                : float.Lerp(_smoothedFrameSeconds, time.DeltaSeconds, 0.1f);
        }

        if (_smoothedFrameSeconds <= 0f)
        {
            return;
        }

        var text = $"{1f / _smoothedFrameSeconds:0.0} FPS   {_smoothedFrameSeconds * 1000f:0.0} ms";
        renderer.DrawScreenLabel(text, new Vector2f(Math.Max(24f, Camera.ViewportSize.X - 265f), 24f));
    }

    private static void DrawDebugGrid(Renderer2D renderer, float spacing = 50f, int majorLineEvery = 5)
    {
        var visible = renderer.View.VisibleWorldBounds;
        for (var x = (int)MathF.Floor(visible.Left / spacing); x <= (int)MathF.Ceiling(visible.Right / spacing); x++)
        {
            renderer.DrawWorldSegment(new(x * spacing, visible.Bottom), new(x * spacing, visible.Top),
                x == 0 ? DebugTheme.GridAxis : x % majorLineEvery == 0 ? DebugTheme.GridMajor : DebugTheme.GridMinor,
                x == 0 ? 2f : 1f);
        }

        for (var y = (int)MathF.Floor(visible.Bottom / spacing); y <= (int)MathF.Ceiling(visible.Top / spacing); y++)
        {
            renderer.DrawWorldSegment(new(visible.Left, y * spacing), new(visible.Right, y * spacing),
                y == 0 ? DebugTheme.GridAxis : y % majorLineEvery == 0 ? DebugTheme.GridMajor : DebugTheme.GridMinor,
                y == 0 ? 2f : 1f);
        }
    }
}
