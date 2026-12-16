using App2d.Core;
using App2d.Core.Audio;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Characters;
using App2d.Core.Rendering.Textures;
using App2d.Simulation;
using App2d.Simulation.Player;
using App2d.Tests.Game.Simulation;
using App2d.Views.Audio;
using App2d.Views.Combat;
using App2d.Views.Hero;

namespace App2d.Tests.Game.Views;

public sealed class WeaponPresentationTests
{
    [Fact]
    public void AttachingAndSuspendingAViewManagesChargeVoiceFromState()
    {
        var sounds = new RecordingSink();
        using var view = new BowView(sounds);
        var charging = new BowState(true, 0.5f, new Vector2f(40f, 5f));
        view.ApplyState(charging, []);
        var voice = Assert.Single(sounds.Voices);
        Assert.True(voice.IsPlaying);
        Assert.Equal(charging.LaunchPoint, voice.Position);
        view.ApplyState(charging with
        {
            LaunchPoint = new Vector2f(80f, 5f)
        }, []);
        Assert.Single(sounds.Voices);
        Assert.Equal(new Vector2f(80f, 5f), voice.Position);
        view.Suspend();
        Assert.False(voice.IsPlaying);
        view.ApplyState(BowState.Empty, []);
        Assert.Single(sounds.Voices);
    }

    [Fact]
    public void WhatIsShotThrownAndLandedIsHeardOnceEach()
    {
        var sounds = new RecordingSink();
        using var view = new BowView(sounds);
        view.ApplyState(BowState.Empty, [new ArrowShot(Vector2f.Zero), new WeaponThrown(new(5, 0)),
            new ShotLanded(new(40, 0), Pointed: true), new ShotLanded(new(60, 0), Pointed: false)]);
        Assert.Equal([(SoundEffect.BowRelease, Vector2f.Zero), (SoundEffect.SwordSwing, new(5, 0)),
            (SoundEffect.ArrowImpact, new(40, 0)), (SoundEffect.HammerImpact, new(60, 0))], sounds.Played);
        view.ApplyState(BowState.Empty, []);
        Assert.Equal(4, sounds.Played.Count);
    }

    [Theory]
    [InlineData("rock-bag")]
    [InlineData("throwing-spears")]
    public void WhatIsThrownFliesAsThePartThatWasInTheHand(string weaponKey)
    {
        WeaponId weapon = weaponKey;
        using var textures = new TextureCache2D(TestAssetPath.Root);
        var scene = new Scene2D();
        using var world = new World(new(TestLevels.Body(), TestLevels.Map(), []));
        var views = new ShotViews(scene, textures);
        var arsenal = world.Arsenal;
        arsenal.EquipWeapons(new(weapon, WeaponId.None));
        arsenal.UseWeapon(WeaponHand.Left, 1);
        arsenal.UpdateAfterPhysics(arsenal.CaptureActionState().DurationSeconds, 1);
        var shot = Assert.Single(arsenal.Shots);
        views.Update(arsenal.Shots, true);

        var part = WeaponCatalog.Get(weapon).Part!;
        var visual = Assert.IsType<GraphicVisual2D>(Assert.Single(scene));
        Assert.True(visual.IsVisible);
        Assert.Same(part.Visual, visual.Graphic);
        // Its middle is where the shot is, and a pointed one is turned the way it flies.
        var placed = visual.LocalToWorld;
        Assert.InRange((placed.TransformPoint(part.Bounds().Center) - shot.Position).Length(), 0, .01f);
        var along = shot.Pointed ? Vector2f.Normalize(shot.Velocity) : Vector2f.UnitX;
        Assert.InRange((Vector2f.Normalize(placed.TransformDirection(Vector2f.UnitX)) - along).Length(), 0, .001f);

        views.Update(arsenal.Shots, false);
        Assert.False(visual.IsVisible);
        views.Dispose();
        Assert.Empty(scene);
    }

    private sealed class RecordingSink : ISoundEffectSink2D<SoundEffect>
    {
        public List<Voice> Voices { get; } = [];
        public List<(SoundEffect Effect, Vector2f Position)> Played { get; } = [];
        public void Play(SoundEffect effect) => Played.Add((effect, Vector2f.Zero));
        public void PlayAt(SoundEffect effect, Vector2f position) => Played.Add((effect, position));
        public SoundEffectVoice2D BeginAt(SoundEffect effect, Vector2f position, float initialVolumeScale = 1f)
        {
            var voice = new Voice();
            voice.SetPosition(position);
            Voices.Add(voice);
            return new SoundEffectVoice2D(voice);
        }
    }

    private sealed class Voice : ISoundEffectVoice2D
    {
        public bool IsPlaying { get; private set; } = true;
        public Vector2f Position { get; private set; }
        public void SetPosition(Vector2f position) => Position = position;
        public void SetVolumeScale(float volume, float seconds)
        {
        }
        public void Stop(float seconds) => IsPlaying = false;
    }
}
