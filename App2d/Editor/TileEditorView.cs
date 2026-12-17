using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Grids;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Objects;
using App2d.Core.Rendering;
using App2d.Rendering;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Views.Hud;

namespace App2d.Editor;

/// <summary>Draws the tile grid, cursor and editor status while editor mode is active.</summary>
internal static class TileEditorView
{
    public static void DrawWorldDebug(Renderer2D renderer, TileEditor editor)
    {
        if (!editor.IsActive)
        {
            return;
        }

        DrawGrid(renderer, editor.VisibleWorldBounds, editor.MapBounds, editor.GridGeometry);

        if (editor.Mode == EditorMode.Things)
        {
            DrawThings(renderer, editor);
            return;
        }

        var hasTile = editor.TryGetHoveredTile(out var tileX, out var tileY);
        if (hasTile)
        {
            var bounds = editor.GridGeometry.GetCellBounds(new Vector2i(tileX, tileY));
            renderer.Draw(Rectangle2D.Create(bounds.Min, bounds.Max),
                RenderMaterial2D.FromColors(outline: GameUiTheme.EditorSelection, outlineWidth: 2f));
        }
    }

    private static void DrawThings(Renderer2D renderer, TileEditor editor)
    {
        var selectedColor = GameUiTheme.EditorSelection;
        var disabledColor = GameUiTheme.EditorDisabled;

        foreach (var thing in editor.PositionThings)
        {
            var descriptor = ThingTypes.Require(thing.TypeKey);
            var markerPosition = new Vector2f(thing.X, thing.Y);
            var isSelected = editor.SelectedThingId == thing.ThingId;
            var color = isSelected ? selectedColor : thing.Enabled ? descriptor.EditorColor : disabledColor;
            if (descriptor.IsObject && editor.TryGetObjectAsset(thing.Asset, out var asset))
            {
                DrawObject(renderer, editor, asset, new(markerPosition, thing.Rotation), color, isSelected);
                continue;
            }

            var radius = editor.PixelsToWorldUnits(isSelected ? 11f : 8f);
            renderer.DrawWorldCircle(markerPosition, radius, color, isSelected ? 4f : 3f);
        }

        if (editor.TryGetPositionPlacementPreview(out var positionDefinition, out var positionPreview))
        {
            var descriptor = ThingTypes.Require(positionDefinition.TypeKey);
            if (descriptor.IsObject && editor.TryGetObjectAsset(positionDefinition.Asset, out var previewAsset))
            {
                DrawObject(renderer, editor, previewAsset, new(positionPreview), GameUiTheme.EditorPlacementPreview, isSelected: false);
            }
            else
            {
                renderer.DrawWorldCircle(positionPreview, editor.PixelsToWorldUnits(11f), descriptor.EditorColor, 3f);
            }
        }
    }

    /// <summary>An object's collider (or drawn shape) outline at its placement, and its path when it moves.</summary>
    private static void DrawObject(Renderer2D renderer, TileEditor editor, ObjectAsset2D asset, RigidTransform2D placement, Color4b color, bool isSelected)
    {
        var path = ObjectPathPreview.Sample(asset, placement.Translation, rotation: placement.Rotation);
        var initial = path.Length > 0 ? placement with { Translation = path[0] } : placement;
        renderer.Draw(asset.Outline(), RenderMaterial2D.FromColors(outline: color, outlineWidth: isSelected ? 3f : 2f), initial.Matrix);
        if (path.Length == 0)
        {
            return;
        }

        renderer.DrawWorldPolyline(path, color, isSelected ? 3f : 2f);
        if (isSelected)
        {
            var radius = editor.PixelsToWorldUnits(9f);
            renderer.DrawWorldCircle(path[0], radius, color, 3f);
            renderer.DrawWorldCircle(path[^1], radius, color, 3f);
        }
    }

    /// <summary>
    /// Draws grid lines over the tiles currently on screen, in world space so the grid
    /// tracks pan and zoom like the cursor outline. Bounded to the visible region rather
    /// than the whole map (a zoomed-out view could otherwise ask for hundreds of lines)
    /// and clamped to the map bounds so nothing is drawn outside the paintable area.
    /// </summary>
    private static void DrawGrid(Renderer2D renderer, Rect2f visible, Rect2f mapBounds, GridGeometry2D grid)
    {
        if (!visible.TryIntersect(mapBounds, out var clipped) ||
            !clipped.TryGetPositiveSize(out _))
        {
            return;
        }

        var cells = grid.GetCellRange(clipped);
        for (var x = cells.Minimum.X; x <= cells.Maximum.X; x++)
        {
            var worldX = grid.GetCellBounds(new Vector2i(x, 0)).Left;
            renderer.DrawWorldSegment(new(worldX, clipped.Bottom), new(worldX, clipped.Top), GameUiTheme.EditorGrid, 1f);
        }

        for (var y = cells.Minimum.Y; y <= cells.Maximum.Y; y++)
        {
            var worldY = grid.GetCellBounds(new Vector2i(0, y)).Bottom;
            renderer.DrawWorldSegment(new(clipped.Left, worldY), new(clipped.Right, worldY), GameUiTheme.EditorGrid, 1f);
        }
    }

}
