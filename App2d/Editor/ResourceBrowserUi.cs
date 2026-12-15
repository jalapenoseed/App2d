using App2d.Core.Animation;
using App2d.Core.Assets;
using App2d.Core.Audio;
using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Json;
using App2d.Core.Kinematics;
using App2d.Core.Physics;
using App2d.Core.Rendering;
using App2d.EditorUi;
using App2d.Core.Objects;
using App2d.Simulation.Player;
using ImGuiNET;
using System.Numerics;
using System.Text.Json;

namespace App2d.Editor;

/// <summary>
/// Floating ImGui browser over <see cref="GameResources.Shared"/>, toggled with F6. Lists every registered and on-disk
/// resource by category, previews colours, parts, skeletons and gameplay materials, and copies JSON-serializable assets to
/// the clipboard for promoting C# definitions into files.
/// </summary>
internal sealed class ResourceBrowserUi(GameResources resources)
{
    public const ImGuiKey ToggleKey = ImGuiKey.F6;

    private string _filter = "";
    private string? _selectedKey;
    private string? _discoveryError;
    private string? _error;
    private string? _copiedNote;
    private bool _discovered;

    public bool IsOpen { get; set; }

    public ResourceBrowserUi() : this(GameResources.Shared)
    {
    }

    public void Refresh()
    {
        _discovered = true;
        try
        {
            resources.DiscoverFiles();
            _discoveryError = null;
        }
        catch (Exception error) when (IsResourceError(error))
        {
            _discoveryError = error.Message;
        }
        _error = null;
        _copiedNote = null;
    }

    public void Draw()
    {
        if (!IsOpen) return;
        if (!_discovered) Refresh();

        ImGui.SetNextWindowPos(new Vector2(420, 24) * Ui.Scale, ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(new Vector2(680, 640) * Ui.Scale, ImGuiCond.FirstUseEver);
        var open = true;
        var visible = ImGui.Begin("Resources [F6]", ref open, ImGuiWindowFlags.NoNavInputs | ImGuiWindowFlags.NoSavedSettings);
        try
        {
            if (visible) DrawBody();
        }
        finally
        {
            ImGui.End();
        }

        IsOpen = open;
    }

    private void DrawBody()
    {
        var snapshot = resources.Snapshot();
        ImGui.TextDisabled($"{snapshot.Count} registered ({snapshot.Count(r => r.IsLoaded)} loaded)");
        ImGui.SameLine();
        Ui.Button("Refresh disk", Refresh);
        if (_discoveryError is not null) Ui.Problem(_discoveryError);
        Ui.Text("Filter", ref _filter, 120);
        ImGui.Separator();

        var filtered = string.IsNullOrWhiteSpace(_filter)
            ? snapshot
            : [.. snapshot.Where(r => r.Key.Contains(_filter, StringComparison.OrdinalIgnoreCase) ||
                r.Type.Name.Contains(_filter, StringComparison.OrdinalIgnoreCase))];

        var avail = ImGui.GetContentRegionAvail();
        Ui.Panel("resource-list", () => DrawList(filtered), size: new(MathF.Min(290 * Ui.Scale, avail.X * .44f), 0));
        ImGui.SameLine();
        Ui.Panel("resource-detail", () => DrawDetail(snapshot), size: new(0, 0));
    }

    private void DrawList(IReadOnlyList<ResourceInfo2D> entries)
    {
        foreach (var group in entries.GroupBy(CategoryOf).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            Ui.CollapsibleSection($"{group.Key} ({group.Count()})", () =>
            {
                foreach (var item in group)
                {
                    var shortName = item.Key[(group.Key.Length + 1)..];
                    var label = item.IsLoaded ? $"{shortName}##{item.Key}" : $"{shortName} (lazy)##{item.Key}";
                    if (ImGui.Selectable(label, string.Equals(_selectedKey, item.Key, StringComparison.Ordinal)))
                    {
                        _selectedKey = item.Key;
                        _error = null;
                        _copiedNote = null;
                    }
                }
            }, defaultOpen: group.Key.StartsWith("materials/", StringComparison.Ordinal) || group.Key == "characters/parts");
        }
    }

    private void DrawDetail(IReadOnlyList<ResourceInfo2D> snapshot)
    {
        if (_selectedKey is null || snapshot.FirstOrDefault(r => string.Equals(r.Key, _selectedKey, StringComparison.Ordinal)) is not { } info)
        {
            Ui.Help("Select a resource on the left to inspect or load its definition.");
            return;
        }

        Ui.Header(info.Key);
        var isJsonSource = info.Source?.EndsWith(".json", StringComparison.OrdinalIgnoreCase) == true;
        ImGui.TextUnformatted($"Type: {info.Type.Name}");
        ImGui.TextUnformatted($"Origin: {(isJsonSource ? "JSON file" : "C# factory")} ({info.Source ?? "unknown"})");

        object? loaded = null;
        try
        {
            loaded = resources.Load(info.Key);
            _error = null;
        }
        catch (Exception ex) when (IsResourceError(ex))
        {
            _error = ex.Message;
        }

        if (_error is not null)
        {
            Ui.Problem(_error);
            return;
        }

        if (loaded is null) return;
        ImGui.Separator();
        DrawTypedSummary(loaded);

        if (CanExportJson(loaded))
        {
            ImGui.Separator();
            string json;
            try
            {
                json = JsonSerializer.Serialize(loaded, loaded.GetType(), JsonProfiles.Objects);
            }
            catch (Exception error) when (IsResourceError(error))
            {
                Ui.Problem(error.Message);
                return;
            }
            Ui.Button("Copy JSON", () =>
            {
                ImGui.SetClipboardText(json);
                _copiedNote = $"Copied {info.Key}.json to clipboard.";
            });
            if (_copiedNote is not null) Ui.Help(_copiedNote);
            ImGui.TextDisabled("JSON preview");
            ImGui.TextWrapped(json);
        }
    }

    private static bool IsResourceError(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException
            or ArgumentException or KeyNotFoundException or JsonException or NotSupportedException or FormatException;

    private static void DrawTypedSummary(object value)
    {
        switch (value)
        {
            case RenderMaterial2D render:
                if (render.FillColor is { } fill) Swatch("Fill", fill, render.Fill!);
                if (render.GradientEnd is { } grad) Swatch("Gradient end", ColorExtensions.FromHexRgb(grad), grad);
                if (render.Edge is { } edge) Swatch($"Outline ({edge.Width:0.###})", edge.Color, render.Outline!.Color!);
                if (render.StrokeWidth is { } stroke) ImGui.TextUnformatted($"Stroke width: {stroke:0.###}");
                break;

            case PhysicsMaterial2D physics:
                ImGui.TextUnformatted($"Friction: {physics.Friction:0.###}   Restitution: {physics.Restitution:0.###}");
                ImGui.TextUnformatted($"Density: {physics.Density:0.###}   Transfers motion: {physics.TransfersContactMotion}");
                break;

            case SurfaceMaterial surface:
                ImGui.TextUnformatted($"Physics preset: {surface.Physics}");
                ImGui.TextUnformatted($"Footstep cue: {surface.FootstepCue ?? "(none)"}   Impact cue: {surface.ImpactCue ?? "(none)"}");
                ImGui.TextUnformatted($"Blocks blades: {surface.BlocksBlades}   Wall-grippable: {surface.IsWallGrippable}");
                break;

            case CharacterPart part:
                var bounds = part.Bounds();
                ImGui.TextUnformatted($"Pieces: {part.Pieces.Length}   Bounds: ({bounds.Size.X:0.###} x {bounds.Size.Y:0.###})");
                if (part.Tip is { } tip) ImGui.TextUnformatted($"Tip: ({tip.X:0.###}, {tip.Y:0.###})");
                if (part.LaunchPoint is { } launchPoint) ImGui.TextUnformatted($"Launch point: ({launchPoint.X:0.###}, {launchPoint.Y:0.###})");
                var effectiveColliders = part.EffectiveColliders();
                if (effectiveColliders.Length > 0)
                {
                    ImGui.TextUnformatted("Colliders: " + string.Join(", ", effectiveColliders.Select(c =>
                        $"{c.Name} [0x{c.Collision.Bits:X}, {c.Shape.Kind}]")));
                }
                foreach (var piece in part.Pieces)
                {
                    if (piece.Material.FillColor is { } pieceFill)
                    {
                        ImGui.ColorButton("##" + piece.Name, ToVec4(pieceFill), ImGuiColorEditFlags.NoTooltip, new Vector2(14, 14) * Ui.Scale);
                        ImGui.SameLine();
                    }
                    var kind = piece switch
                    {
                        PartShape { Thickness: > 0 and var t } s => $"2D {s.Shape.Kind} extruded {t:0.###}",
                        PartShape s => $"2D {s.Shape.Kind} (flat)",
                        PartPath p => $"Path ({p.Points.Length} pts)",
                        PartSolid m => $"3D Mesh ({m.Solid.FaceCount} tris)",
                        _ => piece.GetType().Name
                    };
                    var role = !piece.Collision.IsEmpty ? $" [collision 0x{piece.Collision.Bits:X}]" : "";
                    ImGui.TextUnformatted($"{piece.Name}: {kind} @ layer {piece.Layer:0.###}{role}");
                }
                break;

            case Skeleton2D skeleton:
                ImGui.TextUnformatted($"Joints: {skeleton.Count}   Limbs: {skeleton.Limbs.Length}   Mounts: {skeleton.Mounts.Length}   Travel scale: {skeleton.TravelScale:0.##}");
                ImGui.TextWrapped("Mounts: " + string.Join(", ", skeleton.Mounts.Select(m => m.Name)));
                break;

            case SkeletonClip2D clip:
                ImGui.TextUnformatted($"Name: {clip.Name}   Duration: {clip.Duration:0.###}s   Loop: {clip.Loop}");
                ImGui.TextUnformatted($"Tracks — Joints: {clip.Joints.Length}, Limbs: {clip.Limbs.Length}, Mounts: {clip.Mounts.Length}, Markers: {clip.Markers.Length}");
                break;

            case EnemyType enemy:
                ImGui.TextUnformatted($"{enemy.Name} — HP: {enemy.Health}   Walk: {enemy.Control.WalkSpeed:0.##}   Range: {enemy.Control.Range:0.##}");
                DrawCombatantSummary(enemy.Character);
                break;

            case Combatant combatant:
                DrawCombatantSummary(combatant);
                break;

            case WeaponDefinition weapon:
                ImGui.TextUnformatted($"{weapon.Name} ({weapon.Style}) — Damage: {weapon.Damage}   Speed: {weapon.Speed:0.##}x");
                ImGui.TextUnformatted($"Tip: ({weapon.Tip.X:0.###}, {weapon.Tip.Y:0.###})   Part: {weapon.PartKey ?? "(procedural)"}");
                break;

            case SoundCue2D cue:
                ImGui.TextUnformatted($"Volume: {cue.Volume:0.##}   Pitch jitter: {cue.PitchJitter}");
                ImGui.TextWrapped("Stems: " + string.Join(", ", cue.Stems));
                break;
        }
    }

    private static void DrawCombatantSummary(Combatant combatant)
    {
        ImGui.TextUnformatted($"Height: {combatant.Height:0.##}   Body pieces: {combatant.Body.Length}   Worn: {combatant.Worn.Length}");
        ImGui.TextUnformatted($"Clips: {combatant.Roles.Count}   Actions: {combatant.Actions.Length}   Colliders: {combatant.Colliders.Length}");
        if (combatant.Worn.Length > 0)
            ImGui.TextWrapped("Worn slots: " + string.Join(", ", combatant.Worn.Select(w => w.Name)));
    }

    private static bool CanExportJson(object value) =>
        value is RenderMaterial2D or PhysicsMaterial2D or SurfaceMaterial or SpellTuning or Traversal
            or SoundCue2D or IndexedMesh3D or SkeletonClip2D;

    private static void Swatch(string label, Color4b color, string hex)
    {
        ImGui.ColorButton("##" + label, ToVec4(color), ImGuiColorEditFlags.NoTooltip, new Vector2(18, 18) * Ui.Scale);
        ImGui.SameLine();
        ImGui.TextUnformatted($"{label}: {hex}");
    }

    private static Vector4 ToVec4(Color4b c) => new(c.R / 255f, c.G / 255f, c.B / 255f, c.A / 255f);

    private static string CategoryOf(ResourceInfo2D info)
    {
        var first = info.Key.IndexOf('/');
        if (first < 0) return info.Key;
        var second = info.Key.IndexOf('/', first + 1);
        var prefix = second > 0 ? info.Key[..second] : info.Key[..first];
        return prefix is "materials/render" or "materials/physics" or "materials/surfaces"
            or "characters/parts" or "characters/meshes" or "characters/clips"
            or "characters/skeletons" or "characters/combatants" or "characters/enemies"
            or "audio/cues"
            ? prefix
            : info.Key[..first];
    }
}
