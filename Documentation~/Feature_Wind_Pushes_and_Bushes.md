# Wind, pushes and leafy tufts

## One wind for every plant

`FloraWind` is the scene's wind. Put one in the scene; every Flora shader reads it from global shader values, so grass and tufts lean the same way and gusts run across all of them. Without a `FloraWind` nothing moves.

| Setting | What it does |
|---|---|
| Direction Degrees | where the wind blows to, clockwise from +Z seen from above |
| Strength | 0 is calm, 1 is the breeze the plants are tuned for, 2 a strong wind |
| Gust Speed | how fast gusts run across the ground, m/s |
| Gust Frequency | gust map repeats per metre; smaller gives larger gusts |
| Gust Map | grey tiling noise; light patches are gusts |

The gust map is moved along the wind on the CPU, so gusts travel downwind and nothing jumps when the speed changes. `WindAt(position)` gives the wind at a point for gameplay code; it reads the gust map when the texture is readable and assumes a middle gust otherwise.

Each plant shader says how it answers the wind. Grass: `_WindGustStrength` (lean in gusts, metres). Tufts: `_WindLean`, `_SwayAmount`, `_FlutterAmount`.

## Pushes

`FloraWind.Push(center, radius, strength, holdSeconds, spreadSeconds)` leans the plants around a point away from it. They stay parted for `holdSeconds`, then spring back past rest and settle. With `spreadSeconds` the push runs out from the centre as a ring, like the air from something heavy landing. A push with no hold lasts one frame: push every frame to keep plants parted, as a character's feet do.

Pushes live in a square of `pushAreaSize` metres around the focus (the main camera by default). Every texel of the square is a damped spring stepped by `FloraPush.compute`; the square follows the focus in whole texels and carries the swinging with it, so moving does not reset the plants. Swings Per Second and Damping set how the plants come back. Up to 64 pushes can be active at once.

Each plant shader has `_PushResponse`: 1 follows the push as given, 0 ignores it. In `Flora/Bush` a leaf reads the push at one point, halfway out along it, and leans as a whole, the way it leans in the wind, so pushed leaves part without stretching. `_PushFlutter` makes them tremble while they are pushed.

## Leafy tufts

`FloraBushes` scatters one kind of leafy tuft in groups over a square around its GameObject and draws all of them on the GPU, with no GameObject per tuft.

The tuft is a rosette built in code from `BushShape`: long leaves from one point, young ones standing up in the middle, old ones spread at the rim with drooping tips. Height, spread, leaf count, leaf width, where the leaf is widest, droop, edge waves and cup are all numbers. The component builds a few variants from different seeds, and every tuft on the ground is one of them, turned, scaled and tinted, so neighbours differ.

`BushScatterSettings` sets the groups: how many, how many tufts in each, group radius, spacing and size range. Tufts at the rim of a group are smaller than the one in the middle. `ChanceAt` takes a function that says how likely a group grows at a point, for example from a density map; by default groups grow anywhere in the area. Call `Rebuild()` after changing the shape or the scatter from code. Each "from" and "to" pair is a range in either order, so a slider dragged past its partner turns the range around. If a rebuild fails, for example on a shape that cannot make a tuft, the last good tufts stay on screen and the error names the bad number.

Drawing: a compute pass (`BushCull.compute`) culls tufts by distance and frustum and sorts the visible ones by variant and detail level, then one indirect draw per pair draws them. Four levels of detail: 20 rows per leaf up to 8 m, 10 rows up to 20 m, 4 rows with every other leaf made wider up to 60 m, and further on every other leaf as a wide flat diamond. Tufts are drawn to 300 m, where a knee-high tuft is a couple of pixels tall, and shrink away over the last 30 m instead of popping out. The two finer levels cast shadows by default.

The `Flora/Bush` shader is a two-sided URP surface lit the way the grass is: wrapped sunlight (`_Wrap`), softened shadows (`_ShadowSoftness`), sky light with SSAO, and a small highlight that the leaf texture breaks up and every leaf has in its own strength (`_SpecularStrength`, `_SpecularPower`, `_GlossVariation`). It has no environment reflection, which made the leaves look like plastic. The leaf has a texture and normal map that repeat along it, a colour from base to tip, a darker base (`_BaseShade`), a procedural midrib and side veins, brown tips on some old leaves, light shining through it from behind, and normals bent towards the tuft's centre so a tuft shades as one round shape. It has shadow, depth and depth-normals passes, so SSAO sees the tufts.

Tufts share the grass's colour patches through `FloraNoise.hlsl`: with the same `_PatchFrequency`, `_PatchDry`, `_PatchShade` and `_DryColor` a dry patch dries the grass and the tufts in it alike.

No two tufts are alike. Every leaf of every tuft gets its own turn, length and lean (`_LeafVariation`) and its own lightness (`_LeafLightness`). A noise map over the ground (`_PlaceVariation`, `_PlaceFrequency`) makes the tufts of rich places taller and more upright, and those of poor places lower, wider and browner.

Far away a tuft loses detail between `_DetailFadeStart` and `_DetailFadeEnd`: the texture, veins, highlight, light through the leaves and flutter fade out, and the tuft shades as one round shape with its average self-shadow, so far tufts do not shimmer.

### Grass tufts

The same component draws a bunchgrass: a fountain of hundreds of thin blades from one point with flower spikes above it.

- Set `leafCount` to a few hundred, `leafWidth` to a few millimetres and turn `untangle` off. Untangling turns crossing leaves apart when the tuft is built; thin blades cross unseen, and for hundreds of them the check would take seconds.
- `BushShape.spikes` adds flower spikes: a bare stem (`stemWidth`) with a narrow head on top (`headLength`, `headWidth`), as tall as `height` times the tuft and leaning out up to `lean` of the way the outer leaves do. They sway `_SpikeSway` times as far as the leaves and have their own colour (`_SpikeColor`, the stem takes `_StalkColor`).
- `_DeadShare` of the blades are old and grey all along (`_DeadColor`). Far away every blade takes the average colour instead, so the tuft does not flicker.
- `FloraBushes.Levels` sets how finely each of the four detail levels is built: rows along a leaf, vertices across it (2 a flat strip, 3 folded along the midrib), which leaves are kept (`leafStep`), how much wider they get (`widthBoost`) and whether spikes are drawn. The defaults are the rosette levels above. A grass tuft needs few rows near and keeps only every few blades, wider, far away; its spikes are left out where their stems would be thinner than a pixel.

## Touch

Put `FloraToucher` on a character. Every frame it pushes the plants under its feet. When the character walks into a tuft it raises `Touched` (a C# event and a UnityEvent) once per entry, with the tuft, its position and the character's velocity, so a rustle sound can be louder for a faster step. A character above a tuft's top does not touch it. When a fall ends faster than Landing Speed it pushes everything around with hold and spread, scaled by how hard the landing was, and raises `Landed`.

```csharp
using Flora;

var toucher = hero.GetComponent<FloraToucher>();
toucher.Touched += touch => rustle.PlayAt(touch.Position, touch.Velocity.magnitude);

var wind = FindAnyObjectByType<FloraWind>();
wind.Push(impactPoint, radius: 4f, strength: 0.5f, holdSeconds: 0.5f, spreadSeconds: 0.3f);
```

## Files
- [Runtime/Wind/FloraWind.cs](../Runtime/Wind/FloraWind.cs), [FloraPushField.cs](../Runtime/Wind/FloraPushField.cs), [Shaders/FloraWind.hlsl](../Runtime/Wind/Shaders/FloraWind.hlsl), [Shaders/FloraPush.compute](../Runtime/Wind/Shaders/FloraPush.compute)
- [Runtime/Bushes/FloraBushes.cs](../Runtime/Bushes/FloraBushes.cs), [BushMeshBuilder.cs](../Runtime/Bushes/BushMeshBuilder.cs), [BushScatter.cs](../Runtime/Bushes/BushScatter.cs), [Shaders/Bush.shader](../Runtime/Bushes/Shaders/Bush.shader), [BushSpikes.cs](../Runtime/Bushes/BushSpikes.cs), [BushLevels.cs](../Runtime/Bushes/BushLevels.cs)
- [Runtime/Touch/FloraToucher.cs](../Runtime/Touch/FloraToucher.cs)
- [Runtime/Common/Shaders/FloraNoise.hlsl](../Runtime/Common/Shaders/FloraNoise.hlsl): the colour patch noise grass and tufts share
