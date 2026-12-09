# Trees and branchy bushes

`FloraTrees` grows one kind of tree in code, scatters it as a grove around its GameObject and draws every tree on the GPU, with no GameObject per tree. The same component makes a branchy bush or a forking desert tree: a species is a set of numbers, not code.

## How a tree is grown

`TreeShape` holds the numbers. The tree grows from them once, when the grove is built:

1. **Stems.** `stems` stems rise from the ground, `stemLean` degrees apart from the vertical. One stem makes a tree; several short stems close together make a bush.
2. **Branches.** Every axis grows `children` children, `orders` times over: limbs from the stem, branches from limbs, twigs from branches. Children spread along their parent from `childStart` to its end at golden-angle turns, so they never line up; with `forkAtTip` 1 they all leave from the very end, and the plant forks again and again. Limbs reach towards the crown's outline (`crownWidth` across, from the first limb to the top), higher ones shorter and steeper, so the crown closes at the top. `rise` bends branches up or lets them droop, `crooked` makes every segment turn a little, `taper` thins each axis towards its end.
3. **Leaves.** Clusters of leaf cards sit along the outer `leafyShare` of the last branches, `clusterRadius` apart. Each cluster has `leavesPerCluster` cards `leafLength` by `leafWidth`. With `leafFacing` 1 the cards face out of the cluster, like a broadleaf crown; with 0 they point out of it, like a tuft of stiff, sharp leaves.

| Plant | What makes it |
|---|---|
| Broadleaf forest tree | one stem, `stemShare` about 0.4, 3 orders, 5 children, wide crown, cards facing out |
| Branchy bush | 4 to 6 stems, low `height`, `stemShare` 0.2 to 0.3, low `childStart`, dense small clusters |
| Forking desert tree | `forkAtTip` 1, 2 or 3 children, 3 to 4 orders, `leafFacing` 0, `leafyShare` small, `clusterCone` narrow |

Bark and leaves are two meshes, two materials: `Flora/TreeBark` and `Flora/TreeLeaves`. Textures come from the material; the package ships none.

## Detail and distance

Each variant is built at three detail levels: fewer bark sides, thin twigs dropped, every second or fourth leaf card kept and made larger so the crown keeps its mass. The defaults switch at 30, 70 and 140 m. Beyond 140 m each tree is its far picture: when the grove is built, every variant is baked from 8 sides into a colour atlas and a facing atlas, and a card turned to the camera shows the side it looks at. The far picture is lit by the scene's sun when it is drawn, so near and far trees darken together. Trees shrink away over the last `fadeDistance` before `maxDistance` (300 m). Far leaves lose single-leaf shading (`_DetailFadeStart`, `_DetailFadeEnd`) and their cut-out is kept full in far mips (`_MipAlphaBoost`), so crowns do not flicker.

Culling, detail levels and far pictures are the shared ones in `Runtime/Common` (see [Architecture.md](Architecture.md)): bark, leaves and far pictures are three parts of one `FloraGpuRenderer`, culled together in one compute pass.

## Wind and pushes

`TreeMotion` says how the kind moves in the scene's `FloraWind`; the component hands it to both materials, so leaves never leave their twigs. Every vertex knows how far out along its limb and its twig it is.

- The stem leans a little in gusts and swings slowly (`trunkLean`, `trunkSway`, `trunkSwaySpeed`), more towards the top.
- Limbs swing faster about where they leave the stem, a little up and down too (`limbLength`, `limbLean`, `limbSway`, `limbSwaySpeed`). Each limb catches the gust where it is, so gusts run through a grove as a wave.
- Twigs flick on their own, faster and partly across the wind (`twigLength`, `twigSway`, `twigSwaySpeed`); leaves tremble across their face (`flutterAmount`, `flutterSpeed`).
- A push (`FloraWind.Push`, a footstep, a heavy landing) bends limbs, twigs and leaves and hardly the stem (`pushTrunk`). It is felt most up to `pushHeight` above the ground and by `pushHighShare` higher in the crown.

## Light

Both shaders light their surface with the shared foliage lighting: wrapped sun, soft shadows, sky light, a small highlight on leaves and light through them. Inside the crown the sky light is weaker and the colour darker (`_InnerShade`, `_ShadeColor`); far away the crown is shaded as one round shape (`_NormalSoftening`, `_CrownCentreShare`).

## Making a new species

1. Add a `FloraTrees` to a GameObject, set its Terrain and the bark and leaf materials (`Flora/TreeBark`, `Flora/TreeLeaves`) with your textures. A leaf texture is a cut-out with alpha.
2. Set `TreeShape` from the table above, then adjust while looking at it; `Rebuild()` regrows the grove after a change from code.
3. Set `scatter`: a grove is one group (`groupCount` 1) with a wide `groupRadius` and `spacing`; a thicket is many small groups.
4. Set `TreeMotion` for the plant's stiffness: a stiff desert tree has small sway and push numbers, a willow large ones.

## Files

- [Runtime/Trees/FloraTrees.cs](../Runtime/Trees/FloraTrees.cs), [TreeShape.cs](../Runtime/Trees/TreeShape.cs), [TreeMotion.cs](../Runtime/Trees/TreeMotion.cs), [TreeSkeleton.cs](../Runtime/Trees/TreeSkeleton.cs), [TreeMeshBuilder.cs](../Runtime/Trees/TreeMeshBuilder.cs)
- [Runtime/Trees/Shaders/TreeBark.shader](../Runtime/Trees/Shaders/TreeBark.shader), [TreeLeaves.shader](../Runtime/Trees/Shaders/TreeLeaves.shader), [TreeCommon.hlsl](../Runtime/Trees/Shaders/TreeCommon.hlsl) (wind), [TreeSurface.hlsl](../Runtime/Trees/Shaders/TreeSurface.hlsl)
- Shared: [Runtime/Common/FloraGpuRenderer.cs](../Runtime/Common/FloraGpuRenderer.cs), [FloraImpostorBaker.cs](../Runtime/Common/FloraImpostorBaker.cs), [Shaders/FloraImpostor.shader](../Runtime/Common/Shaders/FloraImpostor.shader)
