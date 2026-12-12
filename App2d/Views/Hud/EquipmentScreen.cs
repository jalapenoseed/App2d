using App2d.Animation;
using App2d.Core;
using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Cast.Skeletons;
using App2d.Core.Input;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Characters;
using App2d.EditorUi;
using App2d.Simulation.Player;
using App2d.Views.Hero;
using ImGuiNET;
using Microsoft.Xna.Framework.Graphics;
using System.Numerics;
using System.Runtime.InteropServices;
using Matrix = Microsoft.Xna.Framework.Matrix;

namespace App2d.Views.Hud;

/// <summary>The in-game paper doll. Its preview and item icons render the actual authored parts.</summary>
internal sealed class EquipmentScreen(Wardrobe wardrobe)
{
    private readonly record struct Cell(int X, int Y, int Index = 0, WardrobeSlot? Slot = null, string? Label = null);
    private readonly Dictionary<string, (RenderTarget2D Target, nint Id)> _icons = [];
    private readonly LayeredMesh _drawing = new(), _iconDrawing = new();
    private readonly List<Attachment> _dressed = [];
    private CharacterPose? _pose;
    private PointCharacterRenderer? _renderer;
    private RenderTarget2D? _preview;
    private nint _previewId;
    private Cell? _pressed, _hovered;
    private Cell _focus;
    private Cell? _pickedUp;
    private bool _usingGamepad;
    private Point _heldDirection;
    private double _nextMoveTime;
    private bool _dragging;
    private double _clock;
    private Vector2f _origin;
    private float _scale;
    private string? _message;

    private static readonly Color4b Panel = new(18, 24, 35), Stage = new(24, 33, 48), CellFill = new(29, 41, 58);
    private static readonly Color4b Border = new(59, 78, 98), Accent = new(126, 221, 197), Muted = new(147, 166, 185);
    private static readonly Color4b Gold = new(239, 204, 137), WrongSlot = new(230, 126, 114);
    private static readonly (WardrobeSlot Slot, string Label)[] LeftSlots =
    [
        (WardrobeSlot.Head, "Head"), (WardrobeSlot.Neck, "Neck"), (WardrobeSlot.Torso, "Torso"),
        (WardrobeSlot.Hips, "Hips"), (WardrobeSlot.Thighs, "Upper legs"), (WardrobeSlot.Shins, "Lower legs"),
        (WardrobeSlot.Robe, "Robe"),
    ];
    private static readonly (WardrobeSlot Slot, string Label)[] RightSlots =
    [
        (WardrobeSlot.Shoulders, "Shoulders"), (WardrobeSlot.UpperArms, "Upper arms"),
        (WardrobeSlot.Forearms, "Forearms"), (WardrobeSlot.Gloves, "Gloves"), (WardrobeSlot.Shoes, "Feet"),
    ];
    private static readonly Cell[] Cells = [.. Layout()];

    private static IEnumerable<Cell> Layout()
    {
        for (var i = 0; i < Wardrobe.Columns * Wardrobe.Rows; i++)
            yield return new(570 + i % Wardrobe.Columns * 74, 176 + i / Wardrobe.Columns * 74, Index: i);
        for (var i = 0; i < LeftSlots.Length; i++)
            yield return new(46, 120 + i * 64, Slot: LeftSlots[i].Slot, Label: LeftSlots[i].Label);
        for (var i = 0; i < RightSlots.Length; i++)
            yield return new(446, 120 + i * 64, Slot: RightSlots[i].Slot, Label: RightSlots[i].Label);
        yield return new(446, 504, Slot: WardrobeSlot.Cape, Label: "Cape");
        yield return new(46, 570, Slot: WardrobeSlot.LeftWeapon, Label: "Left weapon");
        yield return new(446, 570, Slot: WardrobeSlot.RightWeapon, Label: "Right weapon");
    }

    public bool IsOpen { get; private set; }
    public void Toggle(bool usingGamepad = false)
    {
        IsOpen = !IsOpen;
        _usingGamepad = usingGamepad;
        _focus = Cells[0];
        _pickedUp = _pressed = _hovered = null;
        _heldDirection = default;
        _dragging = false;
        _message = null;
    }

    public void UpdateGamepad(GamepadState2D pad, double now)
    {
        var direction = ReadDirection(pad);
        var moved = direction != Point.Empty && (direction != _heldDirection || now >= _nextMoveTime);
        if (moved)
        {
            _nextMoveTime = now + (direction == _heldDirection ? .11 : .35);
            MoveFocus(direction);
            _message = null;
        }
        _heldDirection = direction;
        if (!moved && !pad.WasPressed(GamepadButton2D.A | GamepadButton2D.B | GamepadButton2D.X)) return;
        _usingGamepad = true;
        _pressed = null;
        _dragging = false;

        if (pad.WasPressed(GamepadButton2D.B))
        {
            if (_pickedUp is null) Toggle();
            _pickedUp = null;
            _message = null;
        }
        else if (pad.WasPressed(GamepadButton2D.A))
        {
            _message = null;
            if (_pickedUp is { } from)
            {
                if (from == _focus || Transfer(from, _focus)) _pickedUp = null;
            }
            else if (Item(_focus) is not null)
            {
                _pickedUp = _focus;
            }
        }
        else if (_pickedUp is null && pad.WasPressed(GamepadButton2D.X) && Item(_focus) is { } item)
        {
            if (_focus.Slot is { } slot)
                _message = wardrobe.Unequip(slot) ? $"Returned {item.Name} to inventory." : "Inventory is full.";
            else if (wardrobe.Equip(_focus.Index))
                _message = $"Equipped {item.Name}.";
        }
    }

    private static Point ReadDirection(GamepadState2D pad)
    {
        if (pad.IsDown(GamepadButton2D.DPadLeft)) return new(-1, 0);
        if (pad.IsDown(GamepadButton2D.DPadRight)) return new(1, 0);
        if (pad.IsDown(GamepadButton2D.DPadUp)) return new(0, -1);
        if (pad.IsDown(GamepadButton2D.DPadDown)) return new(0, 1);
        var stick = pad.LeftStick;
        if (MathF.Abs(stick.X) > MathF.Abs(stick.Y))
            return MathF.Abs(stick.X) >= .5f ? new(Math.Sign(stick.X), 0) : default;
        return MathF.Abs(stick.Y) >= .5f ? new(0, -Math.Sign(stick.Y)) : default;
    }

    private void MoveFocus(Point direction)
    {
        // Up/down stays in the column. Left/right takes the closest row in the next column.
        var closest = _focus;
        var best = (int.MaxValue, int.MaxValue);
        foreach (var cell in Cells)
        {
            var dx = cell.X - _focus.X;
            var dy = cell.Y - _focus.Y;
            var forward = dx * direction.X + dy * direction.Y;
            if (forward <= 0 || (direction.Y != 0 && dx != 0)) continue;
            var distance = (forward, Math.Abs(dy));
            if (distance.CompareTo(best) >= 0) continue;
            best = distance;
            closest = cell;
        }
        _focus = closest;
    }
    /// <summary>
    /// Draws the paper doll and handles mouse and keyboard interaction.
    /// </summary>
    /// <returns>Whether a shortcut was consumed, including Escape when closing.</returns>
    public bool Draw(GraphicsDevice device, ImGuiHost gui, FrameTime time, bool canOpen)
    {
        var shortcut = false;
        if ((canOpen && ImGui.IsKeyPressed(ImGuiKey.F7, false)) || (IsOpen && ImGui.IsKeyPressed(ImGuiKey.Escape, false)))
        {
            Toggle();
            shortcut = true;
        }
        if (!IsOpen) return shortcut;

        var io = ImGui.GetIO();
        if (_usingGamepad && (ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right) ||
            (_pickedUp is null && io.MouseDelta != Vector2.Zero)))
        {
            _usingGamepad = false;
            _pickedUp = null;
            _message = null;
        }
        _scale = MathF.Min(Ui.Scale, MathF.Min((io.DisplaySize.X - 32) / 1080, (io.DisplaySize.Y - 32) / 700));
        var size = new Vector2f(1080, 700) * _scale;
        _origin = (new Vector2f(io.DisplaySize) - size) / 2;
        _clock += time.DeltaSeconds;
        PrepareImages(device, gui);

        ImGui.GetBackgroundDrawList().AddRectFilled(Vector2.Zero, io.DisplaySize, new Color4b(4, 8, 15, 195).PackedValue);
        ImGui.SetNextWindowPos(_origin.ToVector2(), ImGuiCond.Always);
        ImGui.SetNextWindowSize(size.ToVector2(), ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 14 * _scale);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Panel.PackedValue);
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoTitleBar |
                                        ImGuiWindowFlags.NoResize |
                                        ImGuiWindowFlags.NoMove |
                                        ImGuiWindowFlags.NoCollapse |
                                        ImGuiWindowFlags.NoSavedSettings |
                                        ImGuiWindowFlags.NoScrollbar |
                                        ImGuiWindowFlags.NoScrollWithMouse;
        ImGui.Begin("Equipment###PaperDoll", flags);
        var draw = ImGui.GetWindowDrawList();
        Text(draw, At(28, 19), "Equipment", 30, Color4b.White);
        ImGui.SetCursorScreenPos(At(937, 27).ToVector2());
        var closeLabel = _usingGamepad ? "Close [View]###equipment-close" : "Close [F7]###equipment-close";
        if (ImGui.Button(closeLabel, new Vector2(112, 32) * _scale))
        {
            Toggle();
            shortcut = true;
        }
        draw.AddLine(At(24, 83).ToVector2(), At(1056, 83).ToVector2(), Border.PackedValue);
        draw.AddRectFilled(At(24, 99).ToVector2(), At(528, 624).ToVector2(), Stage.PackedValue, 10 * _scale);
        draw.AddImage(_previewId, At(142, 151).ToVector2(), At(410, 551).ToVector2());
        draw.AddLine(At(170, 548).ToVector2(), At(383, 548).ToVector2(), Border.PackedValue, _scale);

        Text(draw, At(570, 111), "Inventory", 23, Color4b.White);
        _hovered = null;
        foreach (var cell in Cells) DrawCell(draw, cell);

        FinishDrag();
        draw.AddLine(At(24, 634).ToVector2(), At(1056, 634).ToVector2(), Border.PackedValue);
        var status = _message ?? "Drag gear to a slot or double-click to equip. Right-click to unequip.";
        if (_usingGamepad && _message is null)
        {
            var target = Item(_focus)?.Name ?? "Empty";
            if (_focus.Label is { } label) target = $"{label}  /  {target}";
            status = _pickedUp is { } source ? $"Holding {Item(source)?.Name}    |    {target}" : target;
        }
        Text(draw, At(28, 649), status, 14, Gold);
        var controls = !_usingGamepad ? "Game paused  /  View, F7 or Esc to return" : _pickedUp is null
            ? "D-pad / left stick  Move     A  Pick up     X  Equip / unequip     B / View  Close"
            : "D-pad / left stick  Move     A  Place or swap     B  Cancel     View  Close";
        Text(draw, At(28, 674), controls, 12, Muted);
        ImGui.End();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(2);
        return shortcut;
    }

    private Vector2f At(float x, float y) => _origin + new Vector2f(x, y) * _scale;
    private void Text(ImDrawListPtr draw, Vector2f position, string text, float size, Color4b color) =>
        draw.AddText(ImGui.GetFont(), size * _scale, position.ToVector2(), color.PackedValue, text);
    private WardrobeItem? Item(Cell cell) => cell.Slot is { } slot ? wardrobe.Equipped(slot) : wardrobe.Inventory[cell.Index];

    private void DrawCell(ImDrawListPtr draw, Cell cell)
    {
        var min = At(cell.X, cell.Y);
        var width = cell.Slot is null ? 66 : 46;
        var size = new Vector2f(width) * _scale;
        var max = min + size;
        var item = Item(cell);
        var mouse = ImGui.GetIO().MousePos;
        var bounds = new ScreenRectangle2D(min.X, min.Y, max.X, max.Y);
        var hovered = !_usingGamepad && bounds.Contains(mouse.X, mouse.Y);
        if (hovered)
        {
            _hovered = cell;
            _focus = cell;
        }
        var edge = hovered ? Accent : Border;
        var carrying = _dragging ? _pressed : _pickedUp;
        if (carrying is { } source && Item(source) is { } dragged && cell.Slot is { } targetSlot)
            edge = dragged.Fits(targetSlot) ? Accent : WrongSlot;
        var screenMin = min.ToVector2();
        var screenMax = max.ToVector2();
        draw.AddRectFilled(screenMin, screenMax, CellFill.PackedValue, 7 * _scale);
        draw.AddRect(screenMin, screenMax, edge.PackedValue, 7 * _scale, ImDrawFlags.None, (hovered || _dragging ? 2 : 1) * _scale);
        if (_usingGamepad && _focus == cell)
        {
            var margin = new Vector2f(2 * _scale);
            draw.AddRect((min - margin).ToVector2(), (max + margin).ToVector2(), Gold.PackedValue, 8 * _scale, ImDrawFlags.None, 3 * _scale);
        }
        if (item is not null)
        {
            var pad = new Vector2f(7) * _scale;
            draw.AddImage(_icons[item.Id].Id, (min + pad).ToVector2(), (max - pad).ToVector2(), Vector2.Zero, Vector2.One,
                new Color4b(255, 255, 255, carrying == cell ? 85 : 255).PackedValue);
        }
        else if (cell.Slot is not null)
        {
            var empty = cell.Slot is WardrobeSlot.LeftWeapon or WardrobeSlot.RightWeapon ? "Punch" : "Empty";
            Text(draw, min + new Vector2f(7, (width - 14) / 2) * _scale, empty, 14, Muted);
        }
        if (cell.Label is { } label) Text(draw, min - new Vector2f(0, 18) * _scale, label, 13, Gold);

        ImGui.SetCursorScreenPos(screenMin);
        ImGui.InvisibleButton(cell.Slot is { } slot ? $"equipped-{slot}" : $"inventory-{cell.Index}", size.ToVector2());
        if (hovered && item is not null && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) _pressed = cell;
        if (hovered && item is not null && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
        {
            if (cell.Slot is { } equipped) wardrobe.Unequip(equipped);
            else wardrobe.Equip(cell.Index);
            _pressed = null;
        }
        if (hovered && cell.Slot is { } worn && ImGui.IsMouseClicked(ImGuiMouseButton.Right) && wardrobe.Unequip(worn))
        {
            _message = "Returned to inventory.";
        }
        if (hovered && !_dragging && item is not null)
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted(item.Name);
            ImGui.EndTooltip();
        }
    }

    private void FinishDrag()
    {
        if (_pressed is { } pressed)
        {
            if (ImGui.IsMouseDragging(ImGuiMouseButton.Left, 4))
                _dragging = true;

            if (Item(pressed) is { } item)
            {
                var mouse = new Vector2f(ImGui.GetIO().MousePos);
                var halfSize = new Vector2f(64) * _scale / 2;
                ImGui.GetForegroundDrawList().AddImage(_icons[item.Id].Id, (mouse - halfSize).ToVector2(), (mouse + halfSize).ToVector2());
                if (ImGui.IsMouseReleased(ImGuiMouseButton.Left) && _hovered is { } target && target != pressed)
                {
                    Transfer(pressed, target);
                }
            }
        }
        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            _pressed = null;
            _dragging = false;
        }
    }

    private bool Transfer(Cell source, Cell target)
    {
        var changed = target.Slot is { } slot
            ? source.Slot is { } from ? wardrobe.SwapEquipped(from, slot) : wardrobe.Equip(source.Index, slot)
            : source.Slot is { } worn ? wardrobe.Unequip(worn, target.Index) : wardrobe.Move(source.Index, target.Index);
        _message = changed ? "Loadout updated." : "That item belongs in a different slot.";
        return changed;
    }

    private void PrepareImages(GraphicsDevice device, ImGuiHost gui)
    {
        foreach (var item in wardrobe.Items)
        {
            if (_icons.ContainsKey(item.Id)) continue;
            var target = RenderCapture2D.CreateTarget(device, 112, 112);
            _iconDrawing.Clear();
            AttachmentPainter.Paint(_iconDrawing, CharacterPose.Rest(Wardrobe.IconSkeleton).Posed, item.Icon);
            RenderIcon(device, target);
            _icons.Add(item.Id, (target, gui.Register(target)));
        }
        var width = Math.Max(1, (int)(268 * _scale));
        var height = Math.Max(1, (int)(400 * _scale));
        if (_preview is null || _preview.Width != width || _preview.Height != height)
        {
            if (_preview is not null)
            {
                gui.Unregister(_previewId);
                _preview.Dispose();
            }
            _preview = RenderCapture2D.CreateTarget(device, width, height);
            _previewId = gui.Register(_preview);
        }
        RenderPreview(device, _preview);
    }

    internal void RenderPreview(GraphicsDevice device, RenderTarget2D target)
    {
        var moves = wardrobe.Moves;
        var idle = moves[HeroMoves.Idle];
        var leftShield = wardrobe.Equipped(WardrobeSlot.LeftWeapon)?.Weapon is { } lw && WeaponCatalog.Get(lw.Kind).Style == SwingStyle.Shield
            ? HeldShield.RestOverlay(PersonSkeleton.LeftGrip) : (PoseOverlay?)null;
        var rightShield = wardrobe.Equipped(WardrobeSlot.RightWeapon)?.Weapon is { } rw && WeaponCatalog.Get(rw.Kind).Style == SwingStyle.Shield
            ? HeldShield.RestOverlay(PersonSkeleton.RightGrip) : (PoseOverlay?)null;
        var pose = (_pose ??= CharacterPose.Rest(moves.Skeleton))
            .Resample(idle, _clock, repeat: true, overlays: [leftShield, rightShield])
            .SetAttachmentState(PersonFace.Slot, PersonFace.Default);
        pose.Clock = _clock;
        _drawing.Clear();
        wardrobe.Dress(_dressed, pose, idle, (float)(_clock % idle.Duration), WeaponId.None);
        AttachmentPainter.Paint(_drawing, pose.Posed, CollectionsMarshal.AsSpan(_dressed), (float)_clock);

        // Use the body at rest and leave room above it for gear. Keep the floor fixed through changes of outfit and pose.
        var ppu = target.Height * .74f / moves.Hero.Height;
        var anchor = new Vector2f(target.Width * .5f, target.Height * .97f);
        RenderDrawing(device, target, _drawing, anchor, ppu);
    }

    private void RenderIcon(GraphicsDevice device, RenderTarget2D target)
    {
        var min = _iconDrawing.Min;
        var max = _iconDrawing.Max;
        var ppu = MathF.Min(target.Width / MathF.Max(.01f, max.X - min.X), target.Height / MathF.Max(.01f, max.Y - min.Y)) * .76f;
        var anchor = new Vector2f(target.Width / 2f - (min.X + max.X) / 2 * ppu, target.Height / 2f + (min.Y + max.Y) / 2 * ppu);
        RenderDrawing(device, target, _iconDrawing, anchor, ppu);
    }

    private void RenderDrawing(GraphicsDevice device, RenderTarget2D target, LayeredMesh drawing, Vector2f anchor, float ppu)
    {
        _renderer ??= new(device);
        using var bound = device.UseRenderTarget(target, Color4b.Transparent);
        _renderer.DrawActor(drawing, LayeredMeshRenderer.Projection(target.Width, target.Height, anchor, ppu), Matrix.Identity);
    }

    public void ReleaseDevice(ImGuiHost? gui)
    {
        if (_preview is not null) gui?.Unregister(_previewId);
        _preview?.Dispose();
        _preview = null;
        foreach (var (target, id) in _icons.Values)
        {
            gui?.Unregister(id);
            target.Dispose();
        }
        _icons.Clear();
        _renderer?.Dispose();
        _renderer = null;
    }
}
