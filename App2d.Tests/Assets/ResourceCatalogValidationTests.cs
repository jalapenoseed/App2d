using App2d.Core.Animation;
using App2d.Core.Assets;
using App2d.Core.IO;
using App2d.Core.Json;
using App2d.Core.Objects;
using App2d.Core.Rendering;
using App2d.Simulation.Player;
using System.Text.Json;

namespace App2d.Tests.Assets;

public sealed class ResourceCatalogValidationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "app2d-catalog-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void RequiredFileRetainsItsDeclaredTypeAfterAWrongLookup()
    {
        using var game = new GameResources(_root);
        Assert.True(game.IsRegistered<SpellTuning>("player-spells"));
        Assert.False(game.IsRegistered<Traversal>("player-spells"));
        Assert.Throws<InvalidOperationException>(() => game.Get<Traversal>("player-spells"));
        Assert.Throws<FileNotFoundException>(() => game.Get<SpellTuning>("player-spells"));
        AtomicFile.WriteAllText(Path.Combine(_root, "gameplay", "player-spells.json"), "{}");
        game.DiscoverFiles();
        Assert.IsType<SpellTuning>(game.Load("gameplay/player-spells"));
    }

    [Fact]
    public void DiscoveryReportsCachedCodeFileClashesAndUndeclaredFilesInSharedFolders()
    {
        using var game = new GameResources(_root);
        _ = game.Get<Traversal>("player-tuning");
        var duplicate = Path.Combine(_root, "gameplay", "player-tuning.json");
        AtomicFile.WriteAllText(duplicate, "{}");
        Assert.Contains("gameplay/player-tuning", Assert.Throws<InvalidOperationException>(game.DiscoverFiles).Message);
        File.Delete(duplicate);
        AtomicFile.WriteAllText(Path.Combine(_root, "gameplay", "unknown.json"), "{}");
        Assert.Contains("gameplay/unknown", Assert.Throws<InvalidDataException>(game.DiscoverFiles).Message);
    }

    [Fact]
    public void DiscoveryReportsFilesOfACodeOnlyKind()
    {
        AtomicFile.WriteAllText(Path.Combine(_root, "characters", "parts", "test.json"), "{}");
        using var game = new GameResources(_root);
        Assert.Contains("C#-only", Assert.Throws<InvalidDataException>(game.DiscoverFiles).Message);
    }

    [Fact]
    public void PreflightValidatesFactoriesAndDetectsARequiredFileRemovedAfterLoading()
    {
        using var catalog = new ResourceCatalog2D(_root);
        catalog.DefineKind<RenderMaterial2D>("render");
        catalog.Register("bad", () => new RenderMaterial2D { GradientEnd = "#123456" }, "test factory");
        Assert.Contains("render/bad", Assert.Throws<InvalidDataException>(() => catalog.ValidateAll()).Message);

        using var files = new ResourceCatalog2D(_root);
        files.DefineKind<RenderMaterial2D>("render");
        files.RequireFile<RenderMaterial2D>("blade");
        var required = Path.Combine(_root, "render", "blade.json");
        AtomicFile.WriteAllText(required, """{"fill":"#123456"}""");
        files.ValidateAll();
        File.Delete(required);
        Assert.Contains("render/blade", Assert.Throws<InvalidDataException>(() => files.ValidateAll()).Message);
    }

    [Theory]
    [InlineData("physics","materials/physics/missing")]
    [InlineData("footstepCue","audio/cues/missing")]
    [InlineData("impactCue","audio/cues/missing")]
    public void SurfaceMaterialsIdentifyBrokenReferences(string field, string missingKey)
    {
        using var game = new GameResources(_root);
        AtomicFile.WriteAllText(Path.Combine(_root, "materials", "surfaces", "brick.json"),
            $$"""{"id":"brick","{{field}}":"missing"}""");
        var error = Assert.Throws<InvalidDataException>(() => game.Get<SurfaceMaterial>("brick"));
        Assert.Contains("materials/surfaces/brick", error.Message);
        Assert.Contains(missingKey, error.Message);
    }

    [Theory]
    [InlineData("""{"joints":[{"joint":-1}]}""")]
    [InlineData("""{"mounts":[{"mount":0}]}""")]
    [InlineData("""{"limbs":[{"limb":0,"bend":{"rule":"hold","keys":[{"time":0,"value":0}]}}]}""")]
    [InlineData("""{"contacts":[{"limb":0,"start":0.8,"finish":0.3}]}""")]
    [InlineData("""{"attachmentStates":[{"slot":"face"}]}""")]
    public void FileClipsRejectInvalidChannelsBeforeSampling(string channels)
    {
        using var game = new GameResources(_root);
        var path = Path.Combine(_root, "characters", "clips", "bad.json");
        var json = """{"name":"test","duration":1,""" + channels[1..];
        AtomicFile.WriteAllText(path, json);
        Assert.Contains("characters/clips/bad",
            Assert.Throws<InvalidDataException>(() => game.Get<SkeletonClip2D>("bad")).Message);
    }

    [Fact]
    public void CodeClipsRejectNonfiniteKeyData()
    {
        var clip = new SkeletonClip2D("invalid", 1) { Travel = Track.Constant(new Vector2f(float.PositiveInfinity, 0)) };
        Assert.ThrowsAny<ArgumentException>(clip.Validate);
    }

    [Theory]
    [InlineData("groundAcceleration")]
    [InlineData("airAcceleration")]
    [InlineData("coyoteDuration")]
    [InlineData("jumpBufferDuration")]
    public void TuningRequiresNonnegativeAccelerationsAndTimingWindows(string field)
    {
        var tuning = JsonSerializer.Deserialize<Traversal>($$"""{"{{field}}":-1}""", JsonProfiles.Objects)!;
        Assert.ThrowsAny<ArgumentException>(tuning.Validate);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
