# Flora architecture

Flora is a vegetation package for any Unity URP game. A game is one of its users: nothing in the package knows a
game's species, paths or numbers. This page is the contract every change to the package follows. Read it before
writing code for a new plant type or for the shared parts.

## Two layers

**Shared parts** (`Runtime/Common`, `Runtime/Wind`, `Runtime/Touch`, `Runtime/Culling`) are written once and used
by every plant type.

| Part | Where | What it does |
|---|---|---|
| Wind and gusts | `Wind/FloraWind.cs`, `Wind/Shaders/FloraWind.hlsl` | One wind for the scene, read by shaders from global values |
| Pushes | `FloraWind.Push`, `Wind/Shaders/FloraPush.compute` | Plants lean away from a point and swing back; a spring field on the GPU |
| Touch | `Touch/FloraToucher.cs` | Plants part under a character; touch and landing events |
| Patch and place noise | `Common/Shaders/FloraNoise.hlsl` | Dry and dark patches shared with the grass; lush and poor places |
| Lighting | `Common/Shaders/FloraFoliageLighting.hlsl` | Wrapped sun, soft shadows, sky light, small highlight, light through thin leaves, grass patches |
| Detail fade | `Common/Shaders/FloraDetailFade.hlsl` | Far plants lose small detail so they do not flicker |
| Shadow and depth | `Common/Shaders/FloraFoliageDepth.hlsl` | Shadow caster position, depth-normals |
| Occlusion | `Culling/HiZGenerator.compute` | Depth pyramid for GPU occlusion culling |
| Placement | `Common/FloraScatter.cs`, `FloraInstance.cs`, `FloraGrid.cs` | Plants in groups on the ground (many small groups or one wide grove) or one by one far apart (`alone`); each plant is a `FloraInstance`; a kind that builds every plant on its own (`FloraScatter.EveryPlantItsOwn`) gets each plant's own number in `Variant`; `FloraGrid` finds the plants near a point |
| GPU culling and levels of detail | `Common/FloraGpuRenderer.cs`, `Common/Shaders/FloraCull.compute`, `FloraInstancing.hlsl` | One compute pass picks the plants the camera sees and their detail level by distance; one indirect draw per variant and level, for every part of a plant (bark, leaves, far picture). Plant shaders place their mesh with `FloraPlaceInstance` and shrink far plants with `FloraShrunkScale` |
| Far pictures | `Common/FloraImpostorBaker.cs`, `FloraImpostor.cs`, `Common/Shaders/FloraImpostor.shader`, `FloraImpostorBake.hlsl` | A plant baked from several sides at build time into colour and facing atlases, drawn as a card turned to the camera at the last detail level and lit by the scene's sun. A plant shader takes part by adding a `FloraImpostorBake` pass |
| Fewer parts far away | `Common/Shaders/FloraLod.hlsl` | Far away a plant draws fewer of its small parts (blades, leaves, twigs) but never disappears; every plant type thins its parts through it, inside the detail levels above |

**A plant type** (`Runtime/<Type>/`, e.g. `Bushes`) adds only what makes it that type:

1. **Shape**: a serializable class of numbers (`BushShape`). A user makes a new species by changing numbers, never
   code. New numbers get defaults that leave existing species unchanged.
2. **Builder**: builds the mesh from the shape once, at build time (`BushMeshBuilder`, `BushLeafLayout`). Anything
   that can be worked out once — layout, separation, checks, the order parts are dropped in far away — is worked out
   here, not per frame. For the levels of detail it orders the parts so the first ones already give the whole plant
   (`BushLodOrder`), and the shader widens the parts it keeps.
3. **Component**: places and draws the plants through the shared placement and culling (`FloraBushes`,
   `FloraTrees`), and far away through the shared far pictures if the type needs them (`FloraTrees`). A type for a
   few dozen large plants may use Unity's own `LODGroup` instead (`FloraCacti`); it moves onto the shared culling
   before anyone scatters hundreds of it.
4. **Colliders**, if the plants are solid: built from the placed plants under one child object of the component and
   removed with it (`TreeColliders`, `CactusColliders`, `BushColliders`). Off by default for soft plants.
5. **Shader** `Flora/<Type>`: the surface only — colour, normal, gloss, translucency — and the vertex motion from the
   shared wind and pushes. It lights the surface with `FloraLightFoliage`, fades detail with `FloraDetailFade` and
   casts shadows with `FloraFoliageDepth.hlsl`.

## Rules

- **No copies.** A function, constant or pass that two plant types need lives in the shared parts. If a shared part
  lacks something, extend it there and keep its other users unchanged on screen. `SharedShadingTests` fails when a
  plant shader lights, shadows or occludes on its own.
- **One owner for a shared part at a time.** Changes to `Runtime/Common` are agreed with the package's maintainer
  before they are written, so two people do not generalize the same code two ways.
- **No third-party scans in the package.** Textures come from the user through the material.
- **Draw box.** The box a component hands to the indirect draw holds every plant it lays out, scattered or placed by
  hand: Unity skips the whole draw when the box is out of view, and a plant outside it would vanish on screen.
- **Solid plants follow what is drawn.** A collider is built from the same rings or cards as the mesh, so a walker
  stops at what they see and never sinks into it.
- **Irregular.** No two plants side by side are alike and none is a geometric ball: besides a few built variants,
  each plant takes its own lean, lobes and proportions from where it grows, in the vertex stage, and its depth and
  shadow passes shape it the same way. Such numbers are 0 by default.
- **Budget.** A plant type with a typical scatter costs at most 10 % of the frame rate of the scene it joins;
  every type is visible out to 300 m and does not flicker in motion.
- **Code.** Namespace `Flora`; assemblies `Flora` and `Flora.Editor`; tests in `Tests/Editor`. No single-letter
  names, no magic numbers, at most 400 lines per file, one responsibility per class. Code, comments and docs in
  English.
- **Docs.** A new plant type gets `Feature_<Type>.md`, linked from `Features_Overview.md` and `README.md`, and a line
  in `CHANGELOG.md`.

## Adding a plant type

1. Check the shared parts first; write down what the new type needs that they do not give.
2. Agree the shared changes, if any, with the maintainer; make them first, with the existing types unchanged.
3. Write Shape, Builder, Component and the surface shader in `Runtime/<Type>/`.
4. Tests for the builder and the shape; `SharedShadingTests` stays green.
5. `Feature_<Type>.md`, links, changelog.
