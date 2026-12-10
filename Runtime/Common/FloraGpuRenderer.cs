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
    /// the parts share the one culling pass. Draws that cannot hold a plant this frame are not sent: see
    /// <see cref="FloraDrawPlan"/>. A renderer may have a shadow layer: every plant drawn once more at one cheap detail
    /// level, unseen, only to cast its shadow. The layer does not follow the view, so a plant out of the picture
    /// keeps its shadow in it.
    /// </summary>
    internal sealed class FloraGpuRenderer : IDisposable
    {
        /// <summary>For the constructor: the plants have no shadow layer.</summary>
        public const int NoShadowLayer = -1;

        private const int ArgsPerDraw = 5;
        private const int InstanceCountArg = 1;
        private const int IndexStartArg = 2;
        private const int BaseVertexArg = 3;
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
        private readonly int shadowLayerLevel;
        // Every plant's number in order, and one draw for each part and variant: the shadow layer draws them all.
        private readonly ComputeBuffer shadowVisible;
        private readonly ComputeBuffer shadowArgs;
        private readonly MaterialPropertyBlock shadowProperties = new MaterialPropertyBlock();
        private readonly Plane[] planes = new Plane[PlaneCount];
        private readonly Vector4[] planeVectors = new Vector4[PlaneCount];
        private readonly FloraDrawPlan plan;
        // For each part and draw, whether the part has anything to draw there.
        private readonly bool[] hasMesh;

        /// <param name="parts">In every part submesh <c>variant * levelCount + level</c> is that variant at that detail
        /// level; an empty submesh is not drawn.</param>
        /// <param name="plants">Sorted by variant.</param>
        /// <param name="shadowLayerLevel">The detail level the shadow layer is drawn at, or <see cref="NoShadowLayer"/>.</param>
        public FloraGpuRenderer(IReadOnlyList<Mesh> parts, ComputeShader cull, IReadOnlyList<FloraInstance> plants, int variantCount,
            int levelCount, int shadowLayerLevel = NoShadowLayer)
        {
            if (shadowLayerLevel != NoShadowLayer && (shadowLayerLevel < 0 || shadowLayerLevel >= levelCount))
                throw new ArgumentOutOfRangeException(nameof(shadowLayerLevel), shadowLayerLevel, $"There are {levelCount} detail levels.");
            this.shadowLayerLevel = shadowLayerLevel;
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
            plan = new FloraDrawPlan(plants, variantCount, levelCount);
            hasMesh = new bool[DrawCount * this.parts.Length];
            for (var part = 0; part < this.parts.Length; part++)
            for (var draw = 0; draw < DrawCount; draw++)
                hasMesh[part * DrawCount + draw] = this.parts[part].GetIndexCount(draw) > 0;
            if (shadowLayerLevel == NoShadowLayer) return;

            var order = new uint[instanceCount];
            for (var index = 0; index < instanceCount; index++) order[index] = (uint)index;
            shadowVisible = new ComputeBuffer(instanceCount, sizeof(uint));
            shadowVisible.SetData(order);
            shadowArgs = new ComputeBuffer(variantCount * this.parts.Length * ArgsPerDraw, sizeof(uint), ComputeBufferType.IndirectArguments);
            shadowArgs.SetData(BuildShadowArgs());
        }

        private int DrawCount => variantCount * levelCount;

        /// <summary>
        /// Whether any plant can be drawn for this camera: false when all of them are out of view or too far, and then
        /// <see cref="Draw"/> does nothing, so the caller may skip getting ready for it.
        /// </summary>
        public bool CanSee(Camera camera, FloraDrawSettings settings)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            for (var index = 0; index < PlaneCount; index++)
                planeVectors[index] = new Vector4(planes[index].normal.x, planes[index].normal.y, planes[index].normal.z, planes[index].distance);
            return plan.Update(camera.transform.position, planeVectors, settings);
        }

        /// <param name="materials">One for each part, in the order of the parts.</param>
        public void Draw(Camera camera, FloraDrawSettings settings, IReadOnlyList<Material> materials, Bounds bounds, int layer)
        {
            if (materials == null || materials.Count != parts.Length)
                throw new ArgumentException($"Expected {parts.Length} materials, one for each part.", nameof(materials));
            if (!CanSee(camera, settings)) return;
            Cull(camera, settings);
            properties.SetBuffer(InstancesId, instances);
            properties.SetBuffer(VisibleId, visible);
            properties.SetFloat(MaxDistanceId, settings.MaxDistance);
            properties.SetFloat(FadeDistanceId, settings.FadeDistance);
            for (var variant = 0; variant < variantCount; variant++)
            for (var level = 0; level < levelCount; level++)
            {
                if (!plan.CanHold(variant, level)) continue;
                var draw = variant * levelCount + level;
                properties.SetInt(VisibleOffsetId, level * instanceCount + variantStarts[variant]);
                var shadows = level < settings.ShadowLevels ? ShadowCastingMode.On : ShadowCastingMode.Off;
                for (var part = 0; part < parts.Length; part++)
                {
                    if (!hasMesh[part * DrawCount + draw]) continue;
                    var argsOffset = (part * DrawCount + draw) * ArgsPerDraw * sizeof(uint);
                    Graphics.DrawMeshInstancedIndirect(parts[part], draw, materials[part], bounds, args, argsOffset, properties, shadows,
                        true, layer);
                }
            }
        }

        /// <summary>Whether the shadow layer has a plant within <paramref name="range"/> of the camera.</summary>
        public bool CastsShadows(Camera camera, float range)
        {
            if (shadowArgs == null) return false;
            var eye = camera.transform.position;
            for (var variant = 0; variant < variantCount; variant++)
                if (plan.HasPlantsWithin(variant, eye, range))
                    return true;
            return false;
        }

        /// <summary>
        /// Draws the shadow layer: the plants of every variant that grows within <paramref name="range"/> of the camera,
        /// unseen and casting shadows. With it the plants drawn by <see cref="Draw"/> should cast none.
        /// </summary>
        /// <param name="materials">One for each part, in the order of the parts.</param>
        public void DrawShadowLayer(Camera camera, float range, FloraDrawSettings settings, IReadOnlyList<Material> materials, Bounds bounds,
            int layer)
        {
            if (shadowArgs == null) throw new InvalidOperationException("These plants were built without a shadow layer.");
            if (materials == null || materials.Count != parts.Length)
                throw new ArgumentException($"Expected {parts.Length} materials, one for each part.", nameof(materials));
            var eye = camera.transform.position;
            shadowProperties.SetBuffer(InstancesId, instances);
            shadowProperties.SetBuffer(VisibleId, shadowVisible);
            shadowProperties.SetFloat(MaxDistanceId, settings.MaxDistance);
            shadowProperties.SetFloat(FadeDistanceId, settings.FadeDistance);
            for (var variant = 0; variant < variantCount; variant++)
            {
                if (!plan.HasPlantsWithin(variant, eye, range)) continue;
                var draw = variant * levelCount + shadowLayerLevel;
                shadowProperties.SetInt(VisibleOffsetId, variantStarts[variant]);
                for (var part = 0; part < parts.Length; part++)
                {
                    if (!hasMesh[part * DrawCount + draw]) continue;
                    var argsOffset = (part * variantCount + variant) * ArgsPerDraw * sizeof(uint);
                    Graphics.DrawMeshInstancedIndirect(parts[part], draw, materials[part], bounds, shadowArgs, argsOffset, shadowProperties,
                        ShadowCastingMode.ShadowsOnly, false, layer);
                }
            }
        }

        public void Dispose()
        {
            instances.Release();
            starts.Release();
            visible.Release();
            args.Release();
            shadowVisible?.Release();
            shadowArgs?.Release();
        }

        // Reads the planes CanSee has just worked out for this camera.
        private void Cull(Camera camera, FloraDrawSettings settings)
        {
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
                data[offset + IndexStartArg] = parts[part].GetIndexStart(submesh);
                data[offset + BaseVertexArg] = parts[part].GetBaseVertex(submesh);
            }

            return data;
        }

        // One draw for each part and variant: all the variant's plants at the shadow layer's detail level.
        private uint[] BuildShadowArgs()
        {
            var data = new uint[variantCount * parts.Length * ArgsPerDraw];
            for (var part = 0; part < parts.Length; part++)
            for (var variant = 0; variant < variantCount; variant++)
            {
                var submesh = variant * levelCount + shadowLayerLevel;
                var end = variant + 1 < variantCount ? variantStarts[variant + 1] : instanceCount;
                var offset = (part * variantCount + variant) * ArgsPerDraw;
                data[offset] = parts[part].GetIndexCount(submesh);
                data[offset + InstanceCountArg] = (uint)(end - variantStarts[variant]);
                data[offset + IndexStartArg] = parts[part].GetIndexStart(submesh);
                data[offset + BaseVertexArg] = parts[part].GetBaseVertex(submesh);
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
