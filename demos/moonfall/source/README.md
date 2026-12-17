# Rebuilding Moonfall

Open [the bundled game](../index.html) directly for offline play. To edit the demo, run these commands from this directory with Node.js 22 or later and npm. The first install downloads the locked build tools and their platform binaries.

```sh
npm ci
npm test
npm run build
```

The build replaces `../index.html` with one file containing the game, sheets, icons, fonts and font notices. It prints the byte count and SHA-256 digest. Commit the rebuilt page alongside any edits. Run the build on a host supported by both esbuild and @napi-rs/canvas, with optional npm dependencies enabled. The checked-in version was built with Node.js 24.3.0 on Windows x64.

## Change a spell

1. Choose the spell ID in `score.mjs`. The list sets the order, palette and timing. Times are in seconds. The arena uses the exported `book` and advances gameplay through `Arena.tick`.
2. Adjust damage, targeting or status effects in `arena.mjs`. Keep the indexed cooldowns and tooltip text aligned with the list. The trial and practice share this simulation.
3. Change live drawing in `livefx.mjs`, `wonders.mjs` or `basics.mjs`. The shared Spellworks primitives live in `engine/`. Six effects use paired front and back frames from `fxplates/`. If you repack a sheet, update its rectangles in `livefx.mjs` with it.
4. Match sound cues in `arenaSound.mjs`. If the order changes, update the WebP data URLs in `arenaIcons.json` and check the hotkeys in `game.mjs`.

## Scene and checks

- `field.mjs` composites the 1280 × 560 arena. The two sky backgrounds and character sheets are in `art/` and `motion/`. Their frame dimensions and anchors are in `meta.mjs` and `motion/meta.json`. These are exported inputs, so the build needs no App2d installation.
- `moon.html` defines the interface and responsive layout. `game.mjs` handles input, retargeting, the HUD and the 60 Hz game loop. `build.mjs` embeds the assets and includes both SIL Open Font License notices from `fonts/`.
- `tests.mjs` exercises all 15 spells at three simulation rates, shattering, reflection, overlapping control effects, the trial outcomes and a headless drawing pass. For a browser check, cast Winterglass followed immediately by Bellfall in Practice. Look for the shatter label, listen for the bell, then pause and restart the trial.
