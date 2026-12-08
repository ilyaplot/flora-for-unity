# Flora for Unity

GPU grass for the Universal Render Pipeline. A compute shader places hundreds of thousands of blades on a grid, culls them by distance, frustum and occlusion every frame, and sorts the visible ones into three levels of detail drawn with indirect instancing. The grass has wind, colour patches, soft patch edges painted with a density map, and a distance fade that keeps far grass from shimmering.

Requires Unity 6000.3 or later, URP 17.3, and a graphics API with compute shaders (Direct3D 11 or 12, Vulkan, Metal).

## Install

In the Package Manager choose Install package from git URL and paste:

```
https://github.com/ilyaplot/flora-for-unity.git#v0.1.0
```

Or add the line to `Packages/manifest.json`:

```json
"com.ilyaplot.flora": "https://github.com/ilyaplot/flora-for-unity.git#v0.1.0"
```

## Quick start

1. Create a material with the `Flora/Grass` shader. Set its Wind Noise Texture to `Packages/com.ilyaplot.flora/Runtime/Textures/WindNoise.png`.
2. Add the `GrassRenderer` component to an empty GameObject and assign the material.
3. Assign a Terrain if the grass should follow it. Without one, the blades sit at the height of the GameObject.
4. Assign the camera, or leave the field empty to use `Camera.main`.

The component fills in its two compute shaders when you add it in the editor. If they are empty, take them from `Runtime/Grass/Shaders/GrassCompute.compute` and `Runtime/Culling/HiZGenerator.compute` in the package.

To paint where grass grows, press Start Painting under Painting Tools in the inspector and paint on the terrain in the Scene view. The map is created on the first press; Save Mask writes it to a PNG asset.

Occlusion culling reads the depth of the previous frame. The component adds its own render pass to the camera, so you do not need a renderer feature or the Depth Texture option in the URP asset.

More detail on each part is in [Documentation~](Documentation~/Features_Overview.md).

## Scripting

Everything is in the `Flora` namespace, in the `Flora` and `Flora.Editor` assemblies.

```csharp
using Flora;

var grass = GetComponent<GrassRenderer>();
grass.DensityMap = myMap;     // rebuilds the grass on the next frame
grass.CushionFloor = 0.3f;
Debug.Log(grass.BladeCount);
```

## License

MIT, see [LICENSE.md](LICENSE.md).

Based on [GrassFlow](https://github.com/Mithzzx/grass-flow) by Mithun Rajan (MIT).

Flora for Unity is not affiliated with or endorsed by Unity Technologies. Unity is a trademark of Unity Technologies.
