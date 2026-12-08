# Changelog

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
