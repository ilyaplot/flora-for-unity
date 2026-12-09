# GrassFlow URP Feature Overview

Purpose: High-level map of the GPU grass system so readers can find the right deep-dive doc quickly.

## What This System Delivers
- GPU-only generation and rendering of 1,000,000+ blades with DrawMeshInstancedIndirect.
- Hierarchical Z (HiZ) occlusion to avoid drawing hidden blades.
- Multi-stage culling (density mask, frustum, distance thinning) feeding three LODs.
- Physically motivated wind using Bezier bending plus translucency and fake normals.
- Editor-first painting workflow with overlays, mini-map, and undo/redo.
- Natural look for dense short grass (this fork): stripe-free per-blade randomness, cushions, soft patch edges, colour and sun-bleached patches, distance detail fade against shimmering.
- Debug UI and safe defaults to keep performance predictable.

## Where to Go Next
- GPU architecture: Feature_GPU_Architecture.md
- HiZ occlusion: Feature_HiZ_Occlusion.md
- LOD, distance thinning, density masks: Feature_LOD_and_Density.md
- Wind, lighting, shading: Feature_Wind_and_Shading.md
- Variation, cushions, distance fade (this fork): Feature_Natural_Look.md
- Painting tools: Feature_Painting_and_Tools.md
- Debugging and troubleshooting: Feature_Debugging_and_Troubleshooting.md

## Key Components
- Renderer: [Runtime/Grass/GrassRenderer.cs](../Runtime/Grass/GrassRenderer.cs)
- Painter/editor tooling: [Editor/Grass/GrassRendererEditor.cs](../Editor/Grass/GrassRendererEditor.cs)
- Compute kernels: [Runtime/Grass/Shaders/GrassCompute.compute](../Runtime/Grass/Shaders/GrassCompute.compute), [Runtime/Culling/HiZGenerator.compute](../Runtime/Culling/HiZGenerator.compute)
- Material and shader: [Runtime/Grass/Shaders/Grass.shader](../Runtime/Grass/Shaders/Grass.shader)

## Default Targets
- Unity: 6.0+ URP
- Hardware: Compute shader capable (DX11/12, Metal, Vulkan)
- Scene scale: 200 x 200 m terrain, 1,000,000 blades, 60+ FPS on M2 Pro with HiZ on

## Wind, pushes and leafy tufts
The shared wind, pushes from footsteps and impacts, the leafy tuft generator (soft tufts and succulent rosettes such as agave, solid if you want) and the touch events are in [Feature_Wind_Pushes_and_Bushes.md](Feature_Wind_Pushes_and_Bushes.md).

## Trees and branchy bushes
Trees, branchy bushes and forking desert trees grown in code from numbers, with wind, pushes, detail levels and far pictures, are in [Feature_Trees.md](Feature_Trees.md).

## Columnar cacti
Tall cacti with arms and clusters of columns, grown in code from numbers, with ribs that fade out at a distance and colliders that walkers cannot pass or climb, are in [Feature_Cacti.md](Feature_Cacti.md).

## Quick Success Checklist
- Depth Texture enabled in URP Renderer Data.
- GrassRenderer attached with compute shaders, material, terrain, and camera assigned.
- Density map readable (R8 recommended) and painted where grass should live.
- Occlusion bias small but non-zero; LOD distances match your camera far plane.

## Terminology
- HiZ: Hierarchical Z-buffer used for conservative occlusion tests.
- Indirect draw: GPU-issued draw call using argument buffers, zero per-instance CPU.
- Append buffer: GPU buffer that atomically appends survivors for each LOD.
- Density mask: Texture-driven inclusion map painted in the editor.
- Distance thinning: Probabilistic far-field culling with width compensation.
- Distance detail fade: far blades lose per-blade colour and lighting differences so sub-pixel blades do not shimmer.
- Macro variation: colour that changes over metres in world space, shared by neighbouring blades.
