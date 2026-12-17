using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Characters;
using App2d.Core.Validation;
using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;

namespace App2d.Rendering;

public sealed partial class Renderer2D
{
    private PointCharacterRenderer? _characterRenderer;
    private LayeredMesh? _swooshMesh;
    private LayeredMesh? _characterMesh;

    /// <summary>
    /// Draws a character in a depth layer of its own, over everything drawn so far. Its pieces are layered against each
    /// other by depth; where it comes among other things is the order of the calls, as for anything else.
    /// </summary>
    public void Draw(CharacterVisual2D character)
    {
        RequireFrame();
        Ensure.NotNull(character);
        if (!character.IsVisible || character.Pose is not { } pose || !character.MayDrawIn(View.VisibleWorldBounds))
        {
            return;
        }

        DrawLayeredMesh(character.LocalToWorld, character.VertexEffects, character.Swoosh,
            (Pose: pose, character.Drawn, Time: _effectTime),
            static (mesh, state) => AttachmentPainter.Paint(mesh, state.Pose.Posed, CollectionsMarshal.AsSpan(state.Drawn), state.Time));
    }

    /// <summary>Draws a standalone <see cref="GraphicVisual2D"/> (2D shapes, curves, extrusions, or 3D solids) in its own depth layer.</summary>
    public void Draw(GraphicVisual2D visual)
    {
        RequireFrame();
        Ensure.NotNull(visual);
        if (!visual.IsVisible || !visual.MayDrawIn(View.VisibleWorldBounds))
        {
            return;
        }

        DrawLayeredMesh(visual.LocalToWorld, visual.VertexEffects, null,
            (Visual: visual, Time: _effectTime),
            static (mesh, state) =>
            {
                var frame = state.Visual.Rotation3D == Quaternion.Identity
                    ? Frame3D.Identity
                    : Frame3D.FromQuaternion(state.Visual.Rotation3D);
                state.Visual.Graphic.Paint(mesh, frame, 0, new RenderContext(state.Time, state.Visual.State));
            });
    }

    private void DrawLayeredMesh<TState>(
        Similarity2D localToWorld,
        ImmutableArray<MeshVertexEffect2D> vertexEffects,
        BladeSwoosh? swoosh,
        TState state,
        Action<LayeredMesh, TState> paint)
    {
        var localToDevice = View.LocalToDevice(localToWorld.ToMatrix());
        Flush();
        _characterRenderer ??= new(_device);
        (_characterMesh ??= new()).Clear();
        _characterMesh.PixelsPerUnit = MathF.Sqrt(MathF.Abs(localToDevice.GetDeterminant()));
        paint(_characterMesh, state);
        _characterMesh.ApplyVertexEffects(vertexEffects, _effectTime);

        LayeredMesh? underlay = null;
        if (swoosh is { IsVisible: true })
        {
            (_swooshMesh ??= new(4096)).Clear();
            swoosh.Build(_swooshMesh);
            underlay = _swooshMesh;
        }

        var world = LayeredMeshRenderer.ToXnaMatrix(localToDevice);
        var projection = LayeredMeshRenderer.DeviceProjection(_device.Viewport.Width, _device.Viewport.Height);
        _characterRenderer.DrawActor(_characterMesh, projection, world, underlay);
    }

    private void DisposeCharacters()
    {
        _characterRenderer?.Dispose();
    }
}
