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
        private const string ColumnName = "Column";
        // Colliders follow a bent stem in straight pieces this long, metres: short enough to stay inside an arm's bend.
        private const float ColliderPiece = 0.6f;
        // A walker that jumps a metre and steps up 0.4 m cannot get its feet above this, metres.
        private const float DefaultSolidUpTo = 2.5f;

        // Ribs in the outline near; only the ridges, then a plain column, farther away.
        private static readonly CactusDetail[] Details =
        {
            new CactusDetail(4, 0, 0.12f, 8f, 6),
            new CactusDetail(2, 0, 0.3f, 15f, 3),
            new CactusDetail(0, 14, 0.6f, 20f, 2),
            new CactusDetail(0, 8, 1.4f, 35f, 1)
        };

        [SerializeField] private CactusShape shape = new CactusShape();
        [SerializeField] private CactusScatterSettings scatter = new CactusScatterSettings();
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
        [Tooltip("A stem lower than this keeps an invisible capsule above it up to this height over the foot, so a walker cannot jump onto it, metres.")]
        [SerializeField, Min(0f)] private float solidUpTo = DefaultSolidUpTo;

        [Header("Drawing")]
        [SerializeField] private Material material;
        [Tooltip("Detail distances are worked out for this camera's field of view; empty means the main camera.")]
        [SerializeField] private Camera viewer;
        [SerializeField, Min(0f)] private float fineDistance = DefaultFineDistance;
        [SerializeField, Min(0f)] private float mediumDistance = DefaultMediumDistance;
        [SerializeField, Min(0f)] private float coarseDistance = DefaultCoarseDistance;

        private readonly List<CactusPlant> plants = new List<CactusPlant>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private GameObject root;
        private bool dirty = true;

        public CactusShape Shape => shape;
        public CactusScatterSettings Scatter => scatter;

        public IReadOnlyList<CactusPlant> Plants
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
        public float HeightOf(int plant) => Plants[plant].Height;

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
            var laidOut = CactusScatter.Scatter(Area(), scatter, seed, HeightAt, keepAway, clearing);
            Release();
            plants.AddRange(laidOut);
            root = new GameObject(RootName) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            for (var plant = 0; plant < plants.Count; plant++) Grow(plant);
        }

        private void Grow(int index)
        {
            var plant = plants[index];
            var stems = CactusGrowth.Grow(shape, plant.Height, plant.Seed);
            var cactus = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            cactus.transform.SetParent(root.transform, false);
            cactus.transform.SetPositionAndRotation(plant.Position, Quaternion.Euler(0f, plant.YawDegrees, 0f));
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

        private void AddColliders(GameObject cactus, List<CactusStem> stems)
        {
            foreach (var stem in stems)
            {
                var axis = stem.Axis;
                var start = 0;
                while (start < axis.Count - 1)
                {
                    var end = start + 1;
                    while (end < axis.Count - 1 && Vector3.Distance(axis[start], axis[end + 1]) <= ColliderPiece) end++;
                    AddCapsule(cactus, axis[start], axis[end], stem.Radius);
                    start = end;
                }

                var top = axis[axis.Count - 1];
                if (top.y < solidUpTo) AddCapsule(cactus, top, new Vector3(top.x, solidUpTo, top.z), stem.Radius);
            }
        }

        private void AddCapsule(GameObject cactus, Vector3 from, Vector3 to, float radius)
        {
            var body = DetailPart(cactus, ColumnName);
            body.transform.localPosition = (from + to) * Half;
            body.transform.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
            var capsule = body.AddComponent<CapsuleCollider>();
            capsule.radius = radius;
            // A capsule's height counts its round ends, so the pieces overlap by a radius at each joint.
            capsule.height = Vector3.Distance(from, to) + radius + radius;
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
        }
    }
}
