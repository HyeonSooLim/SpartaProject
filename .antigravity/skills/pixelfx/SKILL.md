---
name: pixelfx
description: Make pixel art effects and sprite animations in code with the pixelfx library (pinned at Tools/pixelfx), export transparent PNG+JSON sprite sheets, and import them into Unity prefabs via Tools/pixelfx-render.ps1 and Tools/PixelFX/. Use when creating, customizing, rendering, or importing pixel art VFX in this project.
license: MIT
compatibility: Node 18 or newer. ffmpeg is optional (GIF and MP4 previews).
---

# pixelfx (SpartaProject Integration)

> **Project Rules**
> - **Pinned checkout**: `Tools/pixelfx` (`v0.3.1`, commit `5294518ce7c72e48b6100a744596e0acf57f2826`, see `Tools/pixelfx/PINNED_VERSION.txt`).
> - **Do NOT use Patch Pixel font**: Never copy, bundle, or reference `Tools/pixelfx/gallery/fonts/PatchPixel-Regular.woff2` anywhere in `Assets/` (excluded from MIT license; see `THIRD_PARTY_NOTICES.md`).
> - **Render → Unity workflow**:
>   1. Render sprite sheet (PNG + JSON):
>      `powershell -ExecutionPolicy Bypass -File Tools/pixelfx-render.ps1 -Effect <category/name>`
>      (Outputs to `Assets/AddressableResources/VFX/PixelFX/<safeName>/`).
>   2. In Unity Editor: run `Tools/PixelFX/Render & Import Effect...` or `Tools/PixelFX/Import Existing Sheet (PNG+JSON)...`, or call `SpartaGame.Editor.PixelFxImporter.ImportSheetToPrefab(pngAssetPath, jsonAssetPath, targetPrefabPath)` to configure `Point` / `Uncompressed` texture import, slice sprites from Aseprite JSON (`meta.pixelfx.pivot` & `duration`), and wire `SpriteRenderer` + `SpriteSheetEffectPlayer` + `AttackEffectActor` into the target prefab.

Pixel art effects as code. Each effect is one file, `Tools/pixelfx/src/fx/<category>/<name>.js`, that draws into two buffers: **color** (pixels: opaque, dithered or truly translucent) and **light** (additive glow). No images, so an effect can be played live, recolored, mirrored, reseeded and rendered to a sprite sheet for Unity.

The method is Hugo Duprez's ([How to make (good) pixel art effects with Claude](https://www.spritefusion.com/blog/how-to-make-good-pixel-art-effects-with-claude)): code is clay, trust your eyes, feed your references. One-shot prompts make mediocre effects. Drafts you render, look at and refine make good ones.

## Before anything

1. Work from the pinned checkout at `Tools/pixelfx` (Node 18+ required).
2. Check it runs: `node Tools/pixelfx/tools/render.mjs fire/torch` writes `Tools/pixelfx/records/fire/torch/contact.png`. Open that PNG with your image-reading tool. That contact sheet is how you see every effect from now on.

## 1. Look for an existing effect first

`node Tools/pixelfx/tools/list.mjs <words>` searches ids, names, tags and descriptions (`node Tools/pixelfx/tools/list.mjs frost`, `node Tools/pixelfx/tools/list.mjs slash loop`). `Tools/pixelfx/docs/CATALOG.md` lists everything by category. Render the candidates and look at them before choosing. Most requests are an existing effect with different options:

- `palette`: the main ramp, dark to bright, as hex strings. Any `PAL` ramp in `Tools/pixelfx/src/core/color.js` (`fire`, `ember`, `lava`, `smoke`, `dust`, `ice`, `water`, `electric`, `volt`, `poison`, `holy`, `heal`, `arcane`, `shadow`, `blood`, `earth`, `stone`, `gold`, `leaf`, `wood`, `metal`, `bone`, `neon`, `cyber`, `matrix`, `candy`, `night`) or your own.
- `seed` for a different but equivalent take; `flip` to face left; `angle` to rotate; `light` (0..1+) for glow strength; plus each effect's own knobs in its `meta.options` (`size`, `count`, `radius`, `text`, `height`...).
- Try options without editing code: `node Tools/pixelfx/tools/render.mjs fire/torch --opts '{"palette":["#102","#215","#43a","#8cf","#fff"]}'`.

## 2. Export sprite sheets for Unity

Always render with transparent background for Unity sprite sheets (`--bg none --sheet`):

```powershell
powershell -ExecutionPolicy Bypass -File Tools/pixelfx-render.ps1 -Effect melee/slash
```

What the Unity Importer (`PixelFxImporter`) configures automatically:
- `TextureImporterType.Sprite`, `SpriteImportMode.Multiple`, `FilterMode.Point`, `TextureImporterCompression.Uncompressed`, `mipmapEnabled = false`
- Slices frames using exact coordinates from JSON `frames` and sets normalized pivot from `meta.pixelfx.pivot` (`x / w`, `1 - y / h`)
- Saves frame sprites & durations (`duration / 1000f`) into `SpriteSheetEffectPlayer` alongside `AttackEffectActor` so `GameObjectPool` plays and recycles the effect with zero runtime GC.

## 3. Make a new effect (Draft → Render → Look → Refine)

Read `Tools/pixelfx/docs/AUTHORING.md` first: it is the contract (meta, `draw(p, t, o)` for pure effects or `create(o)` for simulated ones, local coordinates, seamless loops, ending empty), the toolkit, the painter API and the quality bar.

1. **Say it in one line** with art direction: what it is, how it moves, its palette, its timing.
2. **Find references** in the library (`node Tools/pixelfx/tools/list.mjs <words>`) and read the two or three closest effect files.
3. **Draft.** `node Tools/pixelfx/tools/new.mjs <category>/<name>` (add `--loop` for a loop). Write 3 to 5 genuinely different drafts when direction is open and look at every contact sheet (`Tools/pixelfx/records/<id>/contact.png`) before choosing.
4. **Look, judge, fix.** Render, inspect `contact.png`, fix the worst thing, render again (minimum 3 rounds). `--all` shows every frame.
5. **Act it out** if a character is involved (`export const act` + `node Tools/pixelfx/tools/act.mjs <id>`).
6. **Check.** `node Tools/pixelfx/tools/check.mjs <id>` catches out-of-bounds drawing, non-empty endings, loop seams, unseeded randomness, and slow frames. Delete drafts you didn't keep.

### Visual Troubleshooting Checklist

| You see | Fix |
| :--- | :--- |
| Reads as mush at 1x | Fewer colors, clear silhouette, one focal point, bigger shapes |
| Speckle / lone noise pixels | Threshold noise less, quantize with `at()`, no noise on small shapes |
| Floaty, no punch | Fast in, slow out (`ease.outQuart`/`outExpo`), 1-2 frame white hero frame, shorter total time |
| Stiff or mechanical | Vary every particle (size, speed, delay, life), add secondary sparks/smoke/debris |
| Washed out | Less glow (`k` 0.2 to 0.5), darker edge steps, reserve white for hottest core only |
| Flat | Directional light: brighter top-left, darker bottom-right; darker ramp step at base |
| Smooth gradients | Hard ramp steps in color; softness only in light and translucent smoke |
| Checkerboard smoke | Use `SMOKE`, `VAPOUR`, `DUST` particles or `p.disc` |
| Loop seam | `cycle`, `loopNoise(phase)`, whole-cell `tileNoise` scrolls, `sin(phase * TAU * n)` |
| One-shot pops off | Shrink, dither out, or fall away before `t = duration` |

Directional effects face right, ground effects stand on `y = 0`, and nothing uses `Math.random()`. Generic motifs are fine; never recreate a specific game's sprites, characters or logos.
