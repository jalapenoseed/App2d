using App2d.Animation;
using App2d.Cast.Skeletons;
using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Input;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Characters;
using App2d.Simulation.Player;
using App2d.Views.Hero;
using App2d.Views.Hud;
using Microsoft.Xna.Framework.Graphics;
using System.Runtime.InteropServices;
using Matrix = Microsoft.Xna.Framework.Matrix;

namespace App2d.Tests.Rendering;

[Collection("Graphics")]
public sealed class CharacterActorRenderingTests
{
    private static readonly Matrix Projection = LayeredMeshRenderer.Projection(128, 128, new(64), 1);

    [Fact]
    public void EquippingATallHatKeepsThePaperDollTheSameSize()
    {
        const int width = 268, height = 400;
        using var graphics = new GraphicsTestContext();
        using var target = RenderCapture2D.CreateTarget(graphics.Device, width, height);
        var wardrobe = new Wardrobe(new(Roster.Hero));
        var equipment = new EquipmentScreen(wardrobe);
        Color4b[] Capture()
        {
            equipment.RenderPreview(graphics.Device, target);
            var pixels = new Color4b[width * height];
            target.GetData(pixels);
            return pixels;
        }

        try
        {
            var helmet = Capture();
            var hatCell = Assert.Single(Enumerable.Range(0, wardrobe.Inventory.Count), i => wardrobe.Inventory[i]?.Id == "wizard-hat");
            Assert.True(wardrobe.Equip(hatCell));
            var hat = Capture();

            var helmetTop = Array.FindIndex(helmet, pixel => pixel.A > 0) / width;
            var hatTop = Array.FindIndex(hat, pixel => pixel.A > 0) / width;
            Assert.InRange(hatTop, 1, helmetTop - 1);
            var lowerBody = width * (height / 2);
            Assert.Equal(helmet[lowerBody..], hat[lowerBody..]);
        }
        finally
        {
            equipment.ReleaseDevice(null);
        }
    }

    [Fact]
    public void ControllerEquippedWizardClothingRendersInIdleAndMotion()
    {
        var wardrobe = new Wardrobe(new(Roster.Hero));
        var equipment = new EquipmentScreen(wardrobe);
        var now = 0d;
        void Pad(GamepadButton2D button)
        {
            equipment.UpdateGamepad(new(default, button, button, default), now += .02);
            equipment.UpdateGamepad(default, now += .02);
        }

        equipment.Toggle(usingGamepad: true);
        foreach (var (id, slot) in new[] { ("wizard-hat", WardrobeSlot.Head), ("wizard-robe", WardrobeSlot.Robe), ("cape", WardrobeSlot.Cape) })
        {
            var cell = Assert.Single(Enumerable.Range(0, wardrobe.Inventory.Count), index => wardrobe.Inventory[index]?.Id == id);
            for (var row = 0; row < cell / Wardrobe.Columns; row++) Pad(GamepadButton2D.DPadDown);
            for (var column = 0; column < cell % Wardrobe.Columns; column++) Pad(GamepadButton2D.DPadRight);
            Pad(GamepadButton2D.X);
            Assert.Equal(id, wardrobe.Equipped(slot)?.Id);
            equipment.Toggle(usingGamepad: true);
            equipment.Toggle(usingGamepad: true);
        }

        const int width = 990, height = 426;
        using var graphics = new GraphicsTestContext();
        using var target = RenderCapture2D.CreateTarget(graphics.Device, width, height);
        using var renderer = new PointCharacterRenderer(graphics.Device);
        var scene = new LayeredMesh();
        var drawn = new List<Attachment>();
        var moves = wardrobe.Moves;
        void Draw(string role, float phase, float x, Vector2f airflow)
        {
            var clip = moves[role];
            var time = clip.Duration * phase;
            var pose = CharacterPose.Sample(moves.Skeleton, clip, time).SetAttachmentState(PersonFace.Slot, PersonFace.Default);
            wardrobe.Dress(drawn, pose, clip, time, WeaponId.None, airflow);
            scene.Clear();
            AttachmentPainter.Paint(scene, pose.Posed, CollectionsMarshal.AsSpan(drawn), time);
            renderer.DrawActor(scene, LayeredMeshRenderer.Projection(width, height, new(x, 367), 135), Matrix.Identity);
        }

        var background = new Color4b(27, 37, 54);
        using (graphics.Device.UseRenderTarget(target, background))
        {
            Draw(HeroMoves.Idle, .4f, 156, default);
            wardrobe.Unequip(WardrobeSlot.RightWeapon);
            Draw(HeroMoves.Run, .23f, 495, new(.52f, 0));
            Draw(HeroMoves.Dash, .35f, 820, new(.97f, 0));
        }

        var pixels = new Color4b[width * height];
        target.GetData(pixels);
        for (var panel = 0; panel < 3; panel++)
        {
            var start = panel * (width / 3);
            var colors = Enumerable.Range(0, height).SelectMany(y => pixels.Skip(y * width + start).Take(width / 3)).ToArray();
            Assert.Contains(colors, color => color.R > color.G + 45 && color.R > color.B + 15); // Cape
            Assert.Contains(colors, color => color.G > color.R + 28 && color.B > color.R + 25); // Robe
            Assert.Contains(colors, color => color.B > color.G + 27 && color.R > color.G + 14); // Hat
        }
        if (Environment.GetEnvironmentVariable("APP2D_SMOKE_DIR") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            target.SavePng(Path.Combine(directory, "wizard-outfit.png"));
        }

        Pad(GamepadButton2D.DPadLeft);
        for (var row = 0; row < 4; row++) Pad(GamepadButton2D.DPadDown);
        Pad(GamepadButton2D.X);
        Assert.Null(wardrobe.Equipped(WardrobeSlot.Cape));
        Assert.Contains(wardrobe.Inventory, item => item?.Id == "cape");
    }

    /// <summary>A puppet: a triangle centred on x at depth z. Smaller z is nearer the camera.</summary>
    private static LayeredMesh Puppet(float x, float z, Color4b color)
    {
        var drawing = new LayeredMesh();
        drawing.Triangle(new(x - 12, -12, z), new(x + 12, -12, z), new(x, 12, z), color);
        return drawing;
    }

    [Fact]
    public void DrawActorLayersEachActorAgainstItselfOnly()
    {
        using var graphics = new GraphicsTestContext();
        using var target = RenderCapture2D.CreateTarget(graphics.Device, 128, 128, DepthFormat.Depth24, 0);
        using var renderer = new PointCharacterRenderer(graphics.Device);
        using (graphics.Device.UseRenderTarget(target, Color4b.White))
        {
            // Left: a farther puppet drawn into the same layer stays hidden behind the near one.
            renderer.DrawActor(Puppet(-32, 0, Color4b.Red), Projection, Matrix.Identity);
            renderer.Draw(Puppet(-32, 10, Color4b.Blue), Projection, Matrix.Identity);
            // Right: each actor starts its own layer, so the farther one drawn later shows.
            renderer.DrawActor(Puppet(32, 0, Color4b.Red), Projection, Matrix.Identity);
            renderer.DrawActor(Puppet(32, 10, Color4b.Blue), Projection, Matrix.Identity);
        }

        var pixels = new Color4b[128 * 128];
        target.GetData(pixels);
        Assert.Equal(Color4b.Red, pixels[64 * 128 + 32]);
        Assert.Equal(Color4b.Blue, pixels[64 * 128 + 96]);
    }

    [Fact]
    public void DrawActorDrawsTheSwooshIntoThePuppetsLayerBehindIt()
    {
        using var graphics = new GraphicsTestContext();
        using var target = RenderCapture2D.CreateTarget(graphics.Device, 128, 128, DepthFormat.Depth24, 0);
        using var renderer = new PointCharacterRenderer(graphics.Device);
        var puppet = new LayeredMesh();
        puppet.Triangle(new(-44, -12, 0), new(-20, -12, 0), new(-32, 12, 0), Color4b.Red);
        puppet.Triangle(new(20, -12, 10), new(44, -12, 10), new(32, 12, 10), Color4b.Blue);
        var swoosh = new LayeredMesh(3);
        swoosh.Triangle(new(-60, -20, 5), new(60, -20, 5), new(0, 40, 5), Color4b.Lime);
        using (graphics.Device.UseRenderTarget(target, Color4b.White))
        {
            renderer.DrawActor(puppet, Projection, Matrix.Identity, swoosh);
            renderer.DrawActor(Puppet(0, 0, Color4b.Red), Projection, Matrix.Identity, new LayeredMesh(3));
        }

        var pixels = new Color4b[128 * 128];
        target.GetData(pixels);
        Assert.Equal(Color4b.Red, pixels[64 * 128 + 32]);
        Assert.Equal(Color4b.Lime, pixels[64 * 128 + 96]);
        Assert.Equal(Color4b.Red, pixels[64 * 128 + 64]);
    }

    [Fact]
    public void ClearDepthStartsANewLayerForPlainMeshes()
    {
        using var graphics = new GraphicsTestContext();
        using var target = RenderCapture2D.CreateTarget(graphics.Device, 128, 128, DepthFormat.Depth24, 0);
        using var renderer = new PointCharacterRenderer(graphics.Device);
        var near = new LayeredMesh(3);
        near.Triangle(new(-12, -12, 0), new(12, -12, 0), new(0, 12, 0), Color4b.Red);
        var far = new LayeredMesh(3);
        far.Triangle(new(-12, -12, 10), new(12, -12, 10), new(0, 12, 10), Color4b.Blue);
        using (graphics.Device.UseRenderTarget(target, Color4b.White))
        {
            renderer.Draw(near, Projection, Matrix.Identity);
            renderer.ClearDepth();
            renderer.Draw(far, Projection, Matrix.Identity);
        }

        var pixels = new Color4b[128 * 128];
        target.GetData(pixels);
        Assert.Equal(Color4b.Blue, pixels[64 * 128 + 64]);
    }
}
