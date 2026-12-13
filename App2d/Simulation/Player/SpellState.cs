using App2d.Core;
using System.Collections.Immutable;

namespace App2d.Simulation.Player;

/// <summary>Observed spell progress and resource values, including presentation timing.</summary>
public readonly record struct SpellState(int Energy, int MaximumEnergy, int ShotCost, int HealCost, bool IsHealing, float HealProgress, float ChargeProgress, float HealSeconds, float ChargeSeconds)
{
    public bool Enabled => MaximumEnergy > 0;
    public int BlastCost { get; init; }
    public bool IsCastingBlast { get; init; }
    public float BlastProgress { get; init; }
    public ImmutableArray<ShotState> Blasts { get; init; } = [];
    public int StickyBlastCost { get; init; }
    public bool IsCastingStickyBlast { get; init; }
    public float StickyBlastProgress { get; init; }
    public ImmutableArray<ShotState> StickyBlasts { get; init; } = [];
    public ImmutableArray<StickyChargeState> StickyCharges { get; init; } = [];
}

public readonly record struct StickyChargeState(EntityId2D TargetId, Vector2f Position, float FuseProgress);
