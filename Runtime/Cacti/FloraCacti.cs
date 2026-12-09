using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>
    /// Columnar cacti over an area around this object, laid out by <see cref="BushScatter"/> as lone plants far apart
    /// (groups of one with a group spacing). Each cactus is built in code from <see cref="Shape"/> at its own height,
    /// in four details, and drawn by Unity's own <see cref="LODGroup"/> and camera culling. Meant for a few dozen large
    /// plants; hundreds of them want Flora's GPU culling instead. Cacti do not sway or give way: each column from the
    /// ground has a capsule collider, so walkers go around.
    /// </summary>
    [ExecuteAlways]
    public sealed class FloraCacti : MonoBehaviour
    {
        // Heights are picked through the scatter's variant number: this many steps between the lowest and the highest.
        private const int HeightSteps = 64;
        private const uint DefaultSeed = 11u;
        private const uint PlantSeedStep = 7919u;
        private const float DefaultAreaSize = 140f;
        private const float DefaultMinHeight = 3f;
        private const float DefaultMaxHeight = 8f;
        private const float DefaultFineDistance = 20f;
        private const float DefaultMediumDistance = 60f;
        private const float DefaultCoarseDistance = 150f;
        private const float DefaultMaxDistance = 300f;
        private const float DefaultFadeDistance = 30f;
        private const float DefaultFieldOfView = 60f;
        private const float LevelFadeWidth = 0.1f;
        private const float Half = 0.5f;
        private const int LoneCount = 12;
        private const float LoneSpacing = 20f;
        private const float LoneMinScale = 0.9f;
        private const float LoneMaxScale = 1.1f;
        private const string RootName = "Cacti";
        private const string ColumnName = "Column";

        // Ribs in the outline near; only the ridges, then a plain column, farther away.
        private static readonly CactusDetail[] Details =
        {
            new CactusDetail(4, 0, 0.12f, 8f, 5),
            new CactusDetail(2, 0, 0.3f, 15f, 3),
            new CactusDetail(0, 12, 0.7f, 25f, 2),
            new CactusDetail(0, 7, 1.5f, 40f, 1)
        };

        [SerializeField] private CactusShape shape = new CactusShape();
        [SerializeField] private BushScatterSettings scatter = LoneScatter();
        [SerializeField, Min(0.1f)] private float minHeight = DefaultMinHeight;
        [SerializeField, Min(0.1f)] private float maxHeight = DefaultMaxHeight;
        [SerializeField] private uint seed = DefaultSeed;
        [Tooltip("Cacti stand inside a square of this size around the object, metres.")]
        [SerializeField, Min(1f)] private float areaSize = DefaultAreaSize;
        [Tooltip("A circle, xz centre and radius, left free of cacti.")]
        [SerializeField] private Vector3 clearing;
        [Tooltip("Cacti of another kind already standing here; these keep the group spacing from them too.")]
        [SerializeField] private FloraCacti keepAwayFrom;
        [Tooltip("Ground under the cacti; empty puts them at the object's height.")]
        [SerializeField] private Terrain terrain;
        [Tooltip("Capsules around the columns, so walkers cannot pass through.")]
        [SerializeField] private bool colliders = true;

        [Header("Drawing")]
        [SerializeField] private Material material;
        [Tooltip("Detail distances are worked out for this camera's field of view; empty means the main camera.")]
        [SerializeField] private Camera viewer;
        [SerializeField, Min(0f)] private float fineDistance = DefaultFineDistance;
        [SerializeField, Min(0f)] private float mediumDistance = DefaultMediumDistance;
        [SerializeField, Min(0f)] private float coarseDistance = DefaultCoarseDistance;
        [SerializeField, Min(0f)] private float maxDistance = DefaultMaxDistance;
        [Tooltip("Over this last stretch before the max distance cacti dissolve instead of popping out.")]
        [SerializeField, Min(0.01f)] private float fadeDistance = DefaultFadeDistance;

        private readonly List<BushInstance> plants = new List<BushInstance>();
        private readonly List<float> heights = new List<float>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private GameObject root;
        private bool dirty = true;

        public CactusShape Shape => shape;
        public BushScatterSettings Scatter => scatter;

        public IReadOnlyList<BushInstance> Plants
        {
            get
            {
                EnsureBuilt();
                return plants;
            }
        }

        public Material Material { get => material; set { material = value; dirty = true; } }
        public Terrain Terrain { get => terrain; set { terrain = value; dirty = true; } }
        public Camera Viewer { get => viewer; set { viewer = value; dirty = true; } }
        public float AreaSize { get => areaSize; set { areaSize = Mathf.Max(1f, value); dirty = true; } }
        public Vector3 Clearing { get => clearing; set { clearing = value; dirty = true; } }
        public FloraCacti KeepAwayFrom { get => keepAwayFrom; set { keepAwayFrom = value; dirty = true; } }
        public uint Seed { get => seed; set { seed = value; dirty = true; } }
        public float MinHeight { get => minHeight; set { minHeight = value; dirty = true; } }
        public float MaxHeight { get => maxHeight; set { maxHeight = value; dirty = true; } }

        /// <summary>Height of a cactus on the ground, metres.</summary>
        public float HeightOf(int plant)
        {
            EnsureBuilt();
            return heights[plant];
        }

        /// <summary>Lay the cacti out and build them again, for example after the shape or the scatter changed.</summary>
        public void Rebuild() => dirty = true;

        /// <summary>Lone plants far apart, each a little bigger or smaller.</summary>
        public static BushScatterSettings LoneScatter() => new BushScatterSettings
        {
            groupCount = LoneCount, minTufts = 1, maxTufts = 1, groupRadius = 0f, groupSpacing = LoneSpacing,
            minScale = LoneMinScale, maxScale = LoneMaxScale, heightVariation = 0f, rimShrink = 0f
        };

        private void OnValidate() => dirty = true;

        private void OnEnable() => dirty = true;

        private void OnDisable() => Release();

        private void Update() => EnsureBuilt();

        private void EnsureBuilt()
        {
            if (!dirty) return;
            dirty = false;
            // Check and lay out before letting go of the old cacti: a broken setting then leaves the last good ones.
            shape.Validate();
            if (minHeight > maxHeight) throw new InvalidOperationException("The lowest cactus is set above the highest.");
            var keepAway = new List<Vector3>();
            if (keepAwayFrom != null && keepAwayFrom != this)
                foreach (var other in keepAwayFrom.Plants) keepAway.Add(other.Position);
            var laidOut = BushScatter.Scatter(Area(), scatter, HeightSteps, seed, HeightAt, point => ChanceAt(point, keepAway));
            Release();
            plants.AddRange(laidOut);
            root = new GameObject(RootName) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            for (var plant = 0; plant < plants.Count; plant++) Grow(plant);
        }

        private void Grow(int index)
        {
            var plant = plants[index];
            var height = Mathf.Lerp(minHeight, maxHeight, (float)plant.Variant / (HeightSteps - 1)) * plant.Scale;
            heights.Add(height);
            var stems = CactusGrowth.Grow(shape, height, seed + (uint)(index + 1) * PlantSeedStep);
            var cactus = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            cactus.transform.SetParent(root.transform, false);
            cactus.transform.SetPositionAndRotation(plant.Position, Quaternion.Euler(0f, plant.Yaw * Mathf.Rad2Deg, 0f));
            var levels = new LOD[Details.Length];
            for (var level = 0; level < Details.Length; level++)
            {
                var builder = new CactusMeshBuilder();
                foreach (var stem in stems) builder.AddStem(stem, shape.ribs, shape.ribDepth, Details[level]);
                var mesh = builder.Build($"{name} cactus {index} detail {level}");
                mesh.hideFlags = HideFlags.HideAndDontSave;
                meshes.Add(mesh);
                levels[level] = new LOD(0f, new Renderer[] { DetailRenderer(cactus, mesh) });
            }

            var group = cactus.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = false;
            group.SetLODs(levels);
            group.RecalculateBounds();
            group.SetLODs(WithDistances(levels, group.size));
            if (colliders) AddColliders(cactus, stems);
        }

        private GameObject DetailPart(GameObject cactus, string partName)
        {
            var part = new GameObject(partName) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            part.transform.SetParent(cactus.transform, false);
            return part;
        }

        private Renderer DetailRenderer(GameObject cactus, Mesh mesh)
        {
            var part = DetailPart(cactus, mesh.name);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return renderer;
        }

        /// <summary>Unity switches detail by how tall a cactus looks on screen; these heights match the distances.</summary>
        private LOD[] WithDistances(LOD[] levels, float size)
        {
            var camera = viewer != null ? viewer : Camera.main;
            var fieldOfView = camera != null ? camera.fieldOfView : DefaultFieldOfView;
            var halfAngle = Mathf.Tan(fieldOfView * Half * Mathf.Deg2Rad);
            float ScreenHeightAt(float distance) => size * Half / (distance * halfAngle) * QualitySettings.lodBias;
            var ends = new[] { fineDistance, mediumDistance, coarseDistance, maxDistance };
            for (var level = 0; level < levels.Length; level++)
            {
                levels[level].screenRelativeTransitionHeight = ScreenHeightAt(ends[level]);
                levels[level].fadeTransitionWidth = LevelFadeWidth;
            }

            // The farthest level dissolves over the last fade stretch.
            var last = levels.Length - 1;
            levels[last].fadeTransitionWidth = Mathf.Clamp01(fadeDistance / Mathf.Max(fadeDistance, maxDistance - coarseDistance));
            return levels;
        }

        private void AddColliders(GameObject cactus, List<CactusStem> stems)
        {
            foreach (var stem in stems)
            {
                // Arms are above a walker's head; only columns from the ground stand in the way.
                if (stem.NeckAt > 0f) continue;
                var body = DetailPart(cactus, ColumnName);
                body.transform.localPosition = (stem.Base + stem.Top) * Half;
                body.transform.localRotation = Quaternion.FromToRotation(Vector3.up, stem.Top - stem.Base);
                var capsule = body.AddComponent<CapsuleCollider>();
                capsule.radius = stem.Radius;
                capsule.height = Vector3.Distance(stem.Base, stem.Top);
            }
        }

        private float ChanceAt(Vector2 point, List<Vector3> keepAway)
        {
            if (Vector2.Distance(point, new Vector2(clearing.x, clearing.y)) < clearing.z) return 0f;
            foreach (var other in keepAway)
                if (Vector2.Distance(point, new Vector2(other.x, other.z)) < scatter.groupSpacing) return 0f;
            return 1f;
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

        private void Release()
        {
            if (root != null) DestroyImmediate(root);
            root = null;
            foreach (var mesh in meshes)
                if (mesh != null) DestroyImmediate(mesh);
            meshes.Clear();
            plants.Clear();
            heights.Clear();
        }
    }
}
