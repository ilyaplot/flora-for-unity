using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// A grove of one kind of tree or branchy bush around this object, laid out by <see cref="BushScatter"/>. The trees are grown in code from
    /// <see cref="Shape"/>, a few variants so neighbours differ, built at three detail levels and drawn on the GPU
    /// without a GameObject per tree: bark with one material, leaves with another. Furthest away each tree is a flat
    /// picture of itself, baked from several sides when the grove is built and lit by the scene's sun. They sway with the scene's
    /// <see cref="FloraWind"/>: the stem slowly and little, the limbs faster, the leaves tremble; pushes bend limbs and
    /// leaves and hardly the stem.
    /// </summary>
    [ExecuteAlways]
    public sealed class FloraTrees : MonoBehaviour
    {
        private const int DetailLevels = 4;
        private const int DefaultVariants = 4;
        private const uint DefaultSeed = 11u;
        private const float DefaultAreaSize = 1f;
        private const float DefaultBarkTile = 1.2f;
        private const float DefaultFineDistance = 30f;
        private const float DefaultMediumDistance = 70f;
        private const float DefaultCoarseDistance = 140f;
        private const float DefaultMaxDistance = 300f;
        private const float DefaultFadeDistance = 30f;
        private const float DefaultShadowMargin = 15f;
        private const int DefaultShadowLevels = 3;
        private const float Half = 0.5f;
        private const uint VariantSeedStep = 7919u;
        private const int DefaultImpostorFrames = 8;
        private const int DefaultImpostorResolution = 256;
        private const string CullComputePath = "Packages/com.ilyaplot.flora/Runtime/Bushes/Shaders/BushCull.compute";
        private const string ImpostorShaderName = "Flora/TreeImpostor";

        private static readonly int TreeHeightId = Shader.PropertyToID("_TreeHeight");
        private static readonly int ImpostorAlbedoId = Shader.PropertyToID("_ImpostorAlbedo");
        private static readonly int ImpostorNormalId = Shader.PropertyToID("_ImpostorNormal");
        private static readonly int ImpostorLayoutId = Shader.PropertyToID("_ImpostorLayout");

        private static readonly TreeDetail[] Details =
        {
            new TreeDetail(8, 0f, 1),
            new TreeDetail(6, 0.02f, 2),
            new TreeDetail(4, 0.045f, 4)
        };

        [SerializeField] private TreeShape shape = new TreeShape();
        [SerializeField] private TreeMotion motion = new TreeMotion();
        [Tooltip("How the trees stand: a grove is one group with wide spacing, a thicket several small groups.")]
        [SerializeField] private BushScatterSettings scatter = new BushScatterSettings();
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
        [Tooltip("How many detail levels cast shadows, from the finest.")]
        [SerializeField, Range(0, DetailLevels)] private int shadowLevels = DefaultShadowLevels;

        [Header("Far Pictures")]
        [Tooltip("Beyond the coarse distance each tree is a flat picture; empty finds Flora/TreeImpostor.")]
        [SerializeField] private Shader impostorShader;
        [Tooltip("Sides each tree is baked from: more turns more smoothly as you walk round it.")]
        [SerializeField, Range(4, 16)] private int impostorFrames = DefaultImpostorFrames;
        [Tooltip("Size of one baked picture, pixels.")]
        [SerializeField, Range(64, 1024)] private int impostorResolution = DefaultImpostorResolution;

        private readonly List<BushInstance> trees = new List<BushInstance>();
        private Mesh barkMesh;
        private Mesh leafMesh;
        private BushGpuRenderer barkGpu;
        private BushGpuRenderer leafGpu;
        private BushGpuRenderer impostorGpu;
        private TreeImpostor impostor;
        private Material impostorMaterial;
        private Bounds drawBounds;
        private bool dirty = true;

        public TreeShape Shape => shape;
        public TreeMotion Motion => motion;
        public BushScatterSettings Scatter => scatter;
        public IReadOnlyList<BushInstance> Trees => trees;

        public Material BarkMaterial
        {
            get => barkMaterial;
            set { barkMaterial = value; dirty = true; }
        }

        public Material LeafMaterial
        {
            get => leafMaterial;
            set { leafMaterial = value; dirty = true; }
        }

        public Terrain Terrain
        {
            get => terrain;
            set { terrain = value; dirty = true; }
        }

        public float AreaSize
        {
            get => areaSize;
            set { areaSize = Mathf.Max(1f, value); dirty = true; }
        }

        public float BarkTile
        {
            get => barkTile;
            set { barkTile = Mathf.Max(0.05f, value); dirty = true; }
        }

        /// <summary>Grow and lay out the trees again, for example after the shape or the scatter changed.</summary>
        public void Rebuild() => dirty = true;

        private void Reset()
        {
#if UNITY_EDITOR
            cullCompute = UnityEditor.AssetDatabase.LoadAssetAtPath<ComputeShader>(CullComputePath);
#endif
        }

        private void OnValidate() => dirty = true;

        private void OnEnable() => dirty = true;

        private void OnDisable() => Release();

        private void LateUpdate()
        {
            EnsureBuilt();
            var camera = viewer != null ? viewer : Camera.main;
            if (barkGpu == null || camera == null || barkMaterial == null || leafMaterial == null) return;
            barkMaterial.SetFloat(TreeHeightId, shape.height);
            leafMaterial.SetFloat(TreeHeightId, shape.height);
            motion.ApplyTo(barkMaterial);
            motion.ApplyTo(leafMaterial);
            var crownReach = Mathf.Max(shape.height * Half, shape.height * shape.crownWidth * Half) + shape.clusterRadius;
            var settings = new BushDrawSettings(fineDistance, mediumDistance, coarseDistance, maxDistance, fadeDistance, shadowMargin,
                shadowLevels, crownReach, shape.height * Half);
            barkGpu.Draw(camera, settings, barkMaterial, drawBounds, gameObject.layer);
            leafGpu.Draw(camera, settings, leafMaterial, drawBounds, gameObject.layer);
            if (impostorGpu == null) return;
            // The far picture lights like the leaves: it takes their light settings every frame, so sliders reach it.
            impostorMaterial.CopyPropertiesFromMaterial(leafMaterial);
            impostorMaterial.SetTexture(ImpostorAlbedoId, impostor.Albedo);
            impostorMaterial.SetTexture(ImpostorNormalId, impostor.Normal);
            impostorMaterial.SetVector(ImpostorLayoutId, new Vector4(impostor.Frames, impostor.Rows, 0f, 0f));
            impostorGpu.Draw(camera, settings, impostorMaterial, drawBounds, gameObject.layer);
        }

        private void EnsureBuilt()
        {
            if (!dirty) return;
            dirty = false;
            shape.Validate();
            var laidOut = BushScatter.Scatter(Area(), scatter, variants, seed, HeightAt, _ => 1f);
            laidOut.Sort((first, second) => first.Variant.CompareTo(second.Variant));
            Release();
            trees.Clear();
            trees.AddRange(laidOut);
            drawBounds = DrawBounds();
            if (trees.Count == 0 || cullCompute == null || !SystemInfo.supportsComputeShaders) return;

            var builder = new TreeMeshBuilder();
            for (var variant = 0; variant < variants; variant++)
            {
                var skeleton = new TreeSkeleton(shape, seed + (uint)(variant + 1) * VariantSeedStep);
                foreach (var detail in Details) builder.AddTree(skeleton, shape, detail, barkTile);
                builder.AddEmptyLevel();
            }

            barkMesh = builder.BuildBark($"{name} bark");
            leafMesh = builder.BuildLeaves($"{name} leaves");
            barkMesh.hideFlags = HideFlags.HideAndDontSave;
            leafMesh.hideFlags = HideFlags.HideAndDontSave;
            barkGpu = new BushGpuRenderer(barkMesh, cullCompute, trees, variants, DetailLevels);
            leafGpu = new BushGpuRenderer(leafMesh, cullCompute, trees, variants, DetailLevels);
            BuildImpostor();
        }

        private void BuildImpostor()
        {
            var shader = impostorShader != null ? impostorShader : Shader.Find(ImpostorShaderName);
            if (shader == null || barkMaterial == null || leafMaterial == null) return;
            barkMaterial.SetFloat(TreeHeightId, shape.height);
            leafMaterial.SetFloat(TreeHeightId, shape.height);
            impostor = TreeImpostorBaker.Bake(barkMesh, leafMesh, variants, DetailLevels, barkMaterial, leafMaterial,
                impostorFrames, impostorResolution);
            impostorMaterial = new Material(shader) { enableInstancing = true, hideFlags = HideFlags.HideAndDontSave };
            impostorGpu = new BushGpuRenderer(impostor.Cards, cullCompute, trees, variants, DetailLevels);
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

        private Bounds DrawBounds()
        {
            var reach = shape.BoundingRadius * scatter.LargestScale;
            var centre = transform.position + Vector3.up * (shape.height * Half);
            var size = areaSize + (scatter.groupRadius + reach) * 2f;
            return new Bounds(centre, new Vector3(size, shape.height * scatter.LargestScale * 2f + reach, size));
        }

        private void Release()
        {
            barkGpu?.Dispose();
            leafGpu?.Dispose();
            impostorGpu?.Dispose();
            impostor?.Dispose();
            barkGpu = null;
            leafGpu = null;
            impostorGpu = null;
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
