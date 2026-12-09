using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>
    /// Draws every tuft of one kind with a handful of draw calls: a compute pass picks the tufts the camera sees and
    /// sorts them by variant and detail level, then one indirect draw per pair reads its slice of that list.
    /// </summary>
    internal sealed class BushGpuRenderer : IDisposable
    {
        private const int ArgsPerDraw = 5;
        private const int ThreadGroupSize = 64;
        private const int PlaneCount = 6;
        private const int CrushStride = sizeof(float) * 2;
        private const string ClearKernelName = "Clear";
        private const string CullKernelName = "Cull";

        private static readonly int InstancesId = Shader.PropertyToID("_Instances");
        private static readonly int VariantStartsId = Shader.PropertyToID("_VariantStarts");
        private static readonly int VisibleId = Shader.PropertyToID("_Visible");
        private static readonly int CrushId = Shader.PropertyToID("_Crush");
        private static readonly int PushMapId = Shader.PropertyToID("_PushMap");
        private static readonly int PushAreaId = Shader.PropertyToID("_PushArea");
        private static readonly int FloraPushMapId = Shader.PropertyToID("_FloraPushMap");
        private static readonly int FloraPushAreaId = Shader.PropertyToID("_FloraPushArea");
        private static readonly int CrushRecoveryId = Shader.PropertyToID("_CrushRecovery");
        private static readonly int DeltaTimeId = Shader.PropertyToID("_DeltaTime");
        private static readonly int ArgsId = Shader.PropertyToID("_Args");
        private static readonly int PlanesId = Shader.PropertyToID("_Planes");
        private static readonly int CameraPositionId = Shader.PropertyToID("_CameraPosition");
        private static readonly int DistancesId = Shader.PropertyToID("_Distances");
        private static readonly int ShadowMarginId = Shader.PropertyToID("_ShadowMargin");
        private static readonly int BoundsId = Shader.PropertyToID("_Bounds");
        private static readonly int InstanceCountId = Shader.PropertyToID("_InstanceCount");
        private static readonly int LevelCountId = Shader.PropertyToID("_LevelCount");
        private static readonly int DrawCountId = Shader.PropertyToID("_DrawCount");
        private static readonly int VisibleOffsetId = Shader.PropertyToID("_VisibleOffset");
        private static readonly int MaxDistanceId = Shader.PropertyToID("_MaxDistance");
        private static readonly int FadeDistanceId = Shader.PropertyToID("_FadeDistance");

        private readonly Mesh mesh;
        private readonly ComputeShader cull;
        private readonly int clearKernel;
        private readonly int cullKernel;
        private readonly int variantCount;
        private readonly int levelCount;
        private readonly int instanceCount;
        private readonly int[] variantStarts;
        private readonly ComputeBuffer instances;
        private readonly ComputeBuffer starts;
        private readonly ComputeBuffer visible;
        private readonly ComputeBuffer crush;
        private readonly ComputeBuffer args;
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private readonly Plane[] planes = new Plane[PlaneCount];
        private readonly Vector4[] planeVectors = new Vector4[PlaneCount];

        /// <param name="mesh">Submesh <c>variant * levelCount + level</c> is that variant at that detail level.</param>
        /// <param name="tufts">Sorted by variant.</param>
        public BushGpuRenderer(Mesh mesh, ComputeShader cull, IReadOnlyList<BushInstance> tufts, int variantCount, int levelCount)
        {
            this.mesh = mesh ? mesh : throw new ArgumentNullException(nameof(mesh));
            this.cull = cull ? cull : throw new ArgumentNullException(nameof(cull));
            if (tufts == null || tufts.Count == 0) throw new ArgumentException("Nothing to draw.", nameof(tufts));
            if (mesh.subMeshCount != variantCount * levelCount)
                throw new ArgumentException($"The mesh has {mesh.subMeshCount} parts, expected {variantCount * levelCount}.", nameof(mesh));
            clearKernel = cull.FindKernel(ClearKernelName);
            cullKernel = cull.FindKernel(CullKernelName);
            this.variantCount = variantCount;
            this.levelCount = levelCount;
            instanceCount = tufts.Count;
            variantStarts = StartsOf(tufts, variantCount);

            var data = new BushInstance[instanceCount];
            for (var index = 0; index < instanceCount; index++) data[index] = tufts[index];
            instances = new ComputeBuffer(instanceCount, BushInstance.Stride);
            instances.SetData(data);
            starts = new ComputeBuffer(variantCount, sizeof(uint));
            starts.SetData(variantStarts);
            visible = new ComputeBuffer(instanceCount * levelCount, sizeof(uint));
            crush = new ComputeBuffer(instanceCount, CrushStride);
            crush.SetData(new Vector2[instanceCount]);
            args = new ComputeBuffer(variantCount * levelCount * ArgsPerDraw, sizeof(uint), ComputeBufferType.IndirectArguments);
            args.SetData(BuildArgs(mesh));
        }

        public void Draw(Camera camera, BushDrawSettings settings, Material material, Bounds bounds, int layer)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            for (var index = 0; index < PlaneCount; index++)
                planeVectors[index] = new Vector4(planes[index].normal.x, planes[index].normal.y, planes[index].normal.z, planes[index].distance);

            var drawCount = variantCount * levelCount;
            cull.SetBuffer(clearKernel, ArgsId, args);
            cull.SetInt(DrawCountId, drawCount);
            cull.Dispatch(clearKernel, Groups(drawCount), 1, 1);

            cull.SetBuffer(cullKernel, InstancesId, instances);
            cull.SetBuffer(cullKernel, VariantStartsId, starts);
            cull.SetBuffer(cullKernel, VisibleId, visible);
            cull.SetBuffer(cullKernel, ArgsId, args);
            cull.SetBuffer(cullKernel, CrushId, crush);
            var pushMap = Shader.GetGlobalTexture(FloraPushMapId);
            cull.SetTexture(cullKernel, PushMapId, pushMap != null ? pushMap : Texture2D.blackTexture);
            cull.SetVector(PushAreaId, pushMap != null ? Shader.GetGlobalVector(FloraPushAreaId) : Vector4.zero);
            cull.SetFloat(CrushRecoveryId, material.HasFloat(CrushRecoveryId) ? material.GetFloat(CrushRecoveryId) : 0f);
            cull.SetFloat(DeltaTimeId, Time.deltaTime);
            cull.SetVectorArray(PlanesId, planeVectors);
            cull.SetVector(CameraPositionId, camera.transform.position);
            cull.SetVector(DistancesId, new Vector4(settings.FineDistance, settings.MediumDistance, settings.CoarseDistance, settings.MaxDistance));
            cull.SetFloat(ShadowMarginId, settings.ShadowMargin);
            cull.SetVector(BoundsId, new Vector4(settings.TuftReach, settings.TuftMiddle, 0f, 0f));
            cull.SetInt(InstanceCountId, instanceCount);
            cull.SetInt(LevelCountId, levelCount);
            cull.Dispatch(cullKernel, Groups(instanceCount), 1, 1);

            properties.SetBuffer(InstancesId, instances);
            properties.SetBuffer(VisibleId, visible);
            properties.SetBuffer(CrushId, crush);
            properties.SetFloat(MaxDistanceId, settings.MaxDistance);
            properties.SetFloat(FadeDistanceId, settings.FadeDistance);
            for (var variant = 0; variant < variantCount; variant++)
            for (var level = 0; level < levelCount; level++)
            {
                var draw = variant * levelCount + level;
                properties.SetInt(VisibleOffsetId, level * instanceCount + variantStarts[variant]);
                var shadows = level < settings.ShadowLevels ? ShadowCastingMode.On : ShadowCastingMode.Off;
                Graphics.DrawMeshInstancedIndirect(mesh, draw, material, bounds, args, draw * ArgsPerDraw * sizeof(uint),
                    properties, shadows, true, layer);
            }
        }

        public void Dispose()
        {
            instances.Release();
            starts.Release();
            visible.Release();
            crush.Release();
            args.Release();
        }

        private uint[] BuildArgs(Mesh source)
        {
            var data = new uint[variantCount * levelCount * ArgsPerDraw];
            for (var submesh = 0; submesh < source.subMeshCount; submesh++)
            {
                var offset = submesh * ArgsPerDraw;
                data[offset] = source.GetIndexCount(submesh);
                data[offset + 2] = source.GetIndexStart(submesh);
                data[offset + 3] = source.GetBaseVertex(submesh);
            }

            return data;
        }

        private static int[] StartsOf(IReadOnlyList<BushInstance> tufts, int variantCount)
        {
            var result = new int[variantCount];
            var counts = new int[variantCount];
            uint previous = 0;
            foreach (var tuft in tufts)
            {
                if (tuft.Variant >= variantCount) throw new ArgumentException($"Tuft variant {tuft.Variant} is outside {variantCount} variants.");
                if (tuft.Variant < previous) throw new ArgumentException("Tufts must be sorted by variant.", nameof(tufts));
                previous = tuft.Variant;
                counts[tuft.Variant]++;
            }

            for (var variant = 1; variant < variantCount; variant++) result[variant] = result[variant - 1] + counts[variant - 1];
            return result;
        }

        private static int Groups(int count) => Mathf.Max(1, Mathf.CeilToInt(count / (float)ThreadGroupSize));
    }

    /// <summary>Distances and limits for drawing one kind of tuft.</summary>
    internal readonly struct BushDrawSettings
    {
        public BushDrawSettings(float fineDistance, float mediumDistance, float coarseDistance, float maxDistance, float fadeDistance,
            float shadowMargin, int shadowLevels, float tuftReach, float tuftMiddle)
        {
            FineDistance = fineDistance;
            MediumDistance = mediumDistance;
            CoarseDistance = coarseDistance;
            MaxDistance = maxDistance;
            FadeDistance = fadeDistance;
            ShadowMargin = shadowMargin;
            ShadowLevels = shadowLevels;
            TuftReach = tuftReach;
            TuftMiddle = tuftMiddle;
        }

        public float FineDistance { get; }
        public float MediumDistance { get; }
        public float CoarseDistance { get; }
        public float MaxDistance { get; }
        public float FadeDistance { get; }
        public float ShadowMargin { get; }
        public int ShadowLevels { get; }
        public float TuftReach { get; }
        public float TuftMiddle { get; }
    }
}
