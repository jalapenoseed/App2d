namespace App2d.Core.Rendering;

/// <summary>Plain material presets for filled, edged, and stroked artwork.</summary>
public static class Paints
{
    /// <summary>The near-black outline ink shared across characters and props.</summary>
    public const string Ink = "#222b32";

    /// <summary>A plain fill, edged in ink unless told otherwise; a stroke width makes it a line.</summary>
    public static RenderMaterial2D Paint(string fill, float edge = 0, string edgeColor = Ink, float? stroke = null) =>
        new() { Fill = fill, StrokeWidth = stroke, Outline = edge > 0 ? new(edgeColor, edge) : null };
}
