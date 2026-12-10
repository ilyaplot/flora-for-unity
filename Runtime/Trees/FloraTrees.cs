using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// A grove of one kind of tree or branchy bush around this object, laid out by <see cref="FloraScatter"/>. The
    /// trees are grown in code from <see cref="Shape"/>, a few variants so neighbours differ, built at three detail
    /// levels and drawn on the GPU without a GameObject per tree: bark with one material, leaves with another. Furthest
    /// away each tree is its far picture (<see cref="FloraImpostor"/>), baked from several sides when the grove is built
    /// and lit by the scene's sun. They sway with the scene's <see cref="FloraWind"/> as <see cref="Motion"/> says: the
    /// stem slowly and little, the limbs faster, the leaves tremble; pushes bend limbs and leaves and hardly the stem.
    /// </summary>
    [ExecuteAlways]
    public sealed class FloraTrees : MonoBehaviour
    {
        private const int DetailLevels = 4;
        private const int DefaultVariants = 4;
        private const uint DefaultSeed = 11u;
        private const float DefaultAreaSize = 1f;
        private const float DefaultBarkTile = 1.2f;
        private const float DefaultFineDistance = 15f;
        private const float DefaultMediumDistance = 40f;
        private const float DefaultCoarseDistance = 110f;
        private const float DefaultMaxDistance = 300f;
        private const float DefaultFadeDistance = 30f;
        private const float DefaultShadowMargin = 15f;
        private const int DefaultShadowLevels = 3;
        private const float Half = 0.5f;
        private const uint VariantSeedStep = 7919u;
        private const int DefaultImpostorFrames = 8;
        private const int DefaultImpostorResolution = 256;
        private const string CullComputePath = "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraCull.compute";
        private const string ImpostorShaderName = "Flora/Impostor";
        // Empty space around a baked tree takes a dark leafy colour, so its far picture has no black or white rim.
        private const float ImpostorBackgroundShare = 0.45f;

        private static readonly int TreeHeightId = Shader.PropertyToID("_TreeHeight");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int GroundHeightmapId = Shader.PropertyToID("_GroundHeightmap");
        private static readonly int GroundOriginId = Shader.PropertyToID("_GroundOrigin");
        private static readonly int GroundSizeId = Shader.PropertyToID("_GroundSize");

        private static readonly TreeDetail[] Details =
        {
            new TreeDetail(8, 0f, 1),
            new TreeDetail(6, 0.02f, 2),
            new TreeDetail(4, 0.045f, 4)
        };

        [SerializeField] private TreeShape shape = new TreeShape();
        [SerializeField] private TreeMotion motion = new TreeMotion();
        [Tooltip("How the trees stand: a grove is one group with wide spacing, a thicket several small groups.")]
        [SerializeField] private FloraScatterSettings scatter = new FloraScatterSettings();
        [Tooltip("Stems block whoever walks or jumps into them: a capsule round each stem up to its top. Off for bushes.")]
        [SerializeField] private bool solidStems = true;
        [Tooltip("Differently grown trees of this kind; each tree in the grove is one of them, turned and scaled.")]
        [SerializeField, Range(1, 8)] private int variants = DefaultVariants;
        [SerializeField] private uint seed = DefaultSeed;
        [Tooltip("Groups of trees start inside a square of this size around the object, metres.")]
        [SerializeField, Min(1f)] private float areaSize = DefaultAreaSize;
        [Tooltip("Ground under the trees; empty puts them at the object's height.")]
        [SerializeField] private Terrain terrain;
        [Tooltip("The bark texture covers this many metres of trunk.")]
        [SerializeField, Min(0.05f)] private float barkTile = DefaultBarkTile;

        [Header("Drawing")]
        [SerializeField] private Material barkMaterial;
        [SerializeField] private Material leafMaterial;
        [SerializeField] private ComputeShader cullCompute;
        [Tooltip("Culling and detail follow this camera; empty means the main camera.")]
        [SerializeField] private Camera viewer;
        [SerializeField, Min(0f)] private float fineDistance = DefaultFineDistance;
        [SerializeField, Min(0f)] private float mediumDistance = DefaultMediumDistance;
        [SerializeField, Min(0f)] private float coarseDistance = DefaultCoarseDistance;
        [SerializeField, Min(0f)] private float maxDistance = DefaultMaxDistance;
        [Tooltip("Over this last stretch before the max distance trees shrink away instead of popping out.")]
        [SerializeField, Min(0.01f)] private float fadeDistance = DefaultFadeDistance;
        [Tooltip("Trees this far outside the view still draw, so their shadows do not vanish at the screen edge.")]
        [SerializeField, Min(0f)] private float shadowMargin = DefaultShadowMargin;
        [Tooltip("How many detail levels cast shadows, from the finest. Not used with a shadow layer.")]
        [SerializeField, Range(0, DetailLevels)] private int shadowLevels = DefaultShadowLevels;
        [Tooltip("A cheap unseen copy of every tree casts its shadow instead of the tree, so a tree out of view keeps its shadow in it.")]
        [SerializeField] private bool shadowLayer = true;

        [Header("Far Pictures")]
        [Tooltip("Beyond the coarse distance each tree is a flat picture; empty finds Flora/Impostor.")]
        [SerializeField] private Shader impostorShader;
        [Tooltip("Sides each tree is baked from: more turns more smoothly as you walk round it.")]
        [SerializeField, Range(4, 16)] private int impostorFrames = DefaultImpostorFrames;
        [Tooltip("Size of one baked picture, pixels.")]
        [SerializeField, Range(64, 1024)] private int impostorResolution = DefaultImpostorResolution;

        private readonly List<FloraInstance> trees = new List<FloraInstance>();
        // Trees stood by hand instead of scattered, kept with the scene; empty means scatter.
        [SerializeField, HideInInspector] private List<PlantedTree> planted = new List<PlantedTree>();
        private Mesh barkMesh;
        private Mesh leafMesh;
        private readonly List<Material> drawMaterials = new List<Material>();
        private FloraGpuRenderer gpu;
        private FloraImpostor impostor;
        private Material impostorMaterial;
        private Bounds drawBounds;
        private bool dirty = true;
        private bool laidOut;
        private readonly List<TreeSkeleton> skeletons = new List<TreeSkeleton>();
        private readonly TreeColliders colliders = new TreeColliders();

        public TreeShape Shape
        {
            get => shape;
            set
            {
                shape = value ?? throw new System.ArgumentNullException(nameof(value));
                MarkDirty();
            }
        }
        public TreeMotion Motion => motion;
        public FloraScatterSettings Scatter => scatter;

        /// <summary>
        /// Stands exactly these trees instead of scattering them, for a stand laid out once and split between several
        /// groves, such as one grove per age (see <see cref="TreeStand"/>). An empty list goes back to scattering.
        /// </summary>
        public void Plant(IReadOnlyList<FloraInstance> placed)
        {
            planted = PlantedTree.Pack(placed ?? throw new System.ArgumentNullException(nameof(placed)));
            MarkDirty();
        }
        /// <summary>Where the trees stand; laid out on first use, so an editor script can read it before the first frame.</summary>
        public IReadOnlyList<FloraInstance> Trees
        {
            get
            {
                EnsureLaidOut();
                return trees;
            }
        }

        public Material BarkMaterial
        {
            get => barkMaterial;
            set { barkMaterial = value; MarkDirty(); }
        }

        public Material LeafMaterial
        {
            get => leafMaterial;
            set { leafMaterial = value; MarkDirty(); }
        }

        public Terrain Terrain
        {
            get => terrain;
            set { terrain = value; MarkDirty(); }
        }

        public float AreaSize
        {
            get => areaSize;
            set { areaSize = Mathf.Max(1f, value); MarkDirty(); }
        }

        public float BarkTile
        {
            get => barkTile;
            set { barkTile = Mathf.Max(0.05f, value); MarkDirty(); }
        }

        /// <summary>Grow and lay out the trees again, for example after the shape or the scatter changed.</summary>
        public void Rebuild() => MarkDirty();

        private void Reset()
        {
#if UNITY_EDITOR
            cullCompute = UnityEditor.AssetDatabase.LoadAssetAtPath<ComputeShader>(CullComputePath);
#endif
        }

        private void OnValidate() => MarkDirty();

        private void OnEnable() => MarkDirty();

        private void OnDisable() => Release();

        private void LateUpdate()
        {
            EnsureBuilt();
            var camera = viewer != null ? viewer : Camera.main;
            if (gpu == null || camera == null || barkMaterial == null || leafMaterial == null) return;
            var crownReach = Mathf.Max(shape.height * Half, shape.height * shape.crownWidth * Half) + shape.clusterRadius;
            // With a shadow layer the trees themselves cast nothing, and none is kept outside the view for its shadow.
            var settings = new FloraDrawSettings(fineDistance, mediumDistance, coarseDistance, maxDistance, fadeDistance,
                shadowLayer ? 0f : shadowMargin, shadowLayer ? 0 : shadowLevels, crownReach, shape.height * Half);
            var shadowRange = shadowLayer ? FloraShadowReach.InScene(drawBounds.size.y) : 0f;
            var seen = gpu.CanSee(camera, settings);
            var casting = shadowLayer && gpu.CastsShadows(camera, shadowRange);
            // Trees out of view or too far draw nothing: their materials can wait.
            if (!seen && !casting) return;
            PrepareMaterials();
            if (seen) gpu.Draw(camera, settings, drawMaterials, drawBounds, gameObject.layer);
            if (casting) gpu.DrawShadowLayer(camera, shadowRange, settings, drawMaterials, drawBounds, gameObject.layer);
        }

        private void MarkDirty()
        {
            dirty = true;
            laidOut = false;
        }

        // Grows the variants and stands the trees, each turned so that no branch reaches into the ground.
        private void EnsureLaidOut()
        {
            if (laidOut) return;
            laidOut = true;
            shape.Validate();
            skeletons.Clear();
            for (var variant = 0; variant < variants; variant++)
                skeletons.Add(new TreeSkeleton(shape, seed + (uint)(variant + 1) * VariantSeedStep));
            trees.Clear();
            foreach (var tree in planted.Count > 0 ? PlantedTree.Unpack(planted, variants) : FloraScatter.Scatter(Area(), scatter, variants, seed, HeightAt, _ => 1f))
                if (TreeGroundCheck.TryClear(tree, skeletons[(int)tree.Variant], shape, HeightAt, out var cleared))
                    trees.Add(cleared);
            trees.Sort((first, second) => first.Variant.CompareTo(second.Variant));
        }

        private void PrepareMaterials()
        {
            barkMaterial.SetFloat(TreeHeightId, shape.height);
            leafMaterial.SetFloat(TreeHeightId, shape.height);
            motion.ApplyTo(barkMaterial);
            motion.ApplyTo(leafMaterial);
            ApplyGround(barkMaterial);
            ApplyGround(leafMaterial);
            drawMaterials.Clear();
            drawMaterials.Add(barkMaterial);
            drawMaterials.Add(leafMaterial);
            if (impostor == null) return;
            // The far picture lights like the leaves: it takes their light settings every frame, so sliders reach it.
            impostorMaterial.CopyPropertiesFromMaterial(leafMaterial);
            impostor.ApplyTo(impostorMaterial);
            drawMaterials.Add(impostorMaterial);
        }

        private void EnsureBuilt()
        {
            if (!dirty) return;
            dirty = false;
            EnsureLaidOut();
            Release();
            if (solidStems && Application.isPlaying) colliders.Build(transform, trees, skeletons, shape, Details[0].BarkSides);
            drawBounds = DrawBoundsOf(trees, shape, transform.position);
            if (trees.Count == 0 || cullCompute == null || !SystemInfo.supportsComputeShaders) return;

            var builder = new TreeMeshBuilder();
            for (var variant = 0; variant < variants; variant++)
            {
                foreach (var detail in Details) builder.AddTree(skeletons[variant], shape, detail, barkTile);
                builder.AddEmptyLevel();
            }

            barkMesh = builder.BuildBark($"{name} bark");
            leafMesh = builder.BuildLeaves($"{name} leaves");
            barkMesh.hideFlags = HideFlags.HideAndDontSave;
            leafMesh.hideFlags = HideFlags.HideAndDontSave;
            var parts = new List<Mesh> { barkMesh, leafMesh };
            BakeImpostor(parts);
            if (impostor != null) parts.Add(impostor.Cards);
            // The shadow layer is the coarsest mesh: its outline is the tree's, and it is the cheapest to draw.
            gpu = new FloraGpuRenderer(parts, cullCompute, trees, variants, DetailLevels,
                shadowLayer ? Details.Length - 1 : FloraGpuRenderer.NoShadowLayer);
        }

        // Beyond the coarse distance each tree is its far picture; without the shader or materials far trees are not drawn.
        private void BakeImpostor(IReadOnlyList<Mesh> parts)
        {
            var shader = impostorShader != null ? impostorShader : Shader.Find(ImpostorShaderName);
            if (shader == null || barkMaterial == null || leafMaterial == null) return;
            barkMaterial.SetFloat(TreeHeightId, shape.height);
            leafMaterial.SetFloat(TreeHeightId, shape.height);
            var background = leafMaterial.HasProperty(BaseColorId) ? leafMaterial.GetColor(BaseColorId) * ImpostorBackgroundShare : Color.black;
            impostor = FloraImpostorBaker.Bake(parts, new[] { barkMaterial, leafMaterial }, variants, DetailLevels, impostorFrames,
                impostorResolution, background);
            impostorMaterial = new Material(shader) { enableInstancing = true, hideFlags = HideFlags.HideAndDontSave };
        }

        // Litter lies on the terrain: the shaders read its heights.
        private void ApplyGround(Material material)
        {
            var heights = terrain != null && terrain.terrainData != null ? terrain.terrainData.heightmapTexture : null;
            if (heights == null)
            {
                material.SetVector(GroundOriginId, Vector4.zero);
                return;
            }

            var origin = terrain.GetPosition();
            material.SetTexture(GroundHeightmapId, heights);
            material.SetVector(GroundOriginId, new Vector4(origin.x, origin.y, origin.z, 1f));
            material.SetVector(GroundSizeId, terrain.terrainData.size);
        }

        private Rect Area()
        {
            var centre = transform.position;
            var half = areaSize * Half;
            return new Rect(centre.x - half, centre.z - half, areaSize, areaSize);
        }

        private float HeightAt(Vector2 point) =>
            terrain != null
                ? terrain.SampleHeight(new Vector3(point.x, 0f, point.y)) + terrain.transform.position.y
                : transform.position.y;

        /// <summary>
        /// A box round every tree laid out, scattered or planted. Unity skips a whole draw whose box is out of view, so a
        /// tree outside it would vanish while it stands on screen.
        /// </summary>
        internal static Bounds DrawBoundsOf(IReadOnlyList<FloraInstance> trees, TreeShape shape, Vector3 fallback)
        {
            if (trees.Count == 0) return new Bounds(fallback, Vector3.zero);
            var bounds = new Bounds(trees[0].Position, Vector3.zero);
            foreach (var tree in trees)
            {
                var reach = shape.BoundingRadius * tree.Scale * Mathf.Max(1f, tree.HeightScale);
                var middle = tree.Position + Vector3.up * (shape.height * Half * tree.Scale * tree.HeightScale);
                bounds.Encapsulate(new Bounds(middle, Vector3.one * (reach + reach)));
            }

            return bounds;
        }

        private void Release()
        {
            colliders.Clear();
            gpu?.Dispose();
            impostor?.Dispose();
            gpu = null;
            impostor = null;
            if (impostorMaterial != null) DestroyImmediate(impostorMaterial);
            impostorMaterial = null;
            if (barkMesh != null) DestroyImmediate(barkMesh);
            if (leafMesh != null) DestroyImmediate(leafMesh);
            barkMesh = null;
            leafMesh = null;
        }
    }
}
