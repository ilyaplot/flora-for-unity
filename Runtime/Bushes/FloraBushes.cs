using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// One kind of leafy tuft scattered in groups over an area around this object. The tufts are built in code from
    /// <see cref="Shape"/>, a few variants of it so neighbours differ, and drawn on the GPU without a GameObject per
    /// tuft. They bend with the scene's <see cref="FloraWind"/> and its pushes; <see cref="Overlap"/> finds the tufts
    /// a character touches.
    /// </summary>
    [ExecuteAlways]
    public sealed class FloraBushes : MonoBehaviour
    {
        private const int DetailLevels = 4;
        private const int DefaultVariants = 4;
        private const uint DefaultSeed = 7u;
        private const float DefaultAreaSize = 32f;
        private const float DefaultFineDistance = 8f;
        private const float DefaultMediumDistance = 20f;
        private const float DefaultCoarseDistance = 60f;
        // A knee-high tuft is about two pixels tall there on a 1080p screen: it shrinks away unnoticed.
        private const float DefaultMaxDistance = 300f;
        private const float DefaultFadeDistance = 30f;
        private const float DefaultShadowMargin = 1.5f;
        private const int DefaultShadowLevels = 2;
        private const float TuftMiddleShare = 0.5f;
        // Волны края видны, только если на одну волну приходится три-четыре ряда.
        private const int FineRows = 20;
        private const int FineColumns = 5;
        private const int MediumRows = 10;
        private const int MediumColumns = 3;
        private const int CoarseRows = 4;
        private const int CoarseColumns = 3;
        private const int CoarseLeafStep = 2;
        private const float CoarseWidthBoost = 1.35f;
        // Far away every second leaf is left, wider, as a flat diamond: three rows keep the arch and the widest middle,
        // two rows would lay a zero-width leaf flat on the ground. A leaf with a stalk spends one row on it.
        private const int FarRows = 4;
        private const int FarColumns = 2;
        private const int FarLeafStep = 2;
        private const float FarWidthBoost = 1.8f;
        private const uint VariantSeedStep = 7919u;
        private const string CullComputePath = "Packages/com.ilyaplot.flora/Runtime/Common/Shaders/FloraCull.compute";

        private static readonly int TuftHeightId = Shader.PropertyToID("_TuftHeight");

        private static readonly BushDetail[] Details =
        {
            new BushDetail(FineRows, FineColumns, 1, 1f, thick: true, thorns: true),
            new BushDetail(MediumRows, MediumColumns, 1, 1f, thick: true),
            new BushDetail(CoarseRows, CoarseColumns, CoarseLeafStep, CoarseWidthBoost),
            new BushDetail(FarRows, FarColumns, FarLeafStep, FarWidthBoost)
        };

        [SerializeField] private BushShape shape = new BushShape();
        [SerializeField] private FloraScatterSettings scatter = new FloraScatterSettings();
        [Tooltip("Differently built tufts of this kind; each tuft on the ground is one of them, turned and scaled.")]
        [SerializeField, Range(1, 8)] private int variants = DefaultVariants;
        [SerializeField] private uint seed = DefaultSeed;
        [Tooltip("Groups start inside a square of this size around the object, metres.")]
        [SerializeField, Min(1f)] private float areaSize = DefaultAreaSize;
        [Tooltip("Ground under the tufts; empty puts them at the object's height.")]
        [SerializeField] private Terrain terrain;
        [Tooltip("Stiff tufts nobody walks through: a capsule in each, this share of its spread wide. 0 - no colliders.")]
        [SerializeField, Range(0f, 1f)] private float solidShare;
        [Tooltip("The capsules reach at least this high, metres, so nobody jumps onto a low tuft and stands on it.")]
        [SerializeField, Min(0f)] private float solidHeight;

        [Header("Drawing")]
        [SerializeField] private Material material;
        [SerializeField] private ComputeShader cullCompute;
        [Tooltip("Culling and detail follow this camera; empty means the main camera.")]
        [SerializeField] private Camera viewer;
        [SerializeField, Min(0f)] private float fineDistance = DefaultFineDistance;
        [SerializeField, Min(0f)] private float mediumDistance = DefaultMediumDistance;
        [SerializeField, Min(0f)] private float coarseDistance = DefaultCoarseDistance;
        [SerializeField, Min(0f)] private float maxDistance = DefaultMaxDistance;
        [Tooltip("Over this last stretch before the max distance tufts shrink away instead of popping out.")]
        [SerializeField, Min(0.01f)] private float fadeDistance = DefaultFadeDistance;
        [Tooltip("Tufts this far outside the view still draw, so their shadows do not vanish at the screen edge.")]
        [SerializeField, Min(0f)] private float shadowMargin = DefaultShadowMargin;
        [Tooltip("How many detail levels cast shadows, from the finest.")]
        [SerializeField, Range(0, DetailLevels)] private int shadowLevels = DefaultShadowLevels;

        private readonly List<FloraInstance> tufts = new List<FloraInstance>();
        private readonly BushColliders colliders = new BushColliders();
        private Mesh mesh;
        private FloraGpuRenderer gpu;
        private readonly Material[] drawMaterials = new Material[1];
        private FloraGrid grid;
        private Func<Vector2, float> chanceAt = _ => 1f;
        private Bounds drawBounds;
        private bool dirty = true;

        /// <summary>Raised after the tufts were laid out again, so whoever keeps tuft numbers can drop them.</summary>
        public event Action Rebuilt;

        public BushShape Shape => shape;
        public FloraScatterSettings Scatter => scatter;
        /// <summary>Where the tufts stand; laid out on first use, so an editor script can read it before the first frame.</summary>
        public IReadOnlyList<FloraInstance> Tufts
        {
            get
            {
                EnsureBuilt();
                return tufts;
            }
        }

        /// <summary>True while the tufts have a GPU renderer, that is, are on screen.</summary>
        internal bool IsDrawing => gpu != null;

        public Material Material
        {
            get => material;
            set { material = value; dirty = true; }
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

        /// <summary>0..1, how likely a group grows at a ground point. By default anywhere in the area.</summary>
        public Func<Vector2, float> ChanceAt
        {
            set { chanceAt = value ?? throw new ArgumentNullException(nameof(value)); dirty = true; }
        }

        /// <summary>Lay the tufts out and build them again, for example after the shape or the scatter changed.</summary>
        public void Rebuild() => dirty = true;

        /// <summary>Height of a tuft's top, world Y.</summary>
        public float TopOf(int tuft) => tufts[tuft].Position.y + shape.height * tufts[tuft].Scale * tufts[tuft].HeightScale;

        /// <summary>Adds the tufts whose leaves reach into the circle to <paramref name="results"/>.</summary>
        public int Overlap(Vector3 position, float radius, List<int> results)
        {
            EnsureBuilt();
            return grid?.Overlap(position, radius, results) ?? 0;
        }

        private void Reset()
        {
#if UNITY_EDITOR
            cullCompute = UnityEditor.AssetDatabase.LoadAssetAtPath<ComputeShader>(CullComputePath);
#endif
        }

        private void OnValidate() => dirty = true;

        private void OnEnable() => dirty = true;

        private void OnDisable()
        {
            Release();
            colliders.Clear();
        }

        private void LateUpdate()
        {
            EnsureBuilt();
            var camera = viewer != null ? viewer : Camera.main;
            if (gpu == null || camera == null || material == null) return;
            material.SetFloat(TuftHeightId, shape.height);
            var settings = new FloraDrawSettings(fineDistance, mediumDistance, coarseDistance, maxDistance, fadeDistance, shadowMargin,
                shadowLevels, shape.BoundingRadius, shape.height * TuftMiddleShare);
            drawMaterials[0] = material;
            gpu.Draw(camera, settings, drawMaterials, drawBounds, gameObject.layer);
        }

        private void EnsureBuilt()
        {
            if (!dirty) return;
            dirty = false;
            // Check and lay out before letting go of the old tufts: a broken setting then leaves the last good tufts
            // on screen, and the grid keeps matching them, instead of nothing drawn and stale tuft numbers.
            shape.Validate();
            var laidOut = FloraScatter.Scatter(Area(), scatter, variants, seed, HeightAt, chanceAt);
            laidOut.Sort((first, second) => first.Variant.CompareTo(second.Variant));
            Release();
            tufts.Clear();
            tufts.AddRange(laidOut);
            grid = new FloraGrid(tufts, shape.BoundingRadius);
            drawBounds = DrawBounds();
            Rebuilt?.Invoke();
            if (Application.isPlaying) colliders.Build(transform, tufts, shape, solidShare, solidHeight);
            if (tufts.Count == 0 || cullCompute == null || !SystemInfo.supportsComputeShaders) return;

            var builder = new BushMeshBuilder();
            var variantSeeds = new uint[variants];
            for (var variant = 0; variant < variants; variant++) variantSeeds[variant] = seed + (uint)(variant + 1) * VariantSeedStep;
            builder.PlanLeaves(shape, variantSeeds);
            foreach (var variantSeed in variantSeeds)
            foreach (var detail in Details)
                builder.AddTuft(shape, variantSeed, detail);
            mesh = builder.Build($"{name} tufts");
            mesh.hideFlags = HideFlags.HideAndDontSave;
            gpu = new FloraGpuRenderer(new[] { mesh }, cullCompute, tufts, variants, DetailLevels);
        }

        private Rect Area()
        {
            var centre = transform.position;
            var half = areaSize * TuftMiddleShare;
            return new Rect(centre.x - half, centre.z - half, areaSize, areaSize);
        }

        private float HeightAt(Vector2 point) =>
            terrain != null
                ? terrain.SampleHeight(new Vector3(point.x, 0f, point.y)) + terrain.transform.position.y
                : transform.position.y;

        private Bounds DrawBounds()
        {
            var area = Area();
            var low = float.MaxValue;
            var high = float.MinValue;
            foreach (var tuft in tufts)
            {
                low = Mathf.Min(low, tuft.Position.y);
                high = Mathf.Max(high, tuft.Position.y);
            }

            var reach = shape.BoundingRadius * scatter.LargestScale * 2f + scatter.groupRadius;
            var centre = new Vector3(area.center.x, (low + high) * TuftMiddleShare, area.center.y);
            return new Bounds(centre, new Vector3(area.width + reach, high - low + reach, area.height + reach));
        }

        private void Release()
        {
            gpu?.Dispose();
            gpu = null;
            if (mesh != null) DestroyImmediate(mesh);
            mesh = null;
        }
    }
}
