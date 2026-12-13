# App2d

A 2D engine library and a side-scroller that shows it in action.

| Project | What it is |
| --- | --- |
| `App2d.Core` | The library: math, geometry, curves, collision, physics, tiles, skeletons and animation, rendering, audio, input, and the window host. |
| `App2d` | The game. A side-scroller built on Core. |
| `App2d.EditorUi` | Shared Dear ImGui host and controls for the in-game editor, equipment screen, standalone demos, and ImageLab. |
| `App2d.Demos` | Standalone Person demo for trying animation clips, upper-body overlays, and body proportions. |
| `App2d.Tests` | Tests for Core and the game. |
| `App2d.Analyzers*` | Roslyn analyzers that keep geometry construction and vector use consistent. |

Browse the [Core geometry catalog](App2d.Core/Geometry/README.md) for the available shapes, curves and operations.

## Running

```powershell
dotnet run --project App2d
```

plays the campaign from the saved game. To play one level on its own, without saving:

```powershell
dotnet run --project App2d -- --level cavern
```

`A`/`D` move, `Space` jumps, `Shift` dashes, hold `R` to heal, and `P` pauses.
Use the left weapon with `F`, left click, or `LT`. Use the right weapon with `Q`, right click, or `RT`. Either bumper dashes in the usual movement or facing direction.
The hero starts with a sword and shell shield. With a bow equipped, hold its button through the draw to fire one arrow, then release to ready the next. Each shot costs 30 energy. An empty hand punches.
The sword and falchion share a three-cut combo, the spear and short spear share a thrust, and the bearded axe and war hammer share an overhead swing. The weapon catalog sets each item's art, reach, damage and swing speed.
Tap `C` or gamepad `X` for Energy Blast. Stand still for 0.6 seconds to launch a lightning orb in the direction you face. Tap `V` or gamepad `Y` for Sticky Blast. After a 0.35-second cast, it launches an ember that sticks on an unblocked enemy hit and explodes 1.5 seconds later. Hold `R` or gamepad `B` for one second to heal 20% of maximum health. Each completed cast costs 30 energy. Moving, using a weapon, or taking damage interrupts the cast and preserves the energy.
Open or close equipment with `View` or `F7`. Drag a weapon to either slot, drag between slots to swap them, or right-click to unequip.
The wizard robe and crimson cape are in the starting inventory and fit over plate armor. The wizard hat swaps with your helmet in the Head slot. Double-click any inventory item to equip it.
On a controller, move between slots with the D-pad or left stick. Press `A` to pick up an item, then `A` on its destination to place or swap it. `X` quick-equips an inventory item or unequips a worn item. `B` cancels a pickup or closes equipment.
Tools: `F1` level editor, `F2` map list (levels with several maps), `F3` jump arcs, `F5` debug panel, `F6` resource browser, `F7` equipment.

## The game

The game shares the five top-level namespaces below. Files import subfolder namespaces such as `App2d.Simulation.Level` as needed.

| Folder | What is in it |
| --- | --- |
| `Simulation` | `World` and everything it steps: the player, enemies, combat and the level. No drawing, no sound, no files. |
| `Cast` | Who is in the game: the hero and every enemy type, as data. |
| `Views` | Everything that draws the world and plays its sounds. |
| `Levels` | Reading and writing level files. |
| `Editor` | The in-game level editor and debug windows. |

`SideScrollerGame` owns what lasts for the whole run (sound, music, the save file, the tool windows) and one
`LevelSession` at a time. A `LevelSession` is one level in play: a `World` plus its views. The game restarts a level or
moves to the next by replacing the session.

Each tick the game calls `World.Step(command)`. What happened in that tick is in `World.Events`; the views read the
level, the player and the enemies directly and react to those events.

### Adding a level

A level is a folder under `Assets/Static/levels` with a `world.json`, its map databases and its objects.
`world.json` names the level, gives the text of its briefing and cleared screens, its camera zoom and backdrop.
`zones.json` beside it names regions of the level and what the player is told to do in each.
List the folder in `Assets/Static/levels/campaign.json` to put it in the campaign. Paint tiles and place things with `F1`.

### Adding an enemy

Write its `EnemyType` factory in `Cast` and register its key and factory in `Roster.EnemyDefinitions`.
Levels place it by that key and the level editor lists it.

### Game resources

`GameResources.Shared.Get<T>(name)` returns the shared definition for a typed resource key. Render, physics and surface
materials, meshes, clips, sound cues and gameplay tuning support JSON under `Assets/Static`. Skeletons, character parts,
combatants, enemies and weapons use C# factories. Before starting a session the game discovers and validates its catalog,
including surface material references and sound cue stems. Duplicate definitions report the key and its sources.
`GameResources` declares the required `gameplay/player-spells.json` and `materials/render/falchion/blade.json` files.
When adding a file to a folder shared by several kinds, such as `gameplay`, declare its type with `RequireFile<T>(name)`
in the catalog setup. A successful load is cached for the life of the catalog.

For example, the falchion is registered as a mount-independent `CharacterPart` (`weapons/falchion`) in
[FalchionAssets.cs](App2d/Cast/FalchionAssets.cs) using 2D shapes with extrusion `Thickness`, and pulls its blade
`RenderMaterial2D` from [blade.json](Assets/Static/materials/render/falchion/blade.json). Each hand or inventory icon
binds that shared part to its own mount.

Level objects save a named material as `materialKey`. Loading resolves the key to a shared definition in the catalog.
An object with its own inline `material` saves that definition directly.

### Drawing shapes with effects

`renderer.Draw(shape, material, localToWorld)` draws a flat shape. Pass an ordered array of effects as the fourth
argument to decorate or deform it. Keep that array with the artwork so repeated draws share the prepared geometry.
Character `PartShape`, `MountedShape`, and `SkinnedShape` accept the same array through `Effects`.

```csharp
ImmutableArray<RenderEffect2D> hide = [
    new EllipticalSpotsEffect("#765033", Seed: 17, Count: 3, Radii: new(.04f, .03f))
];
renderer.Draw(torso, yellowMaterial, localToWorld, hide);
```

A `MarkingEffect2D.Prepare` callback appends colored shapes in rest coordinates. The painter clips them to the
surface and caches the cuts for that shape, effect array, and tessellation detail. A `VertexEffect2D.Deform`
callback receives a surface vertex and frame time in seconds and returns its new position. Effects run in list order
within each stage. Markings follow their parent triangles and the outline follows the displaced boundary.
`WaveEffect2D` moves existing vertices, so the geometry needs vertices wherever you want it to bend.

## Tests

```powershell
dotnet test App2d.Tests
```

`GameSmokeTests` boots the real game without a window, plays the start of the campaign from scripted keys and draws it.
Set `APP2D_SMOKE_DIR` to a folder to keep the frames as PNGs and a trace of the run; the run is deterministic, so two
builds can be compared file for file.
