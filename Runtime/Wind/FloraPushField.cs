using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>
    /// A square of ground around the focus where every texel is a little spring: how far the plants there lean
    /// (xy, metres) and how fast they swing (zw). Pushes set where each spring wants to be; the compute shader moves
    /// the springs every frame, so plants part, hold, then swing back past rest and settle. The square follows the
    /// focus in whole texels and carries the swinging with it.
    /// </summary>
    internal sealed class FloraPushField : IDisposable
    {
        private const int ThreadGroupSize = 8;
        private const int VectorsPerPush = 2;
        private const int Float4Size = sizeof(float) * 4;
        private const string KernelName = "Step";

        private static readonly int PreviousId = Shader.PropertyToID("_Previous");
        private static readonly int NextId = Shader.PropertyToID("_Next");
        private static readonly int PushesId = Shader.PropertyToID("_Pushes");
        private static readonly int PushCountId = Shader.PropertyToID("_PushCount");
        private static readonly int ResolutionId = Shader.PropertyToID("_Resolution");
        private static readonly int ShiftId = Shader.PropertyToID("_Shift");
        private static readonly int AreaId = Shader.PropertyToID("_Area");
        private static readonly int DeltaTimeId = Shader.PropertyToID("_DeltaTime");
        private static readonly int StiffnessId = Shader.PropertyToID("_Stiffness");
        private static readonly int DampingId = Shader.PropertyToID("_Damping");
        private static readonly int MaxPushId = Shader.PropertyToID("_MaxPush");

        private readonly ComputeShader compute;
        private readonly int kernel;
        private readonly int resolution;
        private readonly float texelSize;
        private readonly int maxPushes;
        private readonly Vector4[] pushData;
        private readonly ComputeBuffer pushBuffer;
        private RenderTexture current;
        private RenderTexture next;
        private Vector2Int corner;
        private bool placed;

        public FloraPushField(ComputeShader compute, int resolution, float size, int maxPushes)
        {
            this.compute = compute ? compute : throw new ArgumentNullException(nameof(compute));
            if (resolution < ThreadGroupSize) throw new ArgumentOutOfRangeException(nameof(resolution), resolution, "The push field is too coarse.");
            if (size <= 0f) throw new ArgumentOutOfRangeException(nameof(size), size, "The push field needs a size.");
            if (maxPushes <= 0) throw new ArgumentOutOfRangeException(nameof(maxPushes), maxPushes, "The push field needs room for pushes.");
            kernel = compute.FindKernel(KernelName);
            this.resolution = resolution;
            texelSize = size / resolution;
            this.maxPushes = maxPushes;
            pushData = new Vector4[maxPushes * VectorsPerPush];
            pushBuffer = new ComputeBuffer(pushData.Length, Float4Size);
            current = CreateTexture(resolution);
            next = CreateTexture(resolution);
        }

        public Texture Map => current;

        /// <summary>Corner of the square in world X and Z, then 1 / its size, then 1 for a live field.</summary>
        public Vector4 Area => new Vector4(corner.x * texelSize, corner.y * texelSize, 1f / (texelSize * resolution), 1f);

        public void Step(Vector3 focus, IReadOnlyList<FloraPush> pushes, float time, float deltaTime, FloraSpring spring)
        {
            if (pushes == null) throw new ArgumentNullException(nameof(pushes));
            var half = resolution / 2;
            var focusTexel = new Vector2Int(Mathf.FloorToInt(focus.x / texelSize), Mathf.FloorToInt(focus.z / texelSize));
            var newCorner = focusTexel - new Vector2Int(half, half);
            var shift = placed ? newCorner - corner : new Vector2Int(resolution, resolution);
            corner = newCorner;
            placed = true;

            var count = Mathf.Min(pushes.Count, maxPushes);
            for (var index = 0; index < count; index++)
            {
                var push = pushes[index];
                pushData[index * VectorsPerPush] = new Vector4(push.Center.x, push.Center.y, push.Radius, push.Strength);
                pushData[index * VectorsPerPush + 1] = new Vector4(push.ReachAt(time), 0f, 0f, 0f);
            }

            pushBuffer.SetData(pushData, 0, 0, count * VectorsPerPush);
            compute.SetTexture(kernel, PreviousId, current);
            compute.SetTexture(kernel, NextId, next);
            compute.SetBuffer(kernel, PushesId, pushBuffer);
            compute.SetInt(PushCountId, count);
            compute.SetInt(ResolutionId, resolution);
            compute.SetInts(ShiftId, shift.x, shift.y);
            compute.SetVector(AreaId, new Vector4(corner.x * texelSize, corner.y * texelSize, texelSize, 0f));
            compute.SetFloat(DeltaTimeId, deltaTime);
            compute.SetFloat(StiffnessId, spring.Stiffness);
            compute.SetFloat(DampingId, spring.Damping);
            compute.SetFloat(MaxPushId, spring.MaxLean);
            var groups = Mathf.CeilToInt(resolution / (float)ThreadGroupSize);
            compute.Dispatch(kernel, groups, groups, 1);
            (current, next) = (next, current);
        }

        public void Dispose()
        {
            pushBuffer.Release();
            Release(ref current);
            Release(ref next);
        }

        private static RenderTexture CreateTexture(int resolution)
        {
            var texture = new RenderTexture(resolution, resolution, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "Flora Push Field",
                enableRandomWrite = true,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.Create();
            var commands = new CommandBuffer { name = "Flora Push Field Clear" };
            commands.SetRenderTarget(texture);
            commands.ClearRenderTarget(false, true, Color.clear);
            Graphics.ExecuteCommandBuffer(commands);
            commands.Release();
            return texture;
        }

        private static void Release(ref RenderTexture texture)
        {
            if (texture == null) return;
            texture.Release();
            UnityEngine.Object.DestroyImmediate(texture);
            texture = null;
        }
    }

    /// <summary>How the pushed plants swing back: the spring of the push field.</summary>
    internal readonly struct FloraSpring
    {
        private const float FullTurn = 2f * Mathf.PI;

        public FloraSpring(float swingsPerSecond, float dampingRatio, float maxLean)
        {
            var angular = FullTurn * swingsPerSecond;
            Stiffness = angular * angular;
            Damping = 2f * dampingRatio * angular;
            MaxLean = maxLean;
        }

        public float Stiffness { get; }
        public float Damping { get; }
        public float MaxLean { get; }
    }
}
