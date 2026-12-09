using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>
    /// Columnar cacti standing one by one, far apart, over an area around this object. Each cactus is built in code from <see cref="Shape"/> at its own height,
    /// in four details, and drawn by Unity's own <see cref="LODGroup"/> and camera culling. Meant for a few dozen large
    /// plants; hundreds of them want Flora's GPU culling instead. Cacti do not sway or give way: capsules follow every column
    /// and arm, so walkers bump into them and go around, and cannot jump onto them.
    /// </summary>
    [ExecuteAlways]
    public sealed class FloraCacti : MonoBehaviour
    {
        private const uint DefaultSeed = 11u;
        private const float DefaultAreaSize = 140f;
        private const float DefaultFineDistance = 20f;
        // The shader fades the ribs out by 25 m, so ribbed geometry ends soon after.
        private const float DefaultMediumDistance = 40f;
        private const float DefaultCoarseDistance = 120f;
        private const float DefaultFieldOfView = 60f;
        private const float LevelFadeWidth = 0.1f;
        private const float Half = 0.5f;
        private const string RootName = "Cacti";
        // A walker that jumps a metre and steps up 0.4 m cannot get its feet above this, metres.
        private const float DefaultSolidUpTo = 2.5f;
        private const int DefaultCount = 12;
        private const float DefaultSpacing = 20f;
        private const float DefaultSmallest = 0.5f;

        // Ribs in the outline near; only the ridges, then a plain column, farther away.
        private static readonly CactusDetail[] Details =
        {
            new CactusDetail(4, 0, 0.12f, 8f, 6),
            new CactusDetail(2, 0, 0.3f, 15f, 3),
            new CactusDetail(0, 14, 0.6f, 20f, 2),
            new CactusDetail(0, 8, 1.4f, 35f, 1)
        };

        [SerializeField] private CactusShape shape = new CactusShape();
        [Tooltip("Cacti stand alone, far apart; sizes are shares of the full-grown shape's height.")]
        [SerializeField] private FloraScatterSettings scatter = new FloraScatterSettings
        {
            alone = true, groupCount = DefaultCount, spacing = DefaultSpacing, minScale = DefaultSmallest, maxScale = 1f
        };
        [SerializeField] private uint seed = DefaultSeed;
        [Tooltip("Cacti stand inside a square of this size around the object, metres.")]
        [SerializeField, Min(1f)] private float areaSize = DefaultAreaSize;
        [Tooltip("A circle, xz centre and radius, left free of cacti.")]
        [SerializeField] private Vector3 clearing;
        [Tooltip("Cacti of another kind already standing here; these keep the spacing from them too.")]
        [SerializeField] private FloraCacti keepAwayFrom;
        [Tooltip("Ground under the cacti; empty puts them at the object's height.")]
        [SerializeField] private Terrain terrain;
        [Tooltip("Capsules along every column and arm, so walkers cannot pass through.")]
        [SerializeField] private bool colliders = true;
        [Tooltip("The low part of each stem is wrapped in an invisible hull this high over the ground beside it, so a walker cannot jump onto it, metres.")]
        [SerializeField, Min(0f)] private float solidUpTo = DefaultSolidUpTo;

        [Header("Drawing")]
        [SerializeField] private Material material;
        [Tooltip("Detail distances are worked out for this camera's field of view; empty means the main camera.")]
        [SerializeField] private Camera viewer;
        [SerializeField, Min(0f)] private float fineDistance = DefaultFineDistance;
        [SerializeField, Min(0f)] private float mediumDistance = DefaultMediumDistance;
        [SerializeField, Min(0f)] private float coarseDistance = DefaultCoarseDistance;

        private readonly List<FloraInstance> plants = new List<FloraInstance>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private GameObject root;
        private bool dirty = true;

        public CactusShape Shape => shape;
        public FloraScatterSettings Scatter => scatter;

        /// <summary>The cacti on the ground; each one's <see cref="FloraInstance.Variant"/> is the number it grows from.</summary>
        public IReadOnlyList<FloraInstance> Plants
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

        /// <summary>Height of a cactus on the ground, metres.</summary>
        public float HeightOf(int plant) => HeightOf(Plants[plant]);

        /// <summary>Lay the cacti out and build them again, for example after the shape or the scatter changed.</summary>
        public void Rebuild() => dirty = true;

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
            var keepAway = new List<Vector3>();
            if (keepAwayFrom != null && keepAwayFrom != this)
                foreach (var other in keepAwayFrom.Plants) keepAway.Add(other.Position);
            var laidOut = FloraScatter.Scatter(Area(), scatter, FloraScatter.EveryPlantItsOwn, seed, HeightAt,
                spot => MayStand(spot, keepAway) ? 1f : 0f);
            Release();
            plants.AddRange(laidOut);
            root = new GameObject(RootName) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            for (var plant = 0; plant < plants.Count; plant++) Grow(plant);
        }

        private void Grow(int index)
        {
            var plant = plants[index];
            var stems = CactusGrowth.Grow(shape, HeightOf(plant), plant.Variant);
            var cactus = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            cactus.transform.SetParent(root.transform, false);
            cactus.transform.SetPositionAndRotation(plant.Position, Quaternion.Euler(0f, plant.Yaw * Mathf.Rad2Deg, 0f));
            var levels = new LOD[Details.Length];
            var bounds = new Bounds();
            for (var level = 0; level < Details.Length; level++)
            {
                var builder = new CactusMeshBuilder();
                foreach (var stem in stems) builder.AddStem(stem, shape, Details[level]);
                var mesh = builder.Build($"{name} cactus {index} detail {level}");
                mesh.hideFlags = HideFlags.HideAndDontSave;
                meshes.Add(mesh);
                if (level == 0) bounds = mesh.bounds;
                levels[level] = new LOD(0f, new Renderer[] { DetailRenderer(cactus, mesh) });
            }

            var group = cactus.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = false;
            // Size from the finest mesh: RecalculateBounds on a cactus built this frame can still see empty renderers.
            var size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            group.localReferencePoint = bounds.center;
            group.size = size;
            group.SetLODs(WithDistances(levels, size));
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
            // The coarsest level has no end: far away a cactus gets simpler but never vanishes.
            var ends = new[] { fineDistance, mediumDistance, coarseDistance, 0f };
            for (var level = 0; level < levels.Length; level++)
            {
                levels[level].screenRelativeTransitionHeight = ends[level] > 0f ? ScreenHeightAt(ends[level]) : 0f;
                levels[level].fadeTransitionWidth = LevelFadeWidth;
            }
            return levels;
        }

        private void AddColliders(GameObject cactus, List<CactusStem> stems) =>
            meshes.AddRange(CactusColliders.Add(stems, solidUpTo, local => GroundUnder(cactus, local), partName => DetailPart(cactus, partName)));

        /// <returns>The ground under a point of the cactus, metres above its foot; never below the foot.</returns>
        private float GroundUnder(GameObject cactus, Vector3 local)
        {
            var world = cactus.transform.TransformPoint(local);
            return Mathf.Max(0f, HeightAt(new Vector2(world.x, world.z)) - cactus.transform.position.y);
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

        private float HeightOf(FloraInstance plant) => plant.Scale * plant.HeightScale * shape.height;

        /// <summary>Outside the clearing and the spacing away from the other kind's cacti.</summary>
        private bool MayStand(Vector2 spot, List<Vector3> keepAway)
        {
            if (Vector2.Distance(spot, new Vector2(clearing.x, clearing.y)) < clearing.z) return false;
            foreach (var other in keepAway)
                if (Vector2.Distance(spot, new Vector2(other.x, other.z)) < scatter.spacing) return false;
            return true;
        }

        private void Release()
        {
            if (root != null) DestroyImmediate(root);
            root = null;
            foreach (var mesh in meshes)
                if (mesh != null) DestroyImmediate(mesh);
            meshes.Clear();
            plants.Clear();
        }
    }
}
