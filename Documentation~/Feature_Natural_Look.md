# Natural Look: Variation, Cushions, and Distance Fade

## Goal
Make a dense carpet of short grass look natural up close and calm far away: no stripes, no flat colour, no shimmering pixels in the distance. These features are not in GrassFlow. With default property values the shader and the compute kernels behave like GrassFlow.

## Per-Blade Randomness From the Blade Id
- Problem: `hash12` of the blade position returned nearly equal values for blades a few centimetres apart. At spacings below about 5 cm, jitter, height and facing lined up and the grass showed stripes, like brush strokes.
- Fix: a PCG integer hash of the blade id, with one channel per property (jitter X and Z, height, facing, wind phase, stiffness, density keep, far keep).
- The per-blade colour noise in `Grass.shader` uses the same PCG hash on the bit pattern of the root position.

## Cushions
- fBm noise rarely leaves the middle of its range, so `heightFactor` alone gives heights that barely vary.
- `cushionSpread` (GrassRenderer) above 0 maps the band `0.5 ± cushionSpread` to the full range with `smoothstep`. The result is rounded cushions with hollows between them. `heightFactor` then sets the hollow height as a share of the cushion top.
- `_CushionTop` and `_CreviceShade` (material) darken blades shorter than the cushion top, so hollows read as shade. Set `_CushionTop` to the tallest blade height.

## Soft Patch Edges
- With a density map, a blade survives where the density is above its own random threshold, and survivors get shorter toward the edge (down to 35% of their height at zero density). A patch fades into bare ground instead of ending in a wall.
- Blades with zero height are skipped in `CSCull`.

## One-Surface Lighting
- `_NormalUp` blends blade normals toward world up. Neighbouring blades get nearly the same lighting, so a dense carpet does not flicker blade by blade.

## Distance Detail Fade
- Problem: a few metres away a blade is thinner than a pixel, and every difference between neighbouring blades (colour noise, root-to-tip gradient, root shade, translucency, specular, facing) turns into shimmering pixel noise. This is aliasing.
- Between `_DetailFadeStart` and `_DetailFadeEnd` (metres from the camera) each blade drifts to the average blade colour and root shade, its normal turns straight up, it is lit with plain Lambert like the ground, and translucency and specular go to zero.
- Pair it with a ground layer under the grass that has the same average colour as the grass. Then a blade and the gap next to it look the same on screen, and the far carpet reads as one even surface.

## Colour Patches
- `_PatchFrequency`, `_PatchDry`, `_PatchShade`: smooth world-space value noise in two octaves turned against each other, so patch edges do not follow the axes.
- Patches are a metre or more across: darker green on one side of the noise, dry (`_DryColor`) on the other. Neighbouring blades share the colour, so the patches stay visible far away and never shimmer.

## Sun-Bleached Patches
- `_BleachColor`, `_BleachAmount`, `_BleachFrequency`, `_BleachCover`: a second noise layer of pale straw patches. `_BleachCover` is the share of ground that is bleached.
- Tips bleach more than roots, and each blade by its own amount. Far blades take the average over the blade.

## Per-Blade Lightness
- `_BladeLightness`: each near blade is a little lighter or darker than its neighbours. It fades out together with the rest of the blade detail.

## Fixes
- Without a density map `CSMain` still declares `_DensityMap`. Unity skips a kernel with an unbound texture, so no grass was generated. A white placeholder is bound now.
- With occlusion culling off `CSCull` still declares `_HiZTexture`. A black placeholder is bound so the kernel runs and grass is drawn.
- `GrassRenderer.CushionFloor` gets and sets `heightFactor` at runtime and rebuilds the carpet on the next frame, for in-game tuning.

## Example Values
Tuned for short desert grass about 15 cm tall, one blade every 2.5 cm, viewed from a walking first-person camera.

| Setting | Value |
|---|---|
| `minGrassHeight`, `maxGrassHeight` | 0.135, 0.172 |
| `heightScale`, `heightFactor`, `cushionSpread` | 0.9, 0.209, 0.12 |
| `densityThreshold` | 0.05 |
| `_BladeWidth`, `_BladeBend` | 0.012, 0.5 |
| `_RootColor`, `_MidColor`, `_TipColor` | (0.31, 0.37, 0.08), (0.42, 0.47, 0.12), (0.52, 0.56, 0.17) |
| `_DryColor`, `_DryAmount`, `_ColorNoiseStrength` | (0.45, 0.4, 0.18), 0.108, 0.302 |
| `_BladeLightness`, `_AmbientOcclusionStrength` | 0.109, 0.168 |
| `_CushionTop`, `_CreviceShade`, `_NormalUp` | 0.172, 0.723, 0.6 |
| `_DetailFadeStart`, `_DetailFadeEnd` | 3.3, 12.3 |
| `_PatchFrequency`, `_PatchDry`, `_PatchShade` | 0.31, 0.361, 0.667 |
| `_BleachColor`, `_BleachAmount`, `_BleachFrequency`, `_BleachCover` | (0.64, 0.6, 0.34), 0.373, 0.408, 0.359 |
| `_Translucency`, `_SpecularStrength` | 0.15, 0.03 |
| `_WindGustStrength`, `_WindFlutterStrength` | 0.025, 0 |
| FloraWind: Gust Frequency, Gust Speed, Direction Degrees | 0.052, 0.66 m/s, 90 |

The ground under the grass uses a terrain layer tinted to the average grass colour, (0.42, 0.47, 0.12).

## Files
- [Runtime/Grass/Shaders/Grass.shader](../Runtime/Grass/Shaders/Grass.shader)
- [Runtime/Grass/Shaders/GrassCompute.compute](../Runtime/Grass/Shaders/GrassCompute.compute)
- [Runtime/Grass/GrassRenderer.cs](../Runtime/Grass/GrassRenderer.cs)
