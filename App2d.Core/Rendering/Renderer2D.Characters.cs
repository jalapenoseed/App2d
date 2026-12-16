using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Characters;
using App2d.Core.Validation;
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

        var localToDevice = View.LocalToDevice(character.LocalToWorld.ToMatrix());
        Flush();
        _characterRenderer ??= new(_device);
        (_characterMesh ??= new()).Clear();
        _characterMesh.PixelsPerUnit = MathF.Sqrt(MathF.Abs(localToDevice.GetDeterminant()));
        AttachmentPainter.Paint(_characterMesh, pose.Posed, CollectionsMarshal.AsSpan(character.Drawn), _effectTime);
        _characterMesh.ApplyVertexEffects(character.VertexEffects, _effectTime);

        LayeredMesh? underlay = null;
        if (HasVisibleUnderlays(character))
        {
            (_swooshMesh ??= new(4096)).Clear();
            character.Swoosh?.Build(_swooshMesh);
            foreach (var item in character.Underlays)
            {
                if (item.IsVisible) item.Build(_swooshMesh);
            }
            underlay = _swooshMesh;
        }

        var world = LayeredMeshRenderer.ToXnaMatrix(localToDevice);
        var projection = LayeredMeshRenderer.DeviceProjection(_device.Viewport.Width, _device.Viewport.Height);
        _characterRenderer.DrawActor(_characterMesh, projection, world, underlay);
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

        var localToDevice = View.LocalToDevice(visual.LocalToWorld.ToMatrix());
        Flush();
        _characterRenderer ??= new(_device);
        (_characterMesh ??= new()).Clear();
        _characterMesh.PixelsPerUnit = MathF.Sqrt(MathF.Abs(localToDevice.GetDeterminant()));
        var frame = visual.Rotation3D == Quaternion.Identity
            ? Frame3D.Identity
            : Frame3D.FromQuaternion(visual.Rotation3D);
        visual.Graphic.Paint(_characterMesh, frame, 0, new RenderContext(_effectTime, visual.State));
        _characterMesh.ApplyVertexEffects(visual.VertexEffects, _effectTime);

        var world = LayeredMeshRenderer.ToXnaMatrix(localToDevice);
        var projection = LayeredMeshRenderer.DeviceProjection(_device.Viewport.Width, _device.Viewport.Height);
        _characterRenderer.DrawActor(_characterMesh, projection, world);
    }

    /// <summary>Draws a <see cref="RenderGraphic"/> directly at a 2D similarity transform in world coordinates.</summary>
    public void Draw(RenderGraphic graphic, Similarity2D localToWorld, string? state = null)
    {
        RequireFrame();
        Ensure.NotNull(graphic);
        localToWorld.Validate();
        if (graphic.IsEmpty) return;

        var localToDevice = View.LocalToDevice(localToWorld.ToMatrix());
        Flush();
        _characterRenderer ??= new(_device);
        (_characterMesh ??= new()).Clear();
        _characterMesh.PixelsPerUnit = MathF.Sqrt(MathF.Abs(localToDevice.GetDeterminant()));
        graphic.Paint(_characterMesh, Frame3D.Identity, 0, new RenderContext(_effectTime, state));

        var world = LayeredMeshRenderer.ToXnaMatrix(localToDevice);
        var projection = LayeredMeshRenderer.DeviceProjection(_device.Viewport.Width, _device.Viewport.Height);
        _characterRenderer.DrawActor(_characterMesh, projection, world);
    }

    private static bool HasVisibleUnderlays(CharacterVisual2D character)
    {
        if (character.Swoosh is { IsVisible: true }) return true;
        foreach (var item in character.Underlays)
        {
            if (item.IsVisible) return true;
        }
        return false;
    }

    private void DisposeCharacters()
    {
        _characterRenderer?.Dispose();
    }
}
