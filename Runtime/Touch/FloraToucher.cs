using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Flora
{
    /// <summary>A character has just walked into a tuft: which one, where it stands, how fast the character moved.</summary>
    [Serializable]
    public struct FloraTouch
    {
        public FloraTouch(FloraBushes bushes, int tuft, Vector3 position, Vector3 velocity)
        {
            Bushes = bushes;
            Tuft = tuft;
            Position = position;
            Velocity = velocity;
        }

        public FloraBushes Bushes { get; }

        /// <summary>The tuft's number in <see cref="FloraBushes.Tufts"/>.</summary>
        public int Tuft { get; }

        /// <summary>Where the tuft grows.</summary>
        public Vector3 Position { get; }

        /// <summary>How the character moved when it walked in, metres per second: louder rustle for a faster step.</summary>
        public Vector3 Velocity { get; }
    }

    /// <summary>
    /// Put on a character: plants under its feet part, tufts it walks into raise <see cref="Touched"/> once per entry
    /// (hang the rustle sound there), and a landing from a fall parts everything around it for a while.
    /// </summary>
    public sealed class FloraToucher : MonoBehaviour
    {
        private const float DefaultStepRadius = 0.55f;
        private const float DefaultStepStrength = 0.22f;
        private const float DefaultTouchRadius = 0.3f;
        private const float DefaultLandingSpeed = 4f;
        private const float DefaultHardLandingSpeed = 10f;
        private const float DefaultLandingRadius = 2.5f;
        private const float DefaultLandingStrength = 0.45f;
        private const float DefaultLandingHold = 1.2f;
        private const float DefaultLandingSpread = 0.25f;
        // A fall ends when the character drops this much slower than it did the frame before.
        private const float StopShare = 0.25f;
        private const int TouchKeyShift = 32;

        [Tooltip("Empty finds the FloraWind in the scene.")]
        [SerializeField] private FloraWind wind;
        [Tooltip("Empty finds every FloraBushes in the scene when enabled.")]
        [SerializeField] private FloraBushes[] bushes;

        [Header("Step")]
        [Tooltip("Plants this close to the feet lean away, metres.")]
        [SerializeField, Min(0f)] private float stepRadius = DefaultStepRadius;
        [Tooltip("How far they lean, metres.")]
        [SerializeField, Min(0f)] private float stepStrength = DefaultStepStrength;
        [Tooltip("The character's own reach for touching tufts, metres.")]
        [SerializeField, Min(0f)] private float touchRadius = DefaultTouchRadius;

        [Header("Landing")]
        [Tooltip("Falls slower than this, metres per second, are just steps.")]
        [SerializeField, Min(0f)] private float landingSpeed = DefaultLandingSpeed;
        [Tooltip("A fall this fast parts the plants the full strength.")]
        [SerializeField, Min(0.01f)] private float hardLandingSpeed = DefaultHardLandingSpeed;
        [SerializeField, Min(0f)] private float landingRadius = DefaultLandingRadius;
        [SerializeField, Min(0f)] private float landingStrength = DefaultLandingStrength;
        [Tooltip("How long the plants stay parted after a landing, seconds.")]
        [SerializeField, Min(0f)] private float landingHold = DefaultLandingHold;
        [Tooltip("How long the parting takes to run out to the full radius, seconds.")]
        [SerializeField, Min(0f)] private float landingSpread = DefaultLandingSpread;

        [SerializeField] private UnityEvent<FloraTouch> onTouched = new UnityEvent<FloraTouch>();

        private readonly List<int> found = new List<int>();
        private HashSet<long> touching = new HashSet<long>();
        private HashSet<long> touchingNow = new HashSet<long>();
        private Vector3 lastPosition;
        private float lastFallSpeed;
        private bool started;

        /// <summary>The character walked into a tuft. Raised once per entry, again only after it left the tuft.</summary>
        public event Action<FloraTouch> Touched;

        /// <summary>The character landed after a fall at this speed, metres per second.</summary>
        public event Action<float> Landed;

        public float StepRadius { get => stepRadius; set => stepRadius = Mathf.Max(0f, value); }
        public float StepStrength { get => stepStrength; set => stepStrength = Mathf.Max(0f, value); }
        public float LandingRadius { get => landingRadius; set => landingRadius = Mathf.Max(0f, value); }
        public float LandingStrength { get => landingStrength; set => landingStrength = Mathf.Max(0f, value); }
        public float LandingHold { get => landingHold; set => landingHold = Mathf.Max(0f, value); }

        private void OnEnable()
        {
            if (wind == null) wind = FindAnyObjectByType<FloraWind>();
            if (bushes == null || bushes.Length == 0) bushes = FindObjectsByType<FloraBushes>(FindObjectsSortMode.None);
            foreach (var kind in bushes) kind.Rebuilt += ForgetTouches;
            started = false;
        }

        private void OnDisable()
        {
            foreach (var kind in bushes) if (kind != null) kind.Rebuilt -= ForgetTouches;
            touching.Clear();
        }

        private void Update()
        {
            var position = transform.position;
            var deltaTime = Time.deltaTime;
            if (!started || deltaTime <= 0f)
            {
                lastPosition = position;
                started = true;
                return;
            }

            var velocity = (position - lastPosition) / deltaTime;
            lastPosition = position;
            PushPlants(position, velocity);
            FindTouches(position, velocity);
        }

        private void PushPlants(Vector3 position, Vector3 velocity)
        {
            if (wind == null) return;
            wind.Push(position, stepRadius, stepStrength);

            var fallSpeed = Mathf.Max(0f, -velocity.y);
            var stopped = fallSpeed < lastFallSpeed * StopShare;
            if (lastFallSpeed >= landingSpeed && stopped)
            {
                var hardness = Mathf.Clamp01(lastFallSpeed / hardLandingSpeed);
                wind.Push(position, landingRadius, landingStrength * hardness, landingHold, landingSpread);
                Landed?.Invoke(lastFallSpeed);
            }

            lastFallSpeed = fallSpeed;
        }

        private void FindTouches(Vector3 position, Vector3 velocity)
        {
            touchingNow.Clear();
            for (var kindIndex = 0; kindIndex < bushes.Length; kindIndex++)
            {
                var kind = bushes[kindIndex];
                if (kind == null) continue;
                found.Clear();
                kind.Overlap(position, touchRadius, found);
                foreach (var tuft in found)
                {
                    // Jumping over a tuft does not touch it.
                    if (position.y > kind.TopOf(tuft)) continue;
                    var key = ((long)kindIndex << TouchKeyShift) | (uint)tuft;
                    touchingNow.Add(key);
                    if (touching.Contains(key)) continue;
                    var touch = new FloraTouch(kind, tuft, kind.Tufts[tuft].Position, velocity);
                    Touched?.Invoke(touch);
                    onTouched.Invoke(touch);
                }
            }

            (touching, touchingNow) = (touchingNow, touching);
        }

        private void ForgetTouches() => touching.Clear();
    }
}
