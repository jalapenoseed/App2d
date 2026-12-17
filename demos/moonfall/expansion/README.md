# Moonfall expansion effects

![Twelve proposed spells and their frame counts](Preview.jpg)

Try all twelve in [Moonfall](../README.md). Each spell has two transparent sheets, one behind the actor and one in front. The 708 paired frames contain the effect alone, so the actor can move, turn and react independently.

These assets accompany a gameplay proposal. They sit outside the campaign asset tree and add no runtime cost to the game. A good first test is Bellfall over a stationary target, followed by Abyssal Haul on a moving one.

## How to draw a spell

1. Read a spell from [manifest.json](manifest.json). Resolve `back` and `front` relative to this directory. Both files are straight-alpha RGBA PNGs. App2d premultiplies at upload. Avoid a second premultiply.
2. Start the clock at windup. All times are seconds. Stop drawing at `duration`. Select the same zero-based frame in both sheets with `floor(elapsed * frames / duration)`. For a still, use `peak`. The first few cells can be clear while the caster winds up.
3. Read the square at column `frame % 6` and row `floor(frame / 6)`, from the top left. Multiply each index by `cell` for pixel coordinates. The clear cell borders help protect against filtering bleed.
4. Place `anchor` at the chosen point. Its values are fractions of a cell measured from the top left. Use the caster's feet for `caster`, the moving target's feet for `victim`, or the locked floor point for `ground`. Mirror around that point when facing left. Draw the back sheet, then the actors, then the front sheet with normal alpha blending.
5. Match `size` to the side of the square in world units. The suggested scale is two arena pixels per world unit. Keep both layers aligned if you tune it.

## Trying a sheet in App2d

With the Spellworks view installed, copy the selected pair under `Assets/Static/effects/spellworks/expansion/`. The following snippet illustrates the placement math in an App2d view. Use the same helper for each layer in its own render pass. Load once through the level texture cache.

```csharp
// Bellfall, one layer. Use "expansion/toll-front" for the foreground pass.
var back = Spellworks.Clip.Load(textures, "expansion/toll-back", 60, 210f, .5f);

// The clip helper already handles anchor X. World Y points up.
if (elapsed >= 0f && elapsed < 3.44f)
{
    var center = groundPoint + new Vector2f(0f, (.831f - .5f) * 210f);
    back?.Draw(renderer, center, elapsed / 3.44f, mirror);
}
```

The manifest's `cast`, `impact` and `release` describe visual phases. Its `events` list gives the browser prototype's gameplay cues as pairs of time and name. The simulation should confirm each hit, block, drain, heal or displacement. For example, Gilt Reversal starts blocking at 0.43 seconds, before its shield reaches full brightness.

## What remains live

The sheets cover local effects. Draw the caster's charge, long-distance trails, guided shots, spectral doubles and actor movement in the game. Each manifest entry has a `note` explaining that spell's handoff. The Moon Thief sheet uses a local sky mark so its bounce works independently of the level backdrop.

The largest texture is 1476 × 2952 pixels. Decoding all 24 layers at once requires about 253 MiB for one set of RGBA pixels before any GPU copies. Load only the equipped spells. Targets limited to 2048 pixels per texture need smaller pages.
