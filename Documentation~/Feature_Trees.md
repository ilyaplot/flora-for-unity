# Trees and branchy bushes

`FloraTrees` grows one kind of tree in code, scatters it as a grove around its GameObject and draws every tree on the GPU, with no GameObject per tree. The same component makes a branchy bush or a forking desert tree: a species is a set of numbers, not code.

## How a tree is grown

`TreeShape` holds the numbers. The tree grows from them once, when the grove is built:

1. **Stems.** `stems` stems rise from the ground, `stemLean` degrees apart from the vertical. One stem makes a tree; several short stems close together make a bush.
2. **Branches.** Every axis grows `children` children, `orders` times over: limbs from the stem, branches from limbs, twigs from branches. Children spread along their parent from `childStart` to its end at golden-angle turns, so they never line up; with `forkAtTip` 1 they all leave from the very end, and the plant forks again and again. Limbs reach towards the crown's outline (`crownWidth` across, from the first limb to the top), higher ones shorter and steeper, so the crown closes at the top. `rise` bends branches up or lets them droop, `crooked` makes every segment turn a little, `taper` thins each axis towards its end. A conifer keeps one leader to the top (`stemShare` 1) and carries many limbs along it: `limbs` sets their number, up to 48. With `limbReach` above 0 a limb grows that share of the way to the crown's outline while its branches stay `childLength` of the limb, so the limbs are long and the branches on them short.
3. **Leaves.** Clusters of leaves sit along the outer `leafyShare` of the last branches, `clusterRadius` apart. Each cluster has `leavesPerCluster` leaves `leafLength` by `leafWidth`, each with its stalk on the twig itself, so none hangs in the air. With `leafFacing` 1 the leaves face the sky, like a broadleaf crown; with 0 they point out any way round, like a tuft of stiff, sharp leaves. A leaf texture may hold several leaves in a grid (`leafAtlasColumns`, `leafAtlasRows`); each leaf shows one of them. Near leaves are folded along the midrib (`leafCup`) and bend down to the tip (`leafArch`): four triangles, and seen edge on a leaf is still a narrow leaf or a V, never a line.
   A dense crown takes spray cards: `spraysPerCluster` cards of `spraySize` on every cluster, each showing a whole spray of leaves from the spray part of the texture (`sprayAtlasArea`, `sprayAtlasColumns`, `sprayAtlasRows`; the single leaves sit in `leafAtlasArea`). A spray faces out of the crown and costs two triangles, so a crown with no sky through it costs a fraction of what more twigs would. Sprays stay at every detail level.
4. **Bark.** `barkBumps` puts lumps and hollows on stems and limbs, so a stem is not a smooth tube. Every branch has a collar: it is thicker where it leaves its parent and narrows over a few of the parent's radii, so it grows out of the parent instead of being stuck into it.
5. **Ground.** The stem widens into `roots` ridges by `rootFlare` over the lowest `rootHeight` metres and goes on below the ground, so on a slope the tree grows out of it. The lowest `_DustHeight` of bark takes the ground's colour (`_DustColor`). `litterLeaves` fallen leaves and `litterTwigs` crooked dead twigs lie under the crown, out to `litterReach` of it; the shader lays them on the terrain's heights where they are and keeps them still.
6. **Above the ground.** Branches grow up or sideways; a drooping kind (`rise` below 0) stops going down 1.5 m above the ground. Each tree of the grove is then checked against the terrain it stands on: if a limb or a leaf cluster would reach into a slope the tree is turned, and left out when no turn clears it.

| Plant | What makes it |
|---|---|
| Broadleaf forest tree | one stem, `stemShare` about 0.4, 3 orders, 5 children, wide crown, cards facing out |
| Branchy bush | 4 to 6 stems, low `height`, `stemShare` 0.2 to 0.3, low `childStart`, dense small clusters |
| Forking desert tree | `forkAtTip` 1, 2 or 3 children, 3 to 4 orders, `leafFacing` 0, `leafyShare` small, `clusterCone` narrow |

Bark and leaves are two meshes, two materials: `Flora/TreeBark` and `Flora/TreeLeaves`. Textures come from the material; the package ships none.

## Age

A tree of one kind can be any age, from a seedling to an old giant. `TreeShape` describes the kind at `TreeGrowth.shapeAge`; `TreeAging.Grow(shape, growth, age)` grows the shape for any other age. The tree is regrown rather than scaled:

- Height follows a Chapman–Richards curve (`growthRate`, `growthCurve`), and the stem thickens faster than the tree grows taller (`stemThickening`). Past the shape's age the stem keeps thickening.
- A seedling has one branch order and a few small leaves. A young tree keeps its leader through a narrow crown, with steep branches, smooth bark and no buttresses. How steep and how wide is the kind's: `youngChildAngle`, `youngRise` and `youngCrownWidth`. The defaults suit a broadleaf sapling; a young pine takes a wide angle and little rise, so it stands as a cone of whorls.
- A seedling's stem is a few millimetres thick and its leaves are flat, so they show their outline. A sapling branches from right above the ground into a bush of shoots.
- Spray cards come in between 0.3 and 0.7 of the shape's age, and with them the crown is tucked (`crownTuck`): branches and twigs keep inside the crown's outline, so no rods poke out of the dome. Until then a crown carries up to three times more single leaves, so a young crown is not bare. Twigs and leaves per cluster of a grown crown stay the kind's, because more of them would cost several times the triangles.
- An old tree has lower forks, a wider crown with more limbs off the stem (`limbs`; 0 means as many as `children`), bigger buttresses and rougher bark. Its first limbs start lower by `oldCrownBaseDrop`, a share of where the kind's start; at 0 an old tree keeps its bare stem, as an old pine does. A crown taller than the kind's carries as many more sprays per cluster as it has more surface, so it is as dense.

Leaves keep their real size at every age; what changes is how many there are.

A stand whose trees each have their own age is laid out once. `TreeStand.ByAge` sends each tree to the nearest of a few age classes and scales it by how much taller or shorter its own age makes it. Each class is one `FloraTrees`, and `FloraTrees.Plant(trees)` stands those trees instead of scattering. A stem up to 4 cm across gets no collider: a seedling or a sapling bends out of the way. The ground check lets a low tree keep its branches and leaves 3 % of its height above the ground.

## Detail and distance

Each variant is built at three detail levels: fewer bark sides, thin twigs dropped, every second or fourth leaf kept, flat and made larger so the crown keeps its mass. The defaults switch at 15, 40 and 110 m. Beyond 110 m each tree is its far picture: when the grove is built, every variant is baked from 8 sides into a colour atlas and a facing atlas, and a card turned to the camera shows the side it looks at. The far picture is lit by the scene's sun when it is drawn, so near and far trees darken together. Trees shrink away over the last `fadeDistance` before `maxDistance` (300 m). Far leaves lose single-leaf shading (`_DetailFadeStart`, `_DetailFadeEnd`) and their cut-out is kept full in far mips (`_MipAlphaBoost`), so crowns do not flicker.

Culling, detail levels and far pictures are the shared ones in `Runtime/Common` (see [Architecture.md](Architecture.md)): bark, leaves and far pictures are three parts of one `FloraGpuRenderer`, culled together in one compute pass.

## Wind and pushes

`TreeMotion` says how the kind moves in the scene's `FloraWind`; the component hands it to both materials, so leaves never leave their twigs. Every vertex knows how far out along its limb and its twig it is.

- The stem leans a little in gusts and swings slowly (`trunkLean`, `trunkSway`, `trunkSwaySpeed`), more towards the top.
- Limbs swing faster about where they leave the stem, a little up and down too (`limbLength`, `limbLean`, `limbSway`, `limbSwaySpeed`). Each limb catches the gust where it is, so gusts run through a grove as a wave.
- Twigs flick on their own, faster and partly across the wind (`twigLength`, `twigSway`, `twigSwaySpeed`); leaves tremble across their face (`flutterAmount`, `flutterSpeed`).
- A push (`FloraWind.Push`, a footstep, a heavy landing) bends limbs, twigs and leaves and hardly the stem (`pushTrunk`). It is felt fully at the ground and not at all from `pushHeight` (1.8 m, a person's height) up: the crown over someone's head moves with the wind alone.

## Solid stems

With `solidStems` on (the default) a stem's collider follows what you see (`TreeSolidBark`). Up to 2.5 m it is a wall straight up from the widest outline of the foot, root ridges and lumps included: whoever walks up stops at the roots, never sinks into the bark and cannot climb the ridges. Above that it is the bark itself as the nearest detail level draws it. From the top of the stem a capsule as thick as the stem at the ground goes on to the top of the crown, so there is no fork to stand on; a kind with several stems also gets a pole up the middle. Branches have no colliders, so walking under the crown is free. Turn it off for a branchy bush.

## Light

Both shaders light their surface with the shared foliage lighting: wrapped sun, soft shadows, sky light, a small highlight on leaves and light through them. Inside the crown the sky light is weaker and the colour darker (`_InnerShade`, `_ShadeColor`); far away the crown is shaded as one round shape (`_NormalSoftening`, `_CrownCentreShare`).

Shadows come from a shadow layer (`Shadow Layer`, on by default): every tree within reach of the camera is drawn once more at the coarsest detail level, unseen, only into the shadow maps, and the trees you see cast none themselves. The layer does not follow the view, so a tree behind the camera keeps its shadow in the picture; the reach is the shadow distance plus the length of the tree's shadow under the scene's sun. With the layer off the first `Shadow Levels` detail levels cast shadows, and a tree further than `Shadow Margin` outside the view loses its shadow.

## Making a new species

1. Add a `FloraTrees` to a GameObject, set its Terrain and the bark and leaf materials (`Flora/TreeBark`, `Flora/TreeLeaves`) with your textures. A leaf texture is a cut-out with alpha.
2. Set `TreeShape` from the table above, then adjust while looking at it; `Rebuild()` regrows the grove after a change from code.
3. Set `scatter`: a grove is one group (`groupCount` 1) with a wide `groupRadius` and `spacing`; a thicket is many small groups.
4. Set `TreeMotion` for the plant's stiffness: a stiff desert tree has small sway and push numbers, a willow large ones.

## Files

- [Runtime/Trees/FloraTrees.cs](../Runtime/Trees/FloraTrees.cs), [TreeShape.cs](../Runtime/Trees/TreeShape.cs), [TreeMotion.cs](../Runtime/Trees/TreeMotion.cs), [TreeSkeleton.cs](../Runtime/Trees/TreeSkeleton.cs), [TreeMeshBuilder.cs](../Runtime/Trees/TreeMeshBuilder.cs)
- Parts of the mesh: [TreeBarkRings.cs](../Runtime/Trees/TreeBarkRings.cs) (bark rings, shared with the collider), [TreeLeafCards.cs](../Runtime/Trees/TreeLeafCards.cs) (folded leaves), [TreeRoots.cs](../Runtime/Trees/TreeRoots.cs), [TreeCollar.cs](../Runtime/Trees/TreeCollar.cs), [TreeLitter.cs](../Runtime/Trees/TreeLitter.cs); [TreeGroundCheck.cs](../Runtime/Trees/TreeGroundCheck.cs), [TreeColliders.cs](../Runtime/Trees/TreeColliders.cs) and [TreeSolidBark.cs](../Runtime/Trees/TreeSolidBark.cs) for the ground and the walker
- Age: [TreeGrowth.cs](../Runtime/Trees/TreeGrowth.cs), [TreeAging.cs](../Runtime/Trees/TreeAging.cs), [TreeStand.cs](../Runtime/Trees/TreeStand.cs), [PlantedTree.cs](../Runtime/Trees/PlantedTree.cs)
- [Runtime/Trees/Shaders/TreeBark.shader](../Runtime/Trees/Shaders/TreeBark.shader), [TreeLeaves.shader](../Runtime/Trees/Shaders/TreeLeaves.shader), [TreeCommon.hlsl](../Runtime/Trees/Shaders/TreeCommon.hlsl) (wind), [TreeSurface.hlsl](../Runtime/Trees/Shaders/TreeSurface.hlsl)
- Shared: [Runtime/Common/FloraGpuRenderer.cs](../Runtime/Common/FloraGpuRenderer.cs), [FloraImpostorBaker.cs](../Runtime/Common/FloraImpostorBaker.cs), [Shaders/FloraImpostor.shader](../Runtime/Common/Shaders/FloraImpostor.shader)
