using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>
    /// Columnar cacti standing one by one, far apart, over an area around this object. Each cactus is built in code
    /// from <see cref="Shape"/> at its own height, in four details for distance, and drawn without a GameObject of its
    /// own. Cacti do not sway or give way: each column from the ground has a capsule collider, so walkers go around.
    /// </summary>
    [ExecuteAlways]
    public sealed class FloraCacti : MonoBehaviour
    {
        private const uint DefaultSeed = 11u;
        private const float DefaultAreaSize = 140f;
        private const float DefaultFineDistance = 20f;
        private const float DefaultMediumDistance = 60f;
        private const float DefaultCoarseDistance = 150f;
        // Same reach as the tufts: an 8 m cactus is still a clear mark there, so it shrinks away only at the very end.
        private const float DefaultMaxDistance = 300f;
        private const float DefaultFadeDistance = 30f;
        private const float AreaHalf = 0.5f;
        private const uint SkinSeed = 5u;
        private const string CollidersName = "Cactus colliders";

        private static readonly int SkinMapId = Shader.PropertyToID("_SkinMap");
        private static readonly int SkinNormalId = Shader.PropertyToID("_SkinNormal");
        private static readonly int AreolesPerTileId = Shader.PropertyToID("_AreolesPerTile");
        private static readonly int MeanGrooveId = Shader.PropertyToID("_MeanGroove");

        // Ribs in the outline near; only the ridges, then a plain column, farther away.
        private static readonly CactusDetail[] Details =
        {
            new CactusDetail(4, 0, 0.12f, 8f, 5),
            new CactusDetail(2, 0, 0.3f, 15f, 3),
            new CactusDetail(0, 12, 0.7f, 25f, 2),
            new CactusDetail(0, 7, 1.5f, 40f, 1)
        };

        [SerializeField] private CactusShape shape = new CactusShape();
        [SerializeField] private CactusScatterSettings scatter = new CactusScatterSettings();
        [SerializeField] private uint seed = DefaultSeed;
        [Tooltip("Cacti stand inside a square of this size around the object, metres.")]
        [SerializeField, Min(1f)] private float areaSize = DefaultAreaSize;
        [Tooltip("A circle around this point, xz and radius, is left free of cacti.")]
        [SerializeField] private Vector3 clearing;
        [Tooltip("Other cacti already standing here; these keep their spacing from them.")]
        [SerializeField] private FloraCacti keepAwayFrom;
        [Tooltip("Ground under the cacti; empty puts them at the object's height.")]
        [SerializeField] private Terrain terrain;
        [Tooltip("Capsules around the columns, so walkers cannot pass through.")]
        [SerializeField] private bool colliders = true;

        [Header("Drawing")]
        [SerializeField] private Material material;
        [Tooltip("Detail follows this camera; empty means the main camera.")]
        [SerializeField] private Camera viewer;
        [SerializeField, Min(0f)] private float fineDistance = DefaultFineDistance;
        [SerializeField, Min(0f)] private float mediumDistance = DefaultMediumDistance;
        [SerializeField, Min(0f)] private float coarseDistance = DefaultCoarseDistance;
        [SerializeField, Min(0f)] private float maxDistance = DefaultMaxDistance;
        [Tooltip("Over this last stretch before the max distance cacti shrink away instead of popping out.")]
        [SerializeField, Min(0.01f)] private float fadeDistance = DefaultFadeDistance;

        private readonly List<CactusPlant> plants = new List<CactusPlant>();
        private readonly List<List<CactusStem>> stems = new List<List<CactusStem>>();
        private readonly List<Mesh[]> meshes = new List<Mesh[]>();
        private MaterialPropertyBlock properties;
        private Texture2D skinMap;
        private Texture2D skinNormal;
        private GameObject colliderRoot;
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

        /// <summary>xz centre and radius of a circle left free of cacti.</summary>
        public Vector3 Clearing
        {
            get => clearing;
            set { clearing = value; dirty = true; }
        }

        public FloraCacti KeepAwayFrom
        {
            get => keepAwayFrom;
            set { keepAwayFrom = value; dirty = true; }
        }

        public Camera Viewer
        {
            get => viewer;
            set => viewer = value;
        }

        public uint Seed
        {
            get => seed;
            set { seed = value; dirty = true; }
        }

        /// <summary>Lay the cacti out and build them again, for example after the shape or the scatter changed.</summary>
        public void Rebuild() => dirty = true;

        private void OnValidate() => dirty = true;

        private void OnEnable() => dirty = true;

        private void OnDisable() => Release();

        private void LateUpdate()
        {
            EnsureBuilt();
            var camera = viewer != null ? viewer : Camera.main;
            if (camera == null || material == null || meshes.Count == 0) return;
            var eye = camera.transform.position;
            var draw = new RenderParams(material)
            {
                matProps = properties, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, layer = gameObject.layer
            };
            for (var plant = 0; plant < plants.Count; plant++)
            {
                var cactus = plants[plant];
                var distance = Vector3.Distance(eye, cactus.Position);
                if (distance >= maxDistance) continue;
                var shrink = Mathf.Clamp01((maxDistance - distance) / fadeDistance);
                var level = distance < fineDistance ? 0 : distance < mediumDistance ? 1 : distance < coarseDistance ? 2 : 3;
                var placement = Matrix4x4.TRS(cactus.Position, Quaternion.Euler(0f, cactus.YawDegrees, 0f), Vector3.one * shrink);
                Graphics.RenderMesh(draw, meshes[plant][level], 0, placement);
            }
        }

        private void EnsureBuilt()
        {
            if (!dirty) return;
            dirty = false;
            shape.Validate();
            var keepAway = new List<Vector3>();
            if (keepAwayFrom != null && keepAwayFrom != this)
                foreach (var other in keepAwayFrom.Plants) keepAway.Add(other.Position);
            var laidOut = CactusScatter.Scatter(Area(), scatter, seed, HeightAt, keepAway, clearing);
            Release();
            plants.AddRange(laidOut);
            foreach (var plant in plants)
            {
                var grown = CactusGrowth.Grow(shape, plant.Height, plant.Seed);
                stems.Add(grown);
                var levels = new Mesh[Details.Length];
                for (var level = 0; level < Details.Length; level++)
                {
                    var builder = new CactusMeshBuilder();
                    foreach (var stem in grown) builder.AddStem(stem, shape.ribs, shape.ribDepth, Details[level]);
                    levels[level] = builder.Build($"{name} cactus {level}");
                    levels[level].hideFlags = HideFlags.HideAndDontSave;
                }

                meshes.Add(levels);
            }

            (skinMap, skinNormal) = CactusSkin.Bake(SkinSeed);
            properties = new MaterialPropertyBlock();
            properties.SetTexture(SkinMapId, skinMap);
            properties.SetTexture(SkinNormalId, skinNormal);
            properties.SetFloat(AreolesPerTileId, CactusSkin.AreolesPerTile);
            properties.SetFloat(MeanGrooveId, CactusMeshBuilder.MeanGroove);
            if (colliders) BuildColliders();
        }

        private void BuildColliders()
        {
            colliderRoot = new GameObject(CollidersName) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            for (var plant = 0; plant < plants.Count; plant++)
            {
                var placement = Matrix4x4.TRS(plants[plant].Position, Quaternion.Euler(0f, plants[plant].YawDegrees, 0f), Vector3.one);
                foreach (var stem in stems[plant])
                {
                    if (stem.NeckAt > 0f) continue;
                    var foot = placement.MultiplyPoint3x4(stem.Base);
                    var top = placement.MultiplyPoint3x4(stem.Top);
                    var body = new GameObject(CollidersName) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
                    body.transform.SetParent(colliderRoot.transform, false);
                    body.transform.SetPositionAndRotation((foot + top) * AreaHalf, Quaternion.FromToRotation(Vector3.up, top - foot));
                    var capsule = body.AddComponent<CapsuleCollider>();
                    capsule.radius = stem.Radius;
                    capsule.height = Vector3.Distance(foot, top);
                }
            }
        }

        private Rect Area()
        {
            var centre = transform.position;
            var half = areaSize * AreaHalf;
            return new Rect(centre.x - half, centre.z - half, areaSize, areaSize);
        }

        private float HeightAt(Vector2 point) =>
            terrain != null
                ? terrain.SampleHeight(new Vector3(point.x, 0f, point.y)) + terrain.transform.position.y
                : transform.position.y;

        private void Release()
        {
            foreach (var levels in meshes)
            foreach (var mesh in levels)
                if (mesh != null) DestroyImmediate(mesh);
            meshes.Clear();
            stems.Clear();
            plants.Clear();
            if (skinMap != null) DestroyImmediate(skinMap);
            if (skinNormal != null) DestroyImmediate(skinNormal);
            if (colliderRoot != null) DestroyImmediate(colliderRoot);
            skinMap = null;
            skinNormal = null;
            colliderRoot = null;
        }
    }
}
