using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>
    /// Draws every plant of one kind with a handful of draw calls: a compute pass picks the plants the camera sees and
    /// sorts them by variant and detail level, then one indirect draw per pair reads its slice of that list. A plant
    /// may be drawn in several parts, such as bark, leaves and a far picture, each a mesh with a material of its own;
    /// the parts share the one culling pass.
    /// </summary>
    internal sealed class FloraGpuRenderer : IDisposable
    {
        private const int ArgsPerDraw = 5;
        private const int ThreadGroupSize = 64;
        private const int PlaneCount = 6;
        private const string ClearKernelName = "Clear";
        private const string CullKernelName = "Cull";

        private static readonly int InstancesId = Shader.PropertyToID("_Instances");
        private static readonly int VariantStartsId = Shader.PropertyToID("_VariantStarts");
        private static readonly int VisibleId = Shader.PropertyToID("_Visible");
        private static readonly int ArgsId = Shader.PropertyToID("_Args");
        private static readonly int PlanesId = Shader.PropertyToID("_Planes");
        private static readonly int CameraPositionId = Shader.PropertyToID("_CameraPosition");
        private static readonly int DistancesId = Shader.PropertyToID("_Distances");
        private static readonly int ShadowMarginId = Shader.PropertyToID("_ShadowMargin");
        private static readonly int BoundsId = Shader.PropertyToID("_Bounds");
        private static readonly int InstanceCountId = Shader.PropertyToID("_InstanceCount");
        private static readonly int LevelCountId = Shader.PropertyToID("_LevelCount");
        private static readonly int DrawCountId = Shader.PropertyToID("_DrawCount");
        private static readonly int PartCountId = Shader.PropertyToID("_PartCount");
        private static readonly int VisibleOffsetId = Shader.PropertyToID("_VisibleOffset");
        private static readonly int MaxDistanceId = Shader.PropertyToID("_MaxDistance");
        private static readonly int FadeDistanceId = Shader.PropertyToID("_FadeDistance");

        private readonly Mesh[] parts;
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
        private readonly ComputeBuffer args;
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private readonly Plane[] planes = new Plane[PlaneCount];
        private readonly Vector4[] planeVectors = new Vector4[PlaneCount];

        /// <param name="parts">In every part submesh <c>variant * levelCount + level</c> is that variant at that detail
        /// level; an empty submesh is not drawn.</param>
        /// <param name="plants">Sorted by variant.</param>
        public FloraGpuRenderer(IReadOnlyList<Mesh> parts, ComputeShader cull, IReadOnlyList<FloraInstance> plants, int variantCount,
            int levelCount)
        {
            if (parts == null || parts.Count == 0) throw new ArgumentException("Nothing to draw with.", nameof(parts));
            this.cull = cull ? cull : throw new ArgumentNullException(nameof(cull));
            if (plants == null || plants.Count == 0) throw new ArgumentException("Nothing to draw.", nameof(plants));
            this.parts = new Mesh[parts.Count];
            for (var part = 0; part < parts.Count; part++)
            {
                var mesh = parts[part] ? parts[part] : throw new ArgumentNullException(nameof(parts));
                if (mesh.subMeshCount != variantCount * levelCount)
                    throw new ArgumentException($"Part {part} has {mesh.subMeshCount} submeshes, expected {variantCount * levelCount}.",
                        nameof(parts));
                this.parts[part] = mesh;
            }

            clearKernel = cull.FindKernel(ClearKernelName);
            cullKernel = cull.FindKernel(CullKernelName);
            this.variantCount = variantCount;
            this.levelCount = levelCount;
            instanceCount = plants.Count;
            variantStarts = StartsOf(plants, variantCount);

            var data = new FloraInstance[instanceCount];
            for (var index = 0; index < instanceCount; index++) data[index] = plants[index];
            instances = new ComputeBuffer(instanceCount, FloraInstance.Stride);
            instances.SetData(data);
            starts = new ComputeBuffer(variantCount, sizeof(uint));
            starts.SetData(variantStarts);
            visible = new ComputeBuffer(instanceCount * levelCount, sizeof(uint));
            args = new ComputeBuffer(DrawCount * this.parts.Length * ArgsPerDraw, sizeof(uint), ComputeBufferType.IndirectArguments);
            args.SetData(BuildArgs());
        }

        private int DrawCount => variantCount * levelCount;

        /// <param name="materials">One for each part, in the order of the parts.</param>
        public void Draw(Camera camera, FloraDrawSettings settings, IReadOnlyList<Material> materials, Bounds bounds, int layer)
        {
            if (materials == null || materials.Count != parts.Length)
                throw new ArgumentException($"Expected {parts.Length} materials, one for each part.", nameof(materials));
            Cull(camera, settings);
            properties.SetBuffer(InstancesId, instances);
            properties.SetBuffer(VisibleId, visible);
            properties.SetFloat(MaxDistanceId, settings.MaxDistance);
            properties.SetFloat(FadeDistanceId, settings.FadeDistance);
            for (var variant = 0; variant < variantCount; variant++)
            for (var level = 0; level < levelCount; level++)
            {
                var draw = variant * levelCount + level;
                properties.SetInt(VisibleOffsetId, level * instanceCount + variantStarts[variant]);
                var shadows = level < settings.ShadowLevels ? ShadowCastingMode.On : ShadowCastingMode.Off;
                for (var part = 0; part < parts.Length; part++)
                {
                    if (parts[part].GetIndexCount(draw) == 0) continue;
                    var argsOffset = (part * DrawCount + draw) * ArgsPerDraw * sizeof(uint);
                    Graphics.DrawMeshInstancedIndirect(parts[part], draw, materials[part], bounds, args, argsOffset, properties, shadows,
                        true, layer);
                }
            }
        }

        public void Dispose()
        {
            instances.Release();
            starts.Release();
            visible.Release();
            args.Release();
        }

        private void Cull(Camera camera, FloraDrawSettings settings)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            for (var index = 0; index < PlaneCount; index++)
                planeVectors[index] = new Vector4(planes[index].normal.x, planes[index].normal.y, planes[index].normal.z, planes[index].distance);

            cull.SetBuffer(clearKernel, ArgsId, args);
            cull.SetInt(DrawCountId, DrawCount);
            cull.SetInt(PartCountId, parts.Length);
            cull.Dispatch(clearKernel, Groups(DrawCount * parts.Length), 1, 1);

            cull.SetBuffer(cullKernel, InstancesId, instances);
            cull.SetBuffer(cullKernel, VariantStartsId, starts);
            cull.SetBuffer(cullKernel, VisibleId, visible);
            cull.SetBuffer(cullKernel, ArgsId, args);
            cull.SetVectorArray(PlanesId, planeVectors);
            cull.SetVector(CameraPositionId, camera.transform.position);
            cull.SetVector(DistancesId, new Vector4(settings.FineDistance, settings.MediumDistance, settings.CoarseDistance, settings.MaxDistance));
            cull.SetFloat(ShadowMarginId, settings.ShadowMargin);
            cull.SetVector(BoundsId, new Vector4(settings.PlantReach, settings.PlantMiddle, 0f, 0f));
            cull.SetInt(InstanceCountId, instanceCount);
            cull.SetInt(LevelCountId, levelCount);
            cull.Dispatch(cullKernel, Groups(instanceCount), 1, 1);
        }

        private uint[] BuildArgs()
        {
            var data = new uint[DrawCount * parts.Length * ArgsPerDraw];
            for (var part = 0; part < parts.Length; part++)
            for (var submesh = 0; submesh < DrawCount; submesh++)
            {
                var offset = (part * DrawCount + submesh) * ArgsPerDraw;
                data[offset] = parts[part].GetIndexCount(submesh);
                data[offset + 2] = parts[part].GetIndexStart(submesh);
                data[offset + 3] = parts[part].GetBaseVertex(submesh);
            }

            return data;
        }

        private static int[] StartsOf(IReadOnlyList<FloraInstance> plants, int variantCount)
        {
            var result = new int[variantCount];
            var counts = new int[variantCount];
            uint previous = 0;
            foreach (var plant in plants)
            {
                if (plant.Variant >= variantCount) throw new ArgumentException($"Plant variant {plant.Variant} is outside {variantCount} variants.");
                if (plant.Variant < previous) throw new ArgumentException("Plants must be sorted by variant.", nameof(plants));
                previous = plant.Variant;
                counts[plant.Variant]++;
            }

            for (var variant = 1; variant < variantCount; variant++) result[variant] = result[variant - 1] + counts[variant - 1];
            return result;
        }

        private static int Groups(int count) => Mathf.Max(1, Mathf.CeilToInt(count / (float)ThreadGroupSize));
    }

    /// <summary>Distances and limits for drawing one kind of plant.</summary>
    internal readonly struct FloraDrawSettings
    {
        public FloraDrawSettings(float fineDistance, float mediumDistance, float coarseDistance, float maxDistance, float fadeDistance,
            float shadowMargin, int shadowLevels, float plantReach, float plantMiddle)
        {
            FineDistance = fineDistance;
            MediumDistance = mediumDistance;
            CoarseDistance = coarseDistance;
            MaxDistance = maxDistance;
            FadeDistance = fadeDistance;
            ShadowMargin = shadowMargin;
            ShadowLevels = shadowLevels;
            PlantReach = plantReach;
            PlantMiddle = plantMiddle;
        }

        public float FineDistance { get; }
        public float MediumDistance { get; }
        public float CoarseDistance { get; }
        public float MaxDistance { get; }
        public float FadeDistance { get; }
        public float ShadowMargin { get; }
        public int ShadowLevels { get; }

        /// <summary>How far a plant at scale 1 reaches from its middle, metres.</summary>
        public float PlantReach { get; }

        /// <summary>Height of a plant's middle at scale 1, metres.</summary>
        public float PlantMiddle { get; }
    }
}
