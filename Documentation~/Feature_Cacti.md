# Columnar cacti

`FloraCacti` builds columnar cacti in code and stands them one by one, far apart, over a square around its GameObject. You make a species by setting numbers, without writing code. A tall column with arms, like a saguaro, and a cluster of columns from one foot, like an organ pipe, come from the same component.

The type is meant for rare, large plants, a few dozen in a scene. Each cactus is a GameObject with a `LODGroup`, drawn by Unity's own culling. For hundreds of cacti, move them onto Flora's shared GPU culling (`FloraGpuRenderer`, see [Architecture.md](Architecture.md)) before scattering that many.

## How a cactus is grown

`CactusShape` holds the numbers. Each cactus on the ground has its own height, `minScale` to `maxScale` of `height` (`FloraScatterSettings`), and grows from the shape once, when the scene is built:

1. **Columns.** `columns` columns rise from inside a circle of `columnSpread`. They start 0.3 m under the foot, so a slope leaves no gap under them. A lone column leans anywhere from upright to `columnLean`. A cluster's columns all lean out and turn up along an arc of `columnBend`. The other columns of a cluster end between `shortestColumn` and the full height. Stems differ in thickness by `thicknessVariation`.
2. **Arms.** A cactus taller than `armsFromHeight` grows arms on its first column: `fewestArms` when it has just grown them and up to `arms` when it is full-grown. They leave between `armLowest` and `armHighest` of the height, all round the column, rise by `armRise`, go out to `armReach` and turn up along an arc of `armBend`. Their tops end between `armTopLowest` and `armTopHighest`. An arm is `armThickness` of the column and thinner at the neck where it leaves it. `armVariety` makes each arm's reach, bend, rise and thickness unlike the others'. With `armBranching`, old arms grow an arm of their own, out to another side.
3. **Irregularity.** `crooked` bends every axis gently sideways and `swell` makes a stem swell and narrow along its length. `ribTwist` turns the ribs slowly round the stem, `ribUneven` gives each groove its own depth and `topVariation` makes some tops rounder than others.
4. **Ribs.** `ribs` round ridges and grooves `ribDepth` deep run along each stem and end in a low dome. Ridges and grooves are both round, so no sharp edge catches the light.
5. **Age.** Old woody bark covers the base of a full-grown cactus up to `bark` of its height, with a ragged edge. Younger cacti have less of it.

| Plant | What makes it |
|---|---|
| Tall column with arms | 1 column, `arms` 6 to 8, `fewestArms` 3, `armVariety` 0.3 to 0.5, `armBranching` small, `bark` about 0.1 |
| Cluster of columns | 6 to 12 `columns`, `columnSpread` about 0.5 m, `columnLean` 15 to 30°, `shortestColumn` about 0.5, no arms |

## Skin, spines and the ground

The `Flora/Cactus` shader draws the skin. Spines are in the texture, not in the mesh. `CactusSkin.Bake` draws a skin texture in code, one rib across: felt areoles down the ridge, each with a star of short spines and a few long ones pointing down. Its mip maps blend the spines into a pale haze far away, so they do not flicker. Put the baked textures on `_SkinMap` and `_SkinNormal`, or save the pixels as texture files of your own.

The cactus grows out of the ground: the lowest `_DustHeight` takes the colour of dust and sand (`_DustColor`), and `_ContactShade` darkens the foot. Scars (`_Scars`), a lighter young top (`_TopColor`) and a tint that differs between cacti (`_TintVariation`) keep neighbours apart. The surface is lit with the shared `FloraLightFoliage`, shadows and depth come from `FloraFoliageDepth.hlsl`.

## Detail and distance

Each cactus is built at four detail levels: every rib in the outline near, only the ridges at the next level, then a plain column with 14 and with 8 sides. The defaults switch at 20, 40 and 120 m, worked out for the viewer camera's field of view. The last level is never culled, so a cactus gets simpler far away but does not disappear. Levels cross-fade into each other.

Ribs would ripple in motion from a few metres up. The shader fades them out between `_DetailFadeStart` and `_DetailFadeEnd` (8 and 25 m) through the shared `FloraDetailFade`: the normal turns into the plain tube's normal (UV1) and the colour into the mean groove. The plain far columns are thinner and darker by the same mean groove, so the swap is not seen.

## Solid cacti

Cacti do not sway and do not give way. With `colliders` on, `CactusColliders` makes every cactus solid:

- Capsules follow every column and arm in straight pieces of up to 0.6 m, so a walker bumps into the cactus where it is seen.
- The low part of each stem is wrapped in an invisible convex hull. It reaches `solidUpTo` (2.5 m) above the highest ground within 3 m of the stem. A walker that runs up a slope and jumps cannot land on a low arm, a leaning base or the fork between two arms.

## Placement

Cacti are laid out by the shared `FloraScatter` with `alone` on: up to `groupCount` cacti in the square, no two closer than `spacing`. Every cactus grows from its own number, `FloraInstance.Variant`. `clearing` leaves a circle free, and `keepAwayFrom` points at another `FloraCacti` whose cacti the new ones keep the spacing from too, so two kinds can share an area. The cacti stand on the `terrain` given, or at the object's height without one.

## Tests

`CactusGrowthTests` checks the shape's limits, repeatable growth, arms by age, arms that start on their stem, clusters and crooked axes. `CactusBuildTests` checks the mesh parts and what the shader reads from the mesh, the skin texture and the colliders. `AloneScatterTests` checks the shared scatter's one-by-one layout the cacti stand in.
