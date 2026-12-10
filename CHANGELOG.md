# Changelog

## [Unreleased]

### Added
- Shared foliage shading in `Runtime/Common/Shaders`: `FloraFoliageLighting.hlsl` (wrapped sun, soft shadows, sky light, small highlight, light through thin leaves, grass colour patches), `FloraDetailFade.hlsl` and `FloraFoliageDepth.hlsl` (shadow caster position, depth-normals). Every plant type lights itself with them; `Flora/Bush` already does, unchanged on screen.
- `FloraTrees`, `Flora/TreeBark` and `Flora/TreeLeaves`: trees and branchy bushes grown in code from `TreeShape` (stems, branch orders, children along or at the tip of their parent, crown outline, leaf card clusters facing out or pointing out), scattered as a grove, drawn at three detail levels and as far pictures to 300 m. `TreeMotion`: the stem sways slowly, limbs and twigs faster, leaves tremble; gusts run through the crown, pushes bend limbs and leaves and hardly the stem. Trees grow into the ground: root ridges and a sunk foot, dusty bark at the ground, fallen leaves and twigs laid on the terrain. Leaves are folded along the midrib and sit on their twigs; branches have collars and never reach into the ground, and a tree that would is turned or left out. Stems are solid: a wall round the root foot up to 2.5 m, the bark above it, then a capsule to the crown top; pushes reach only up to a person's height. Trees of any age: `TreeGrowth` and `TreeAging.Grow` regrow a kind from a seedling to an old giant, `TreeStand.ByAge` and `FloraTrees.Plant` give each tree of a stand its own age. Spray cards (`spraysPerCluster`, `spraySize`, a spray part of the leaf texture) make a grown crown dense for two triangles a spray. A tucked crown (`crownTuck`) keeps its limbs and twigs inside its outline; an old crown grows more limbs off the stem (`limbs`) and more sprays, a young one more single leaves.
- Conifers on `FloraTrees`: `TreeShape.limbs` goes up to 48, and `TreeShape.limbReach` lets limbs reach the crown's outline while their branches stay short. `TreeGrowth.youngChildAngle`, `youngRise`, `youngCrownWidth` and `oldCrownBaseDrop` set how a young tree stands and whether an old one keeps its bare stem. The defaults leave existing kinds as they were.
- `FloraCacti` and `Flora/Cactus`: columnar cacti grown in code from `CactusShape`, one by one and far apart. One tall column with arms (arms differ in height, reach and bend; old arms grow arms of their own) or a cluster of columns leaning out from one foot. Crooked axes, stems that swell and narrow, twisted ribs of uneven depth, different tops, old bark at the base, dust and contact shade at the ground. Spines are in the texture: `CactusSkin.Bake` draws areoles with spines that blend into a haze far away. Four detail levels in a `LODGroup`, the last never culled; ribs fade into a plain tube from 8 to 25 m through `FloraDetailFade`, so they do not ripple in motion. `CactusColliders`: capsules along every stem and a convex hull over the low part, so walkers bump into a cactus and cannot jump onto it. Meant for a few dozen plants.
- `FloraScatterSettings.alone`: plants stand one by one, no two closer than `spacing`, instead of in groups; off by default. `FloraScatter.EveryPlantItsOwn` as the variant count gives every plant its own random number in `Variant`, for a kind that builds each plant on its own.
- Far pictures shared by every plant type: `Flora/Impostor`, baked at build time from a plant shader's `FloraImpostorBake` pass into colour and facing atlases and lit by the scene's sun.
- `BushShape`: leaf stalks, rounder leaves, narrower young leaves; leaves are turned apart when the tuft is built so they never pass through each other. `Flora/Bush`: pale stripes in bunches, a coloured underside and a pearly sheen.
- Dense domes of fine blades on `FloraBushes`: `BushShape.outward`, `crown`, `arch`, `rise` (blades rise like a sheaf and come down to their tips from above) and `sweep` (blades curve sideways); old blades on the ground are `deadLeaves`. Far tufts draw fewer, wider blades through the shared `FloraLod.hlsl`, dropped in an order that keeps the whole tuft (`_LodFullDetailEnd`, `_LodLeastDetailStart`, `_LodLeastShare`); a detail level may hold only part of the blades (`BushLevel.keep`). In `Flora/Bush`, each tuft its own irregular shape: lean, lobes, flat top and lodged blades (`_TuftLean`, `_TuftLobes`, `_TuftFlatTop`, `_LodgedShare`). All off by default: existing tufts are unchanged.
- Grass tufts on `FloraBushes`: `BushShape.spikes` (flower spikes on bare stems above the leaves, swaying more), `BushShape.untangle` (off for hundreds of thin blades), `FloraBushes.Levels` (rows, columns, kept leaves, width, spikes, thick leaves and teeth per detail level), and in `Flora/Bush` old grey blades (`_DeadShare`, in `_DeadLeafColor`), a spike colour and spike sway. Existing tufts are unchanged.
- `BushShape` builds succulents such as agave: straight thick leaves with a channel on top, hooked edge teeth, a spine at the tip, dead leaves lying round the base and living outer leaves broken down to the ground. A young leaf that still crosses an older one after turning is made smaller until it sits inside it. All new numbers default to 0.
- `Flora/Bush`: colours for the teeth and spines and for dead leaves, pale imprints of neighbour leaves (`_Imprint`), warm light from the ground (`_GroundBounce`) and dust on the low parts (`_Dust`), all off by default. `FloraGroundBounce` and `FloraGroundDust` in `FloraFoliageLighting.hlsl` are there for every plant type.
- `FloraBushes`: Solid Share and Solid Height give stiff tufts capsule colliders in Play mode, tall enough that nobody stands on a small one. `Tufts` lays the tufts out on first use, so an editor script can read them before the first frame.

### Fixed
- Trees no longer vanish when looked at from some places: the draw box of `FloraTrees` holds every tree laid out, planted ones too, instead of the scatter area round the object.
- Trees keep their shadows when they are out of view: `FloraTrees` has a Shadow Layer (on by default), a cheap unseen copy of every tree at the coarsest detail level that casts the shadow instead of the tree. Before, a tree further than the shadow margin outside the view lost its shadow, which a low sun makes many times longer than the margin.

### Changed
- `TreeGrowth` now holds how a crown ages, so each kind chooses: `oldCrownWiden`, `oldMoreLimbs`, `seedlingLeafShare`, `fullCrownLeafSize`, `fullCrownLeafyShare`, `moreSpraysOnTallTrees`, `spraysTuckCrown`, `youngLeafBoost`. The defaults leave every kind as it was.
- Plants out of view cost almost nothing: `FloraTrees` and `FloraBushes` no longer send the draws that cannot hold a plant this frame (a detail level nobody stands at, a variant behind the camera), and skip their culling pass when none can. `GrassRenderer` skips its culling pass and its draws when the whole patch is beyond the draw distance or out of view. Unchanged on screen: a test scene with 17 groves went from 487 plant draws a frame to about 23.
- Laying out a tuft is faster: the crossing check skips the parts of two leaves whose boxes do not overlap, and the variants are laid out in parallel.
- Placement, GPU culling and detail levels moved from `Bushes` to `Runtime/Common` for every plant type, unchanged on screen: `BushInstance`, `BushScatter`, `BushScatterSettings` and `BushGrid` are now `FloraInstance`, `FloraScatter`, `FloraScatterSettings` and `FloraGrid`; `BushCull.compute` is `Runtime/Common/Shaders/FloraCull.compute` (same GUID). The renderer draws several parts of a plant (bark, leaves, far picture) from one culling pass.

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
