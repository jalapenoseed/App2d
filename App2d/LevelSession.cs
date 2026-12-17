using App2d.Core.Audio;
using App2d.Core.Input;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Textures;
using App2d.Rendering;
using App2d.Simulation.Combat;
using App2d.Simulation.Player;
using App2d.Views.Audio;
using App2d.Views.Combat;
using App2d.Views.Hero;
using App2d.Views.Hud;
using App2d.Views.Level;

namespace App2d;

/// <summary>
/// One level in play: its <see cref="World"/> and everything that draws it and plays its sounds. <see cref="Step"/> advances
/// the world a tick and shows what happened; <see cref="Advance"/> moves the animations on by a drawn frame. Disposing it
/// removes everything it put in the scene, so another level can take its place.
/// </summary>
internal sealed class LevelSession : IDisposable
{
    private const float SaveFeedbackSeconds = 1.1f;
    private readonly PlayerInput _input = new();
    private readonly TerrainSource _terrain;
    private readonly SoundEffectBank2D<SoundEffect> _sounds;
    private readonly SpatialSoundEffectSink2D<SoundEffect> _worldSounds;
    private readonly FollowCamera _camera;
    private readonly LevelView _level;
    private readonly HeroView _hero;
    private readonly BowView _weapons;
    private readonly ShotViews _shots;
    private readonly SpellView _spells;
    private readonly EnemiesView _enemies;
    private readonly ContactView _contacts;
    private readonly AirJumpCloud _jumpCloud;
    private readonly TraversalDebugView _traversalDebug;
    private readonly Scene2D _scene;
    private readonly RenderPass2D _spellPass, _saveFeedbackPass;
    private SoundEffectVoice2D _jumpSound;
    private PlayerState _player;
    private float _saveFeedbackSeconds;
    private Vector2f _saveFeedbackCenter;
    private bool _lastSaveSucceeded;
    private bool _paused;

    public LevelSession(LevelData asset, SavedProgress? progress, Scene2D scene, Camera2D camera, TextureCache2D textures, SoundEffectBank2D<SoundEffect> sounds)
    {
        Asset = asset;
        _sounds = sounds;
        _scene = scene;
        _terrain = new(asset.TileMap);
        World = new(LevelFiles.CreateSetup(asset, progress));
        var traversal = World.Setup.Traversal;
        _camera = new(camera, asset.TileMap.WorldBounds, World.Player.Position);
        camera.Zoom = asset.Info.Zoom;
        _camera.Reset(World.Player.Position);

        _traversalDebug = new(traversal);
        _level = new(scene, textures, _terrain, World.Level);
        _hero = new(scene, World.Arsenal.Director);
        World.Arsenal.EquipWeapons(Wardrobe.Weapons);
        _player = World.Player.CaptureState();
        Wardrobe.Changed += ApplyEquipment;
        _worldSounds = new(sounds, () => _player.Position, SoundEffectCues.Falloff);
        _weapons = new(_worldSounds);
        _weapons.ApplyState(World.Arsenal.CaptureWeaponState(), []);
        _shots = new(scene, textures);
        _spells = new(_worldSounds, textures, World.Arsenal.Director);
        _spells.Apply(_player, []);
        scene.Add(_spellPass = new(_spells.Draw), DrawLayers.Spells);
        scene.Add(_saveFeedbackPass = new(DrawSaveFeedback), DrawLayers.Feedback);
        _enemies = new(scene, textures, _worldSounds, World.Level.Enemies);
        _contacts = new(scene);
        _jumpCloud = new(scene);
        _enemies.Sync();
        _hero.ApplyState(_player);
    }

    public LevelData Asset { get; }
    public World World { get; }
    /// <summary>The player as of the latest tick.</summary>
    public PlayerState PlayerState => _player;
    public Wardrobe Wardrobe => _hero.Wardrobe;
    public bool ShowTraversalDebug { get; set; }
    /// <summary>How long a world tick takes to work out, smoothed over about a second of ticks.</summary>
    public double TickMilliseconds { get; private set; }

    private void ApplyEquipment()
    {
        World.Arsenal.EquipWeapons(Wardrobe.Weapons);
        _player = World.Player.CaptureState();
        _hero.ApplyState(_player);
    }

    /// <summary>While paused the world does not advance. Pausing drops whatever the player was in the middle of and silences ongoing effects.</summary>
    public bool Paused
    {
        get => _paused;
        set
        {
            if (value && !_paused)
            {
                World.InterruptPlayer();
            }

            _paused = value;
            if (value)
            {
                Quiet();
            }
        }
    }

    /// <summary>
    /// Advances the world one tick with the player's input and lets the views react to what happened. What is drawn of the
    /// level and the enemies is brought up to date by <see cref="Advance"/>, once per drawn frame.
    /// </summary>
    public void Step(InputState input)
    {
        if (!input.IsSuppressed && input.Keyboard.WasPressed(Keys.F3))
        {
            ShowTraversalDebug = !ShowTraversalDebug;
        }

        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        World.Step(_input.Capture(input));
        TickMilliseconds += (System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds - TickMilliseconds) / 120;
        _player = World.Player.CaptureState();
        _weapons.ApplyState(World.Arsenal.CaptureWeaponState(), World.Events);
        _shots.Update(World.Arsenal.Shots, true);
        _spells.Apply(_player, World.Events);
        for (var i = 0; i < World.Events.Count; i++)
        {
            Present(World.Events[i]);
        }

        UpdateJumpSound();
        _hero.ApplyState(_player);
    }

    private void Present(WorldEvent occurrence)
    {
        var traversal = World.Setup.Traversal;
        switch (occurrence)
        {
            case DamageDealt { Damage: var damage }:
                _contacts.Present(damage);
                _enemies.PresentContact(damage);
                if (damage.Contact is { Kind: ImpactKind.Sword } contact)
                {
                    _worldSounds.PlayAt(SoundEffect.SwordHit, contact.Position);
                }

                if (damage.Faction != Faction.Player && (!damage.WasKilled || damage.Faction == Faction.Enemy))
                {
                    _worldSounds.PlayAt(damage.WasKilled ? SoundEffect.EnemyDeath : SoundEffect.EnemyHurt, damage.Position);
                }

                break;
            case EnemyCue cue:
                _enemies.Play(cue);
                break;
            case PlayerJumped:
                EndJumpSound();
                _jumpSound = _sounds.Begin(SoundEffect.PlayerJump, 0.3f);
                break;
            case PlayerAirJumped jump:
                _jumpCloud.Present(jump.Position - new Vector2f(0, traversal.PlayerColliderSize.Y * .5f));
                break;
            case PlayerLanded landed:
                EndJumpSound();
                _sounds.Play(SoundEffect.PlayerLandHard);
                if (landed.ImpactSpeed >= traversal.HardLandingSpeed)
                {
                    _camera.Shake(float.Lerp(1f, 1.75f, traversal.HardLandingIntensity(landed.ImpactSpeed)), stabilizeVerticalFollow: true);
                }

                break;
            case PlayerStepped:
                _sounds.Play(SoundEffect.PlayerFootstep);
                break;
            case PlayerDamaged:
                _sounds.Play(SoundEffect.PlayerHurt);
                _camera.Shake(4f);
                break;
            case PlayerBlocked blocked:
                _worldSounds.PlayAt(SoundEffect.HammerImpact, blocked.Position);
                break;
            case PlayerDied:
                EndJumpSound();
                break;
            case PlayerRespawned respawn:
                EndJumpSound();
                _hero.Reset();
                _camera.Reset(respawn.Position);
                _sounds.Play(SoundEffect.PlayerRespawn);
                _weapons.Reset();
                _spells.Reset();
                _contacts.Reset();
                _jumpCloud.Reset();
                _enemies.ResetContact();
                break;
            case GoalReached:
                _sounds.Play(SoundEffect.GoalReached);
                break;
            case PlayerActionSound { Sound: "swing" }:
                _sounds.Play(SoundEffect.SwordSwing);
                break;
            case PlayerActionSound { Sound: "shield-bash" }:
                _sounds.Play(SoundEffect.ShieldSwing);
                break;
        }
    }

    /// <summary>Moves every animation on by a drawn frame and follows the player with the camera.</summary>
    public void Advance(float deltaSeconds)
    {
        _level.Advance(deltaSeconds);
        _spells.Advance(deltaSeconds);
        _enemies.Sync(_spells);
        _contacts.Advance(deltaSeconds);
        _jumpCloud.Advance(deltaSeconds, _player.Position - new Vector2f(0, World.Setup.Traversal.PlayerColliderSize.Y * .5f));
        if (Paused) World.Arsenal.Director.AdvancePresentation(deltaSeconds);
        _hero.Advance(deltaSeconds);
        _camera.Update(_player.Position, _player.LinearVelocity, _player.IsGrounded, deltaSeconds);
    }

    /// <summary>Runs every drawn frame, paused or not: timers that belong to the screen rather than the world.</summary>
    public void AdvanceFeedback(float deltaSeconds)
    {
        _saveFeedbackSeconds = Math.Max(0f, _saveFeedbackSeconds - deltaSeconds);
        _worldSounds.Update();
    }

    /// <summary>Shows the level as the editor left it: terrain and objects where they are now, enemies standing where they are.</summary>
    public void SyncWithEditor(Vector2f focus)
    {
        World.Level.UpdateStreaming(focus);
        World.Level.FlushDirtyChunks();
        _enemies.ResetContact();
        World.Arsenal.Director.ResetContact();
        _level.Sync();
        _enemies.Sync();
    }

    public void ShowSaveResult(bool succeeded, Vector2f position)
    {
        _lastSaveSucceeded = succeeded;
        _saveFeedbackCenter = position;
        _saveFeedbackSeconds = SaveFeedbackSeconds;
    }

    private void Quiet()
    {
        EndJumpSound();
        _weapons.Suspend();
        _spells.Reset();
        _contacts.Reset();
        _jumpCloud.Reset();
        _enemies.ResetContact();
        World.Arsenal.Director.ResetContact();
        _input.Reset();
    }

    private void DrawSaveFeedback(Renderer2D renderer)
    {
        if (_saveFeedbackSeconds > 0f)
        {
            var progress = 1f - _saveFeedbackSeconds / SaveFeedbackSeconds;
            var alpha = (int)Math.Clamp(230f * (1f - progress), 0f, 230f);
            renderer.DrawWorldCircle(_saveFeedbackCenter, float.Lerp(28f, 108f, progress), _lastSaveSucceeded ? new Color4b(105, 225, 255, alpha) : new Color4b(255, 95, 95, alpha), 4f);
        }
    }

    public void DrawDebug(Renderer2D renderer)
    {
        if (ShowTraversalDebug)
        {
            _traversalDebug.DrawWorldDebug(renderer, _player.Position, _player.Facing);
        }
    }

    public void DrawHud(Renderer2D renderer)
    {
        PlayerHud.Draw(renderer, _player);
        if (_saveFeedbackSeconds > 0f)
        {
            renderer.DrawScreenLabel(_lastSaveSucceeded ? "SAVED" : "SAVE FAILED", new Vector2f(24f, 198f));
        }

        if (ShowTraversalDebug)
        {
            _traversalDebug.DrawUI(renderer);
        }
    }

    private void UpdateJumpSound()
    {
        if (!_jumpSound.IsPlaying)
        {
            return;
        }

        if (!_player.IsSustainingJump)
        {
            EndJumpSound();
            return;
        }

        _jumpSound.SetVolumeScale(float.Lerp(0.3f, 1f, Easingf.SmoothStepValue(_player.JumpPower)), 0.015f);
    }

    private void EndJumpSound()
    {
        _jumpSound.Stop(0.04f);
        _jumpSound = default;
    }

    public void Dispose()
    {
        EndJumpSound();
        _level.Dispose();
        _enemies.Dispose();
        _contacts.Dispose();
        _jumpCloud.Dispose();
        _weapons.Dispose();
        _shots.Dispose();
        _spells.Dispose();
        _scene.Remove(_spellPass);
        _scene.Remove(_saveFeedbackPass);
        _hero.Dispose();
        _terrain.Dispose();
        World.Dispose();
        Asset.Dispose();
    }
}
