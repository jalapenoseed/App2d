using App2d.Animation;
using App2d.Cast.Skeletons;
using App2d.Core;
using App2d.Core.Audio;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Textures;
using App2d.Rendering;
using App2d.Simulation.Player;
using App2d.Views.Audio;

namespace App2d.Views.Hero;

/// <summary>State drives casts, shots and fuses. Only confirmed simulation events trigger completion art.</summary>
public sealed class SpellView(ISoundEffectSink2D<SoundEffect> sounds, TextureCache2D? textures = null,
    HeroDirector? director = null) : IDisposable
{
    private const float HeatSeconds = .42f;
    private readonly Spellworks _art = new(textures);
    private float PulseSeconds => _art.HealPulse is null ? .4f : .6f;
    private float CancelSeconds => _art.HealCancel is null ? .18f : .2f;
    private static readonly Circle2D Disk = Circle2D.Create(1);
    private enum BurstKind { Lightning, Explosion, Fizzle }
    private readonly record struct Burst(BurstKind Kind, Vector2f Position, float Duration, EntityId2D Target = default, float Age = 0);
    private readonly List<Burst> _bursts = [];
    private PlayerState _state;
    private SoundEffectVoice2D _healVoice;
    private bool _healing;
    private float _pulse, _cancel, _clock;
    private Vector2f _pulsePosition;
    private Vector2f _cancelPosition;

    public void Apply(PlayerState state, IReadOnlyList<WorldEvent> events)
    {
        _state = state;
        for (var i = 0; i < events.Count; i++)
        {
            switch (events[i])
            {
                case EnergyBlastFired fired:
                    sounds.PlayAt(SoundEffect.FireballLaunch, fired.Position);
                    break;
                case EnergyBlastImpact impact:
                    _bursts.Add(new(BurstKind.Lightning, impact.Position, _art.EnergyImpact is null ? .16f : .4f));
                    sounds.PlayAt(SoundEffect.FireballImpact, impact.Position);
                    break;
                case StickyBlastFired fired:
                    sounds.PlayAt(SoundEffect.FireballLaunch, fired.Position);
                    break;
                case StickyBlastFizzled fizzle:
                    _bursts.Add(new(BurstKind.Fizzle, fizzle.Position, _art.StickyFizzle is null ? .16f : .2f));
                    break;
                case StickyBlastDetonated detonation:
                    _bursts.Add(new(BurstKind.Explosion, detonation.Position,
                        _art.StickyImpact is null ? HeatSeconds : .6f, detonation.TargetId));
                    sounds.PlayAt(SoundEffect.FireballImpact, detonation.Position);
                    break;
                case HealStarted:
                    StopHeal();
                    _healing = true;
                    _healVoice = sounds.BeginAt(SoundEffect.HealCharge, Center);
                    break;
                case HealCompleted completed:
                    StopHeal();
                    _pulse = PulseSeconds;
                    _pulsePosition = completed.Position + new Vector2f(0, 8);
                    sounds.PlayAt(SoundEffect.HealComplete, completed.Position);
                    break;
                case HealCancelled cancelled:
                    StopHeal();
                    _cancel = CancelSeconds;
                    _cancelPosition = Center;
                    sounds.PlayAt(SoundEffect.HealCancel, cancelled.Position);
                    break;
            }
        }
        if (!state.Spells.IsHealing)
        {
            StopHeal();
        }
        else if (!_healing)
        {
            _healing = true;
            _healVoice = sounds.BeginAt(SoundEffect.HealCharge, Center);
        }
        _healVoice.SetPosition(Center);
    }

    private Vector2f Center => _state.Pose.TransformPoint(new(7, 8));

    // Follow the visible animation, including its facing and any delayed pose during hitstop.
    private Vector2f CastingHand(float progress)
    {
        if (director is null) return _state.Pose.TransformPoint(new(7 + 9 * progress, 8));
        var pose = director.VisualPose;
        return pose.Place(pose.MountPoint(PersonSkeleton.RightGrip, default)) * director.Scale;
    }

    public void Advance(float dt)
    {
        _clock += dt;
        _pulse = Math.Max(0, _pulse - dt);
        _cancel = Math.Max(0, _cancel - dt);
        for (var i = _bursts.Count - 1; i >= 0; i--)
        {
            var burst = _bursts[i];
            if (burst.Age + dt >= burst.Duration) _bursts.RemoveAt(i);
            else _bursts[i] = burst with { Age = burst.Age + dt };
        }
        if (_healing)
        {
            if (!_healVoice.IsPlaying)
            {
                _healVoice = sounds.BeginAt(SoundEffect.HealCharge, Center);
            }

            _healVoice.SetVolumeScale(.35f + .65f * _state.Spells.HealProgress, .02f);
        }
    }

    public void Draw(Renderer2D renderer)
    {
        var spells = _state.Spells;
        if (spells.IsCastingBlast)
        {
            var progress = spells.BlastProgress;
            if (_art.EnergyCast is { } cast) cast.Draw(renderer, CastingHand(progress), progress, _state.Facing < 0);
            else
            {
                var center = _state.Pose.TransformPoint(new(7 + 9 * progress, 8));
                DrawLightningOrb(renderer, Similarity2D.FromTranslation(center, _state.Facing < 0).WithScale(3 + 5 * progress));
                renderer.DrawWorldCircle(center, 16 - 7 * progress, new Color4b(132, 125, 255, 170), 1);
            }
        }
        if (!spells.Blasts.IsDefaultOrEmpty)
        {
            foreach (var blast in spells.Blasts)
            {
                if (_art.EnergyFlight is { } flight)
                {
                    flight.DrawFlight(renderer, blast);
                    continue;
                }
                var direction = MathF.Sign(blast.Velocity.X);
                var tail = blast.Position - new Vector2f(direction * 17, 0);
                renderer.DrawWorldSegment(tail, blast.Position, new Color4b(114, 110, 255, 140), 4);
                DrawLightningOrb(renderer, Similarity2D.FromTranslation(blast.Position, direction < 0).WithScale(7));
            }
        }
        DrawStickyBlast(renderer, spells);
        foreach (var burst in _bursts) DrawBurst(renderer, burst);
        if (spells.IsHealing && _art.HealCast is { } healing)
        {
            healing.Draw(renderer, Center, spells.HealProgress, _state.Facing < 0);
        }
        else if (spells.IsHealing)
        {
            var p = Realf.Clamp01(_state.Spells.HealProgress);
            var radius = float.Lerp(26, 10, p);
            renderer.DrawWorldCircle(Center, radius, new Color4b(93, 219, 255, 150), 1.5f);
            renderer.DrawWorldCircle(Center, 3 + p * 5, new Color4b(211, 250, 255, 230), 3f);
            for (var i = 0; i < 6; i++)
            {
                var angle = _clock * 4 + i * MathF.Tau / 6;
                var offset = Vector2f.FromPolar(radius, angle);
                renderer.DrawWorldCircle(Center + offset, 1.5f, new Color4b(179, 245, 255), 2f);
            }
        }
        if (_pulse > 0)
        {
            var p = 1 - _pulse / PulseSeconds;
            if (_art.HealPulse is { } pulse) pulse.Draw(renderer, _pulsePosition, p);
            else renderer.DrawWorldCircle(_pulsePosition, float.Lerp(10, 44, p), new Color4b(175, 250, 233, (int)(230 * (1 - p))), 3f);
        }
        if (_cancel > 0)
        {
            var p = 1 - _cancel / CancelSeconds;
            if (_art.HealCancel is { } cancel) cancel.Draw(renderer, _cancelPosition, p);
            else renderer.DrawWorldCircle(Center, 10 + p * 10, new Color4b(124, 177, 200, (int)(140 * (1 - p))), 1f);
        }
    }

    public float StickyHeatOn(EntityId2D target)
    {
        var heat = 0f;
        var charges = _state.Spells.StickyCharges;
        if (!charges.IsDefaultOrEmpty)
        {
            foreach (var charge in charges)
                if (charge.TargetId == target) heat = MathF.Max(heat, .24f + .52f * charge.FuseProgress);
        }
        foreach (var burst in _bursts)
            if (burst.Kind == BurstKind.Explosion && burst.Target == target)
                heat = MathF.Max(heat, 1 - burst.Age / HeatSeconds);
        return heat;
    }

    private void DrawStickyBlast(Renderer2D renderer, SpellState spells)
    {
        if (spells.IsCastingStickyBlast)
        {
            var progress = spells.StickyBlastProgress;
            if (_art.StickyCast is { } cast) cast.Draw(renderer, CastingHand(progress), progress, _state.Facing < 0);
            else DrawEmber(renderer, _state.Pose.TransformPoint(new(7 + 9 * progress, 8)), 3 + 5 * progress);
        }
        if (!spells.StickyBlasts.IsDefaultOrEmpty)
        {
            foreach (var shot in spells.StickyBlasts)
            {
                if (_art.StickyFlight is { } flight)
                {
                    flight.DrawFlight(renderer, shot);
                    continue;
                }
                var tail = shot.Position - new Vector2f(MathF.Sign(shot.Velocity.X) * 16, 0);
                renderer.DrawWorldSegment(tail, shot.Position, new Color4b(247, 96, 40, 190), 4);
                DrawEmber(renderer, shot.Position, 7);
            }
        }
        if (!spells.StickyCharges.IsDefaultOrEmpty)
        {
            foreach (var charge in spells.StickyCharges)
            {
                var progress = charge.FuseProgress;
                if (_art.StickyFuse is { } fuse)
                {
                    fuse.Draw(renderer, charge.Position, progress);
                    continue;
                }
                var pulse = .5f + .5f * MathF.Cos(MathF.Tau * (progress + 5 * progress * progress));
                var radius = 6 + 3 * progress + 2 * pulse;
                renderer.DrawWorldCircle(charge.Position, radius + 3, new Color4b(255, 106, 37, (int)(95 + 100 * pulse)), 1.5f);
                DrawEmber(renderer, charge.Position, radius);
            }
        }
    }

    private void DrawBurst(Renderer2D renderer, Burst burst)
    {
        var p = burst.Age / burst.Duration;
        var fade = 1 - p;
        switch (burst.Kind)
        {
            case BurstKind.Lightning:
                if (_art.EnergyImpact is { } arc) arc.Draw(renderer, burst.Position, p);
                else renderer.DrawWorldCircle(burst.Position, float.Lerp(6, 18, p), new Color4b(173, 198, 255, (int)(245 * fade)), 2);
                break;
            case BurstKind.Explosion:
                if (_art.StickyImpact is { } fire) fire.Draw(renderer, burst.Position, p);
                else DrawExplosion(renderer, burst.Position, p);
                break;
            case BurstKind.Fizzle:
                if (_art.StickyFizzle is { } ash) ash.Draw(renderer, burst.Position, p);
                else DrawDisk(renderer, burst.Position, float.Lerp(4, 12, p), new Color4b(255, 125, 43, (int)(185 * fade)));
                break;
        }
    }

    private static void DrawEmber(Renderer2D renderer, Vector2f center, float radius)
    {
        DrawDisk(renderer, center, radius + 1.5f, new Color4b(113, 29, 26));
        DrawDisk(renderer, center, radius, new Color4b(246, 82, 30));
        DrawDisk(renderer, center + new Vector2f(0, radius * .18f), radius * .61f, new Color4b(255, 194, 58));
        DrawDisk(renderer, center + new Vector2f(-radius * .15f, radius * .27f), radius * .25f, new Color4b(255, 246, 171));
    }

    private static void DrawExplosion(Renderer2D renderer, Vector2f center, float progress)
    {
        var expansion = 1 - (1 - progress) * (1 - progress);
        var fade = 1 - progress;
        renderer.DrawWorldCircle(center, 15 + 54 * expansion, new Color4b(255, 146, 50, (int)(210 * fade)), 1 + 2 * fade);
        DrawDisk(renderer, center, 14 + 23 * expansion, new Color4b(179, 40, 28, (int)(225 * fade)));
        for (var i = 0; i < 8; i++)
        {
            var angle = (i + .25f) * MathF.Tau / 8;
            var direction = Vector2f.FromPolar(1, angle);
            var puff = center + direction * (10 + (i % 2 == 0 ? 24 : 33) * expansion);
            var radius = (i % 2 == 0 ? 13 : 10) * (.7f + .5f * expansion);
            DrawDisk(renderer, puff, radius, new Color4b(255, 78, 29, (int)(253 * fade)));
            DrawDisk(renderer, puff - direction * (radius * .28f), radius * .62f, new Color4b(255, 164, 42, (int)(245 * fade)));
            var spark = center + direction * (16 + 49 * progress);
            DrawDisk(renderer, spark, 1.2f + 2 * fade, new Color4b(255, 224, 100, (int)(240 * fade)));
        }
        DrawDisk(renderer, center, 8 + 18 * expansion, new Color4b(255, 206, 70, (int)(255 * fade * fade)));
        DrawDisk(renderer, center, 4 + 10 * expansion, new Color4b(255, 250, 192, (int)(255 * fade * fade)));
    }

    private static void DrawDisk(Renderer2D renderer, Vector2f center, float radius, Color4b color) =>
        renderer.Draw(Disk, RenderMaterial2D.FromColors(color), Similarity2D.FromTranslation(center).WithScale(radius).ToMatrix());

    private static void DrawLightningOrb(Renderer2D renderer, Similarity2D orb)
    {
        var center = orb.Translation;
        var radius = orb.Scale;
        renderer.DrawWorldCircle(center, radius + 1.5f, new Color4b(103, 102, 255, 120), 4);
        renderer.DrawWorldCircle(center, radius, new Color4b(131, 226, 255), 2);
        var white = new Color4b(243, 252, 255);
        Vector2f Point(float x, float y) => orb.TransformPoint(new(x, y));
        var corner = Point(-.36f, -.08f);
        var kink = Point(.32f, .12f);
        renderer.DrawWorldSegment(Point(.28f, .78f), corner, white, 2);
        renderer.DrawWorldSegment(corner, kink, white, 2);
        renderer.DrawWorldSegment(kink, Point(-.24f, -.8f), white, 2);
    }

    private void StopHeal()
    {
        _healVoice.Stop(.025f);
        _healVoice = default;
        _healing = false;
    }
    public void Reset()
    {
        StopHeal();
        _state = default;
        _bursts.Clear();
        _pulse = _cancel = _clock = 0;
    }
    public void Dispose() => Reset();
}
