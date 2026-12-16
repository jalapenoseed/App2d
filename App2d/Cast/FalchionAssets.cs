using App2d.Core.Characters.Attachments;
using App2d.Core.Collision;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Kinematics;
using App2d.Core.Rendering;

namespace App2d.Cast;

/// <summary>Falchion part in grip-local coordinates, shared by hands, equipment slots and the inventory icon.</summary>
internal static class FalchionAssets
{
    public const string Key = "weapons/falchion";
    private const string Grip = "falchion/grip";
    private const string Guard = "falchion/guard";
    private const string Blade = "falchion/blade";
    private static readonly Rectangle2D GripShape = Rectangle2D.Create(new(-.13f, -.03f), new(.1f, .03f));
    private static readonly SimplePolygon2D BladeShape = SimplePolygon2D.Create([
        new(.12f, -.04f), new(.61f, -.09f), new(.78f, -.06f), new(.85f, .09f), new(.67f, .04f), new(.14f, .04f)]);

    public static void Register(GameResources resources)
    {
        const string source = "App2d/Cast/FalchionAssets.cs";
        resources.Register(Grip, static () => Paints.Paint("#855535", .012f), source);
        resources.Register(Guard, static () => Paints.Paint("#dba356", .012f, stroke: .045f), source);
        resources.Register(Key, () => new CharacterPart(
            Key,
            RenderGraphic.Group(
                RenderGraphic.Extrude(GripShape, resources.Get<RenderMaterial2D>(Grip), .04f, name: Grip),
                RenderGraphic.Path([new(.08f, -.13f), new(.12f, .12f)], resources.Get<RenderMaterial2D>(Guard), name: Guard),
                RenderGraphic.Extrude(BladeShape, resources.Get<RenderMaterial2D>(Blade), .035f, name: Blade)))
        {
            Colliders = [PartCollider.Of(Blade, CollisionMask.Attack, BladeShape)],
            Guard = new(.10f, 0f),
            Tip = new(.85f, .09f)
        }, source);
    }

    public static Attachment Bind(MountId mount) =>
        GameResources.Shared.Get<CharacterPart>(Key).Bind(mount);
}
