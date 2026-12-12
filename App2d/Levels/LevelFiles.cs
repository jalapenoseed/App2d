using App2d.Core.Assets;
using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Json;
using App2d.Simulation.Player;
using App2d.Simulation.Level;
using System.Text.Json;

namespace App2d.Levels;

/// <summary>
/// Where the game's levels are and how one becomes a world. A level is a folder under the levels folder holding a
/// <c>world.json</c>, its map databases and its objects. <c>campaign.json</c> lists the levels played in order.
/// </summary>
internal static class LevelFiles
{
    public static string Root => AssetPaths.Current.Levels;

    /// <summary>The campaign's levels in the order they are played.</summary>
    public static string[] Campaign()
    {
        var file = JsonSerializer.Deserialize<CampaignFile>(File.ReadAllText(Path.Combine(Root, "campaign.json")), JsonProfiles.StrictCamelCase);
        return file is { Levels.Length: > 0 } ? file.Levels : throw new InvalidDataException("campaign.json must list at least one level.");
    }

    /// <summary>Loads a level by its folder name, or from the path of a <c>world.json</c> anywhere.</summary>
    public static LevelData Load(string level) => WorldFile.Load(level.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? Path.GetFullPath(level) : Path.Combine(Root, level, "world.json"));

    /// <summary>Everything a world needs to play a level: the level's content, and the player's size and abilities from the hero.</summary>
    public static WorldSetup CreateSetup(LevelData level, SavedProgress? progress)
    {
        var movement = ShapeBounds2D.Calculate(Roster.Hero.Movement);
        var height = MathF.Round(WorldUnits.AuthoredToWorld(movement.Height) / 4f) * 4f;
        var traversal = GameResources.Shared.Get<Traversal>("player-tuning") with { PlayerColliderSize = new(WorldUnits.AuthoredToWorld(movement.Width), height), PlayerColliderCenterOffsetX = WorldUnits.AuthoredToWorld(movement.Center.X) };
        var things = level.PositionThings.Where(thing => ThingTypes.Require(thing.TypeKey).WorldKind is not null).Select(ThingTypes.ToRuntime).ToArray();
        return new(traversal, level.TileMap, things)
        {
            PlayerMaximumHealth = Roster.HeroHealth,
            Spells = GameResources.Shared.Get<SpellTuning>("player-spells"),
            Objects = level.Objects,
            Zones = level.Zones,
            GiantTrees = level.GiantTrees,
            SavedProgress = progress,
            GoalGuardianThingIds = level.GoalGuardianThingIds,
        };
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812", Justification = "Instantiated by System.Text.Json.")]
    private sealed record CampaignFile(string[] Levels);
}
