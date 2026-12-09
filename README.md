# Flora for Unity

GPU vegetation for the Universal Render Pipeline. A compute shader places hundreds of thousands of grass blades on a grid, culls them by distance, frustum and occlusion every frame, and sorts the visible ones into three levels of detail drawn with indirect instancing. The grass has colour patches, soft patch edges painted with a density map, and a distance fade that keeps far grass from shimmering.

Leafy tufts and succulent rosettes are built in code from a few numbers and scattered in groups, also culled and drawn on the GPU. One shared wind moves every plant, and local pushes part them where a character walks or something heavy lands.

Requires Unity 6000.3 or later, URP 17.3, and a graphics API with compute shaders (Direct3D 11 or 12, Vulkan, Metal).

## Install

In the Package Manager choose Install package from git URL and paste:

```
https://github.com/ilyaplot/flora-for-unity.git#v0.2.0
```

Or add the line to `Packages/manifest.json`:

```json
"com.ilyaplot.flora": "https://github.com/ilyaplot/flora-for-unity.git#v0.2.0"
```

## Quick start

1. Add a `FloraWind` component to any GameObject. It is the scene's one wind; without it nothing moves. It fills in its gust map and push compute shader when you add it in the editor.
2. Create a material with the `Flora/Grass` shader.
3. Add the `GrassRenderer` component to an empty GameObject and assign the material.
4. Assign a Terrain if the grass should follow it. Without one, the blades sit at the height of the GameObject.
5. Assign the camera, or leave the field empty to use `Camera.main`.

The component fills in its two compute shaders when you add it in the editor. If they are empty, take them from `Runtime/Grass/Shaders/GrassCompute.compute` and `Runtime/Culling/HiZGenerator.compute` in the package.

To paint where grass grows, press Start Painting under Painting Tools in the inspector and paint on the terrain in the Scene view. The map is created on the first press; Save Mask writes it to a PNG asset.

Occlusion culling reads the depth of the previous frame. The component adds its own render pass to the camera, so you do not need a renderer feature or the Depth Texture option in the URP asset.

For leafy tufts add `FloraBushes`, give it a material with the `Flora/Bush` shader and a Terrain, and set the shape and the groups in the inspector. Put `FloraToucher` on a character so plants part under its feet and tufts raise an event when it walks into them. See [Wind, pushes and leafy tufts](Documentation~/Feature_Wind_Pushes_and_Bushes.md).

For trees and branchy bushes add `FloraTrees`, give it a bark material (`Flora/TreeBark`), a leaf material (`Flora/TreeLeaves`) and a Terrain, and set the tree's shape, motion and grove in the inspector. See [Trees and branchy bushes](Documentation~/Feature_Trees.md).

For columnar cacti add `FloraCacti`, give it a material with the `Flora/Cactus` shader and a Terrain, and set the shape and the scatter in the inspector. `CactusSkin.Bake` draws a spiny skin texture for the material. Cacti are solid: walkers bump into them and cannot jump onto them. See [Columnar cacti](Documentation~/Feature_Cacti.md).

More detail on each part is in [Documentation~](Documentation~/Features_Overview.md).

## Scripting

Everything is in the `Flora` namespace, in the `Flora` and `Flora.Editor` assemblies.

```csharp
using Flora;

var grass = GetComponent<GrassRenderer>();
grass.DensityMap = myMap;     // rebuilds the grass on the next frame
grass.CushionFloor = 0.3f;
Debug.Log(grass.BladeCount);

var wind = FindAnyObjectByType<FloraWind>();
wind.Push(impactPoint, radius: 4f, strength: 0.5f, holdSeconds: 0.5f, spreadSeconds: 0.3f);

GetComponent<FloraToucher>().Touched += touch => PlayRustle(touch.Position, touch.Velocity.magnitude);
```

## License

MIT, see [LICENSE.md](LICENSE.md).

Based on [GrassFlow](https://github.com/Mithzzx/grass-flow) by Mithun Rajan (MIT).

Flora for Unity is not affiliated with or endorsed by Unity Technologies. Unity is a trademark of Unity Technologies.
