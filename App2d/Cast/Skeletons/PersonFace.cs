using App2d.Core.Animation;
using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using System.Collections.Frozen;

namespace App2d.Cast.Skeletons;

/// <summary>
/// Procedural 2D face graphic for <see cref="PersonSkeleton"/>: eyes, brows, and Bezier mouth expressions with automatic blinking.
/// All rendering happens inside <see cref="RenderGraphic"/> with zero per-frame allocations and zero attachment-animation tracks.
/// </summary>
public static class PersonFace
{
    public const string Slot = "face";
    public const string Default = "relaxed";
    public const float WinceSeconds = .38f;
    private const float BaseLayer = -.122f;
    private const float BlinkPeriod = 3.7f, BlinkStart = 3.54f, BlinkPeak = 3.62f;

    private static readonly Vector2f Origin = new(.065f, 0);
    private static readonly Vector2f LeftEyePos = new(-.0498f, .0696f);
    private static readonly Vector2f RightEyePos = new(.1798f, .0696f);
    private static readonly Color4b Ink = ColorExtensions.FromHexRgb(Paints.Ink);
    private static readonly Color4b White = Color4b.White;
    private static readonly RenderMaterial2D LidStroke = new() { Fill = Paints.Ink, StrokeWidth = .027f };
    private static readonly RenderMaterial2D BrowStroke = new() { Fill = Paints.Ink, StrokeWidth = .0324f };
    private static readonly RenderMaterial2D MouthStroke = new() { Fill = Paints.Ink, StrokeWidth = .0311f };
    private static readonly Rect2f FaceBounds = Rect2f.Create(new(-.14f, -.22f), new(.27f, .24f));

    private enum EyeKind { Pupil, Wide, Lid, Cross }

    private readonly record struct Expression(
        EyeKind Eye,
        Vector2f LeftEye,
        Vector2f RightEye,
        bool Blinks,
        float LidArch = 0,
        Vector2f EyeShift = default,
        float RightEyeYOffset = 0,
        (float OuterY, float InnerY)? LeftBrow = null,
        (float InnerY, float OuterY)? RightBrow = null,
        float MouthHalfWidth = .112f,
        float MouthCurve = 0,
        float MouthOpenX = 0,
        float MouthOpenY = 0,
        float MouthTilt = 0)
    {
        public static Expression Standard(
            float eyeY = .031f,
            bool blinks = false,
            float mouthCurve = 0,
            float mouthHalfWidth = .112f,
            float mouthTilt = 0,
            (float OuterY, float InnerY)? leftBrow = null,
            (float InnerY, float OuterY)? rightBrow = null,
            Vector2f eyeShift = default) =>
            new(EyeKind.Pupil, new(.0252f, eyeY), new(.0252f, eyeY), blinks, EyeShift: eyeShift,
                LeftBrow: leftBrow, RightBrow: rightBrow, MouthHalfWidth: mouthHalfWidth,
                MouthCurve: mouthCurve, MouthTilt: mouthTilt);
    }

    private static readonly FrozenDictionary<string, Expression> Expressions = new Dictionary<string, Expression>(StringComparer.Ordinal)
    {
        ["relaxed"] = Expression.Standard(eyeY: .0302f, blinks: true, mouthCurve: 0),
        ["happy"] = Expression.Standard(eyeY: .0377f, mouthCurve: -.0716f),
        ["focused"] = Expression.Standard(eyeY: .0302f, blinks: true, mouthCurve: .0275f, eyeShift: new(.0056f, 0)),
        ["determined"] = Expression.Standard(eyeY: .0113f, mouthCurve: .0275f, mouthHalfWidth: .0952f),
        ["angry"] = Expression.Standard(eyeY: .0264f, mouthCurve: .0992f, leftBrow: (.2059f, .1305f), rightBrow: (.1305f, .2059f)),
        ["grumpy"] = Expression.Standard(eyeY: .0264f, mouthCurve: .0992f, leftBrow: (.2059f, .1305f), rightBrow: (.1305f, .2059f)),
        ["worried"] = Expression.Standard(eyeY: .0302f, blinks: true, mouthCurve: .0992f, mouthHalfWidth: .084f, leftBrow: (.1488f, .2016f), rightBrow: (.2016f, .1488f)),
        ["strained"] = Expression.Standard(eyeY: .0132f, mouthCurve: .0661f, mouthHalfWidth: .1232f),
        ["tired"] = Expression.Standard(eyeY: .0113f, mouthCurve: .0716f, mouthHalfWidth: .0784f),
        ["smug"] = new(EyeKind.Pupil, new(.0252f, .0149f), new(.0252f, .0228f), false, EyeShift: new(.007f, .0101f), RightEyeYOffset: -.0202f, MouthHalfWidth: .112f, MouthCurve: -.0606f, MouthTilt: .0142f),
        ["confused"] = new(EyeKind.Pupil, new(.0252f, .0245f), new(.0252f, .0358f), false, EyeShift: new(-.007f, .0145f), RightEyeYOffset: -.029f, LeftBrow: (.1943f, .1943f), RightBrow: (.1421f, .1421f), MouthHalfWidth: .0672f, MouthCurve: .0496f, MouthTilt: .0203f),
        ["surprised"] = new(EyeKind.Wide, new(.0493f, .0822f), new(.0493f, .0822f), false, MouthOpenX: .0616f, MouthOpenY: .0597f),
        ["panic"] = new(EyeKind.Wide, new(.0493f, .1005f), new(.0493f, .1005f), false, LeftBrow: (.1828f, .2092f), RightBrow: (.2092f, .1828f), MouthOpenX: .1232f, MouthOpenY: .0899f),
        ["hurt"] = new(EyeKind.Lid, default, default, false, LidArch: 0, RightEyeYOffset: -.0116f, MouthOpenX: .1232f, MouthOpenY: .0333f),
        ["delighted"] = new(EyeKind.Lid, default, default, false, LidArch: .0783f, MouthOpenX: .1344f, MouthOpenY: .0748f),
        ["blink"] = new(EyeKind.Lid, default, default, false, LidArch: 0, MouthHalfWidth: .112f, MouthCurve: 0),
        ["knocked-out"] = new(EyeKind.Cross, default, default, false, MouthOpenX: .0728f, MouthOpenY: .0371f),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static AttachmentStateTrack State(Track<string> state) => new(Slot, state);

    public static bool HasExpression(string state) => state.Length == 0 || Expressions.ContainsKey(state);

    public static RenderGraphic Graphic(float size = 1, string defaultExpression = Default)
    {
        var fallback = Expressions.TryGetValue(defaultExpression, out var found) ? found : Expressions[Default];
        var graphic = RenderGraphic.Dynamic(
            FaceBounds,
            (LayeredMesh mesh, Frame3D placement, float layer, in RenderContext context) =>
            {
                var expr = context.State is { Length: > 0 } key && Expressions.TryGetValue(key, out var chosen)
                    ? chosen
                    : fallback;
                PaintFace(mesh, placement, layer + BaseLayer, in expr, context.Time);
            },
            hasState: HasExpression,
            name: Slot);
        return size == 1 ? graphic : graphic.Transformed(Similarity2D.FromScale(size, Origin));
    }

    public static Worn Wear(MountId mount, float size = 1, string state = Default) =>
        new(Slot, mount, Attachment.Graphic(Slot, mount, Graphic(size, state), stateSlot: Slot), Behind: []);

    private static float BlinkScale(float seconds)
    {
        if (seconds <= 0) return 1f;
        var phase = seconds % BlinkPeriod;
        if (phase < 0) phase += BlinkPeriod;
        if (phase <= BlinkStart) return 1f;
        return phase <= BlinkPeak
            ? 1f - (phase - BlinkStart) / (BlinkPeak - BlinkStart)
            : (phase - BlinkPeak) / (BlinkPeriod - BlinkPeak);
    }

    private static void PaintFace(LayeredMesh mesh, Frame3D placement, float layer, in Expression expr, float time)
    {
        var leftCenter = LeftEyePos + expr.EyeShift;
        var rightCenter = RightEyePos + new Vector2f(expr.EyeShift.X, expr.EyeShift.Y + expr.RightEyeYOffset);
        var blink = expr.Blinks ? BlinkScale(time) : 1f;

        switch (expr.Eye)
        {
            case EyeKind.Pupil:
                if (blink > .06f)
                {
                    RenderGraphic.PaintEllipse(mesh, leftCenter, new(expr.LeftEye.X, expr.LeftEye.Y * blink), placement, Ink, layer);
                    RenderGraphic.PaintEllipse(mesh, rightCenter, new(expr.RightEye.X, expr.RightEye.Y * blink), placement, Ink, layer);
                }
                break;

            case EyeKind.Wide:
                PaintWideEye(mesh, leftCenter, expr.LeftEye, placement, layer);
                PaintWideEye(mesh, rightCenter, expr.RightEye, placement, layer);
                break;

            case EyeKind.Lid:
                PaintLid(mesh, leftCenter, expr.LidArch, placement, layer);
                PaintLid(mesh, rightCenter, expr.LidArch, placement, layer);
                break;

            case EyeKind.Cross:
                PaintCross(mesh, leftCenter, placement, layer);
                PaintCross(mesh, rightCenter, placement, layer);
                break;
        }

        if (expr.LeftBrow is { } lb)
        {
            ReadOnlySpan<Vector2f> brow = [new(-.103f, lb.OuterY), new(.0034f, lb.InnerY)];
            RenderGraphic.PaintStroke(mesh, brow, placement, BrowStroke, layer);
        }
        if (expr.RightBrow is { } rb)
        {
            ReadOnlySpan<Vector2f> brow = [new(.1266f, rb.InnerY), new(.233f, rb.OuterY)];
            RenderGraphic.PaintStroke(mesh, brow, placement, BrowStroke, layer);
        }

        if (expr.MouthOpenX > 0 && expr.MouthOpenY > 0)
        {
            RenderGraphic.PaintEllipse(mesh, new(.065f, -.1218f), new(expr.MouthOpenX, expr.MouthOpenY), placement, Ink, layer);
        }
        else
        {
            const float centerX = .065f, baseY = -.116f;
            Vector2f p0 = new(centerX - expr.MouthHalfWidth, baseY - expr.MouthTilt);
            Vector2f p1 = new(centerX, baseY + expr.MouthCurve);
            Vector2f p2 = new(centerX + expr.MouthHalfWidth, baseY + expr.MouthTilt);
            RenderGraphic.PaintQuadraticBezier(mesh, p0, p1, p2, placement, MouthStroke, layer);
        }
    }

    private static void PaintWideEye(LayeredMesh mesh, Vector2f center, Vector2f outer, Frame3D placement, float layer)
    {
        RenderGraphic.PaintEllipse(mesh, center, outer, placement, Ink, layer);
        RenderGraphic.PaintEllipse(mesh, center, outer * new Vector2f(.77f, .84f), placement, White, layer - .002f);
        var dot = MathF.Min(outer.X, outer.Y) * .28f;
        RenderGraphic.PaintEllipse(mesh, center, new(dot, dot), placement, Ink, layer - .004f);
    }

    private static void PaintLid(LayeredMesh mesh, Vector2f center, float arch, Frame3D placement, float layer) =>
        RenderGraphic.PaintQuadraticBezier(
            mesh,
            center + new Vector2f(-.0448f, 0),
            center + new Vector2f(0, arch),
            center + new Vector2f(.0448f, 0),
            placement,
            LidStroke,
            layer);

    private static void PaintCross(LayeredMesh mesh, Vector2f center, Frame3D placement, float layer)
    {
        const float d = .034f;
        ReadOnlySpan<Vector2f> a = [center + new Vector2f(-d, -d), center + new Vector2f(d, d)];
        ReadOnlySpan<Vector2f> b = [center + new Vector2f(-d, d), center + new Vector2f(d, -d)];
        RenderGraphic.PaintStroke(mesh, a, placement, LidStroke, layer);
        RenderGraphic.PaintStroke(mesh, b, placement, LidStroke, layer);
    }
}
