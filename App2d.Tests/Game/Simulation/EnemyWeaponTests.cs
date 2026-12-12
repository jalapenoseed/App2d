using App2d.Cast.Skeletons;
using App2d.Core.Physics;
using App2d.Simulation.Enemies;

namespace App2d.Tests.Game.Simulation;

/// <summary>Enemies that fight with a weapon from the catalog, bound to their actions as the player's is.</summary>
public sealed class EnemyWeaponTests
{
    private const float Tick = 1 / 60f;

    private static Enemy Spawn(EnemyType type)
    {
        var enemy = new Enemy(new(1), type, new PhysicsWorld2D(), default, default);
        enemy.SetSimulationEnabled(true);
        return enemy;
    }

    private static void Step(Enemy enemy, Vector2f target)
    {
        enemy.Update(Tick, target);
        enemy.SyncAfterPhysics();
        enemy.AdvanceShots();
    }

    [Fact]
    public void TheSwordsmanChainsThePlayersThreeSwingsAtItsWeaponsSpeedThenWaits()
    {
        var type = Roster.Swordsman;
        var enemy = Spawn(type);
        var target = new Vector2f(40, 0);
        var swings = new List<(string Name, int Start, int End)>();
        string? current = null;
        for (var tick = 0; tick < 400; tick++)
        {
            Step(enemy, target);
            var name = type.Character.Action(enemy.ActionName) is null ? null : enemy.ActionName;
            if (name == current) continue;
            if (current is not null) swings[^1] = swings[^1] with { End = tick };
            if (name is not null) swings.Add((name, tick, -1));
            current = name;
        }

        Assert.Equal(["attack", "follow-up", "forehand", "attack"], swings.Take(4).Select(swing => swing.Name));
        // Each swing runs straight into the next, at the weapon's speed rather than the clip's.
        var first = swings[0];
        var expected = type.Character.Action("attack")!.Clip.Duration / type.Weapon!.Speed / Tick;
        Assert.InRange(first.End - first.Start, expected - 2, expected + 2);
        Assert.InRange(swings[1].Start - first.End, 0, 2);
        Assert.InRange(swings[2].Start - swings[1].End, 0, 2);
        // Only the last is followed by the wait.
        Assert.InRange(swings[3].Start - swings[2].End, type.Control.Cooldown / Tick - 2, type.Control.Cooldown / Tick + 3);
    }

    [Fact]
    public void ASwordsmanWhoseTargetGetsAwayStartsTheComboAgain()
    {
        var enemy = Spawn(Roster.Swordsman);
        var near = new Vector2f(40, 0);
        var names = new List<string>();
        string? current = null;
        for (var tick = 0; tick < 500; tick++)
        {
            // Out of reach overhead from the end of the first swing for two seconds.
            var away = tick is > 20 and < 140;
            Step(enemy, away ? new(40, 400) : near);
            var name = Roster.Swordsman.Character.Action(enemy.ActionName) is null ? null : enemy.ActionName;
            if (name is not null && name != current) names.Add(name);
            current = name;
        }

        Assert.Equal(["attack", "attack", "follow-up"], names.Take(3));
    }

    [Fact]
    public void TheWingedThrowerHoldsItsPlaceInTheAirAndThrowsItsWeaponsJavelinAtItsTarget()
    {
        var type = Roster.WingedThrower;
        var enemy = Spawn(type);
        var start = enemy.Position;
        // Where it would choose to hover for this target is where it already is.
        var target = start + new Vector2f(type.Control.Range * 40 * .75f, -type.Control.Flight!.HoverHeight * 40);
        var nearest = float.PositiveInfinity;
        var thrown = false;
        for (var tick = 0; tick < 240; tick++)
        {
            Step(enemy, target);
            Assert.Equal(start, enemy.Position);
            foreach (var shot in enemy.Shots)
            {
                thrown = true;
                Assert.True(shot.Pointed);
                nearest = MathF.Min(nearest, Vector2f.Distance(shot.Position, target));
            }
        }

        Assert.True(thrown);
        Assert.Same(type.Weapon!.Projectile!.Part, WeaponCatalog.Get(App2d.Simulation.Player.WeaponId.ThrowingSpears).Part);
        Assert.InRange(nearest, 0, 16);
    }

    [Fact]
    public void WingsKeepTheirHostsNumberingSoItsClipsAndArtAreUsedAsTheyAre()
    {
        foreach (var (host, wings) in new[] { (PersonSkeleton.Skeleton, Wings.OnPerson), (Centaur.Skeleton, Wings.OnCentaur) })
        {
            Assert.True(wings.Skeleton.Count > host.Count);
            Assert.Equal(host.Joints.ToArray(), wings.Skeleton.Joints.ToArray()[..host.Count]);
            Assert.Equal(host.Limbs.ToArray(), wings.Skeleton.Limbs.ToArray()[..host.Limbs.Length]);
            Assert.Equal(host.Mounts.ToArray(), wings.Skeleton.Mounts.ToArray()[..host.Mounts.Length]);
        }
    }

    [Fact]
    public void TheWingedCentaurShootsItsBowFromTheAirAtItsTarget()
    {
        var type = Roster.WingedCentaur;
        var enemy = Spawn(type);
        var start = enemy.Position;
        var target = start + new Vector2f(type.Control.Range * 40 * .75f, -type.Control.Flight!.HoverHeight * 40);
        var nearest = float.PositiveInfinity;
        for (var tick = 0; tick < 240; tick++)
        {
            Step(enemy, target);
            Assert.Equal(start, enemy.Position);
            foreach (var shot in enemy.Shots)
            {
                Assert.True(shot.Pointed);
                nearest = MathF.Min(nearest, Vector2f.Distance(shot.Position, target));
            }
        }

        Assert.InRange(nearest, 0, 16);
    }
}
