# Changelog

## [Unreleased]

### Added
- Shared foliage shading in `Runtime/Common/Shaders`: `FloraFoliageLighting.hlsl` (wrapped sun, soft shadows, sky light, small highlight, light through thin leaves, grass colour patches), `FloraDetailFade.hlsl` and `FloraFoliageDepth.hlsl` (shadow caster position, depth-normals). Every plant type lights itself with them; `Flora/Bush` already does, unchanged on screen.
- `BushShape`: leaf stalks, rounder leaves, narrower young leaves; leaves are turned apart when the tuft is built so they never pass through each other. `Flora/Bush`: pale stripes in bunches, a coloured underside and a pearly sheen.
- Dense domes of fine blades on `FloraBushes`: `BushShape.outward`, `crown`, `arch`, `rise` (blades rise like a sheaf and come down to their tips from above), `sweep` (blades curve sideways) and `litter` (old blades on the ground). Far tufts draw fewer, wider blades through the shared `FloraLod.hlsl`, dropped in an order that keeps the whole tuft (`_LodFullDetailEnd`, `_LodLeastDetailStart`, `_LodLeastShare`); a detail level may hold only part of the blades (`BushLevel.keep`). In `Flora/Bush`, each tuft its own irregular shape: lean, lobes, flat top and lodged blades (`_TuftLean`, `_TuftLobes`, `_TuftFlatTop`, `_LodgedShare`). All off by default: existing tufts are unchanged.
- Grass tufts on `FloraBushes`: `BushShape.spikes` (flower spikes on bare stems above the leaves, swaying more), `BushShape.untangle` (off for hundreds of thin blades), `FloraBushes.Levels` (rows, columns, kept leaves, width and spikes per detail level), and in `Flora/Bush` old grey blades (`_DeadShare`, `_DeadColor`), a spike colour and spike sway. Existing tufts are unchanged.

## [0.2.0] - 2026-12-08

### Added
- `FloraWind`: one wind for every Flora plant in the scene, set by direction, strength, gust speed and gust size, read by the shaders from global values. `WindAt` gives the wind at a point.
- Pushes: `FloraWind.Push` leans plants away from a point, holds them parted for a while and lets them swing back. A spring field on the GPU around the camera keeps the swinging; a push can run out from its centre as a ring.
- `FloraBushes` and the `Flora/Bush` shader: leafy tufts built in code from `BushShape` (a rosette of long, wavy leaves), scattered in groups by `BushScatterSettings`, culled and drawn on the GPU in four levels of detail out to 300 m. Two-sided leaves lit the way the grass is (wrapped sunlight, soft shadows, sky light, a small uneven highlight, no environment reflection), with light through them, a leaf texture and normal map that repeat along the leaf, a midrib and veins, shadows, depth and depth-normals passes. Every leaf varies in turn, length, lean and lightness; a noise map makes whole places taller or lower; far tufts lose detail so they do not shimmer. Pushes lean whole leaves and make them tremble.
- `FloraNoise.hlsl`: the colour patch noise, shared by the grass and the tufts so dry patches cover both.
- `FloraToucher`: plants part under a character's feet, tufts raise `Touched` once per entry, and a hard landing parts everything around and raises `Landed`.
- Edit mode tests in `Tests/Editor`. Scatter ranges ("from" and "to") work in either order, and a failed rebuild keeps the last good tufts on screen.

### Changed
- The grass shader takes its wind from `FloraWind`. `_WindMap`, `_WindVelocity` and `_WindFrequency` are removed from `Flora/Grass`; set the gust map, speed and size on `FloraWind`. Gusts now run the way the grass leans; they used to run against it.
- `Flora/Grass` has `_PushResponse`: how far blades follow pushes.

## [0.1.0] - 2026-12-08

First release as a Unity package, based on GrassFlow by Mithun Rajan.

### Changed
- The code is in the `Flora` namespace and the `Flora` and `Flora.Editor` assemblies.
- The grass shader is `Flora/Grass` (was `Custom/GrassShader`); the density overlay is `Hidden/Flora/GrassDensityOverlay`.
- `densityMap`, `densityThreshold` and `renderInEditMode` are private serialized fields. Use the `DensityMap`, `DensityThreshold` and `RenderInEditMode` properties. Serialized field names and material property names are unchanged.
- The HDRP and mobile variants, the demo scene and unused textures are removed.

### Fixed
- Occlusion culling had no effect. The camera depth texture is not available outside rendering in URP 17, so the depth pyramid is now built in a render pass the component adds to its camera. The pyramid also has its mip levels now, and the culling test reads the right texels.
- Without a Terrain no grass was drawn.
- Disabling and enabling the component left it without buffers.
- `Refresh` and changes made in the inspector did not rebuild the grass buffers, and meshes leaked.
- A `grassCount` of 0 or less threw, and the field was overwritten at runtime.
- A missing camera threw every frame.
