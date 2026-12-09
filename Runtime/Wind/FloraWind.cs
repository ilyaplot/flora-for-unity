using System.Collections.Generic;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// The one wind of the scene. Every Flora plant reads it from global shader values, so grass, bushes and trees
    /// lean the same way and gusts run across all of them. It also keeps the push field: short local pushes from
    /// events (a hero walking through, something heavy landing) that part the plants and let them swing back.
    /// Pushes made during a frame's Update or LateUpdate are applied in the same frame.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(ExecutionOrder)]
    public sealed class FloraWind : MonoBehaviour
    {
        private const int ExecutionOrder = 10000;
        private const float FullCircleDegrees = 360f;
        private const float DefaultDirectionDegrees = 90f;
        private const float DefaultGustSpeed = 0.66f;
        private const float DefaultGustFrequency = 0.052f;
        private const float DefaultPushAreaSize = 64f;
        private const int DefaultPushResolution = 512;
        private const float DefaultSwingsPerSecond = 1.4f;
        private const float DefaultDamping = 0.18f;
        private const float DefaultMaxLean = 0.6f;
        private const int MaxPushes = 64;
        // Longer frames are cut to this, so the springs never step past their own swing and blow up.
        private const float MaxStepSeconds = 0.05f;
        private const float MiddleGrey = 0.5f;
        private const string PushComputePath = "Packages/com.ilyaplot.flora/Runtime/Wind/Shaders/FloraPush.compute";
        private const string GustMapPath = "Packages/com.ilyaplot.flora/Runtime/Textures/WindNoise.png";

        private static readonly int GustMapId = Shader.PropertyToID("_FloraGustMap");
        private static readonly int WindId = Shader.PropertyToID("_FloraWind");
        private static readonly int GustOffsetId = Shader.PropertyToID("_FloraGustOffset");
        private static readonly int PushMapId = Shader.PropertyToID("_FloraPushMap");
        private static readonly int PushAreaId = Shader.PropertyToID("_FloraPushArea");

        [Header("Wind")]
        [Tooltip("Grey noise that tiles: light patches are gusts. Read on the CPU too when the texture is readable.")]
        [SerializeField] private Texture2D gustMap;
        [Tooltip("Where the wind blows to, degrees clockwise from +Z when seen from above.")]
        [SerializeField] private float directionDegrees = DefaultDirectionDegrees;
        [Tooltip("How fast gusts run across the ground, metres per second.")]
        [SerializeField, Min(0f)] private float gustSpeed = DefaultGustSpeed;
        [Tooltip("Gust map repeats per metre: smaller means larger gusts.")]
        [SerializeField, Min(0.001f)] private float gustFrequency = DefaultGustFrequency;
        [Tooltip("Overall wind: 0 calm, 1 the breeze plants are tuned for, 2 a strong wind.")]
        [SerializeField, Min(0f)] private float strength = 1f;

        [Header("Pushes")]
        [SerializeField] private ComputeShader pushCompute;
        [Tooltip("Pushes work in a square of this size around the focus, metres.")]
        [SerializeField, Min(8f)] private float pushAreaSize = DefaultPushAreaSize;
        [SerializeField, Min(64)] private int pushResolution = DefaultPushResolution;
        [Tooltip("How fast pushed plants swing back, swings per second.")]
        [SerializeField, Min(0.1f)] private float swingsPerSecond = DefaultSwingsPerSecond;
        [Tooltip("How fast the swinging dies out: 0 swings for ever, 1 comes back without swinging past.")]
        [SerializeField, Range(0f, 1f)] private float damping = DefaultDamping;
        [Tooltip("No push leans a plant top further than this, metres.")]
        [SerializeField, Min(0f)] private float maxLean = DefaultMaxLean;
        [Tooltip("The push field follows this; empty means the main camera.")]
        [SerializeField] private Transform focus;

        private readonly List<FloraPush> pushes = new List<FloraPush>();
        private FloraPushField pushField;
        private Vector2 gustOffset;

        /// <summary>Where the wind blows to on the ground, unit length in world X and Z.</summary>
        public Vector2 Direction
        {
            get
            {
                var radians = directionDegrees * Mathf.Deg2Rad;
                return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
            }
        }

        public float DirectionDegrees
        {
            get => directionDegrees;
            set => directionDegrees = Mathf.Repeat(value, FullCircleDegrees);
        }

        public float GustSpeed
        {
            get => gustSpeed;
            set => gustSpeed = Mathf.Max(0f, value);
        }

        public float GustFrequency
        {
            get => gustFrequency;
            set => gustFrequency = Mathf.Max(Mathf.Epsilon, value);
        }

        public float Strength
        {
            get => strength;
            set => strength = Mathf.Max(0f, value);
        }

        public float SwingsPerSecond
        {
            get => swingsPerSecond;
            set => swingsPerSecond = Mathf.Max(Mathf.Epsilon, value);
        }

        public float Damping
        {
            get => damping;
            set => damping = Mathf.Clamp01(value);
        }

        public float MaxLean
        {
            get => maxLean;
            set => maxLean = Mathf.Max(0f, value);
        }

        public Texture2D GustMap
        {
            get => gustMap;
            set => gustMap = value;
        }

        public Transform Focus
        {
            get => focus;
            set => focus = value;
        }

        /// <summary>
        /// Lean the plants around <paramref name="center"/> away from it. They stay parted for
        /// <paramref name="holdSeconds"/> (zero is one frame: push every frame to keep them parted), then swing back.
        /// With <paramref name="spreadSeconds"/> the push runs out from the centre as a ring.
        /// </summary>
        public void Push(Vector3 center, float radius, float strength, float holdSeconds = 0f, float spreadSeconds = 0f)
        {
            if (pushes.Count >= MaxPushes) return;
            pushes.Add(new FloraPush(new Vector2(center.x, center.z), radius, strength, holdSeconds, spreadSeconds, Time.time));
        }

        /// <summary>Wind at a point on the ground: direction times gust strength, the way the plants there lean.</summary>
        public Vector2 WindAt(Vector3 position)
        {
            var gust = MiddleGrey;
            if (gustMap != null && gustMap.isReadable)
            {
                var u = position.x * gustFrequency - gustOffset.x;
                var v = position.z * gustFrequency - gustOffset.y;
                gust = gustMap.GetPixelBilinear(u, v).r;
            }

            return Direction * (gust * strength);
        }

        private void Reset()
        {
#if UNITY_EDITOR
            pushCompute = UnityEditor.AssetDatabase.LoadAssetAtPath<ComputeShader>(PushComputePath);
            gustMap = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(GustMapPath);
#endif
        }

        private void OnEnable() => PublishWind();

        private void OnDisable()
        {
            ReleaseField();
            Shader.SetGlobalVector(WindId, Vector4.zero);
            Shader.SetGlobalVector(PushAreaId, Vector4.zero);
        }

        private void OnValidate()
        {
            pushResolution = Mathf.ClosestPowerOfTwo(pushResolution);
            ReleaseField();
        }

        private void LateUpdate()
        {
            var deltaTime = Application.isPlaying ? Mathf.Min(Time.deltaTime, MaxStepSeconds) : 0f;
            gustOffset += Direction * (gustSpeed * gustFrequency * deltaTime);
            gustOffset.x -= Mathf.Floor(gustOffset.x);
            gustOffset.y -= Mathf.Floor(gustOffset.y);
            PublishWind();
            StepPushes(deltaTime);
        }

        private void PublishWind()
        {
            var direction = Direction;
            Shader.SetGlobalTexture(GustMapId, gustMap != null ? gustMap : Texture2D.grayTexture);
            Shader.SetGlobalVector(WindId, new Vector4(direction.x, direction.y, gustFrequency, strength));
            Shader.SetGlobalVector(GustOffsetId, gustOffset);
        }

        private void StepPushes(float deltaTime)
        {
            var viewer = focus != null ? focus : Camera.main != null ? Camera.main.transform : null;
            if (!Application.isPlaying || pushCompute == null || viewer == null || !SystemInfo.supportsComputeShaders)
            {
                pushes.Clear();
                Shader.SetGlobalTexture(PushMapId, Texture2D.blackTexture);
                Shader.SetGlobalVector(PushAreaId, Vector4.zero);
                return;
            }

            pushField ??= new FloraPushField(pushCompute, pushResolution, pushAreaSize, MaxPushes);
            var time = Time.time;
            pushField.Step(viewer.position, pushes, time, deltaTime, new FloraSpring(swingsPerSecond, damping, maxLean));
            pushes.RemoveAll(push => !push.HoldsAt(time));
            Shader.SetGlobalTexture(PushMapId, pushField.Map);
            Shader.SetGlobalVector(PushAreaId, pushField.Area);
        }

        private void ReleaseField()
        {
            pushField?.Dispose();
            pushField = null;
        }
    }
}
