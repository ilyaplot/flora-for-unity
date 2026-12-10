using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Flora
{
/// <summary>
/// GPU instanced grass: a compute shader places the blades on a grid, culls them every frame
/// and sorts the visible ones into three levels of detail drawn with indirect instancing.
/// </summary>
[ExecuteAlways]
public class GrassRenderer : MonoBehaviour
{
    [Header("Grass Settings")]
    [SerializeField] private Mesh customGrassMesh;
    [SerializeField] private int grassCount = 1000000; // 1 million grass blades
    [SerializeField] private float terrainSize = 100f;
    [SerializeField] private float minGrassHeight = 0.3f;
    [SerializeField] private float maxGrassHeight = 1.0f;
    [SerializeField, Range(1, 15)] private int lod0Segments = 5;
    [SerializeField, Range(1, 15)] private int lod1Segments = 3;
    [SerializeField, Range(1, 15)] private int lod2Segments = 1;
    [SerializeField] private float lod0Distance = 30.0f;
    [SerializeField] private float lod1Distance = 60.0f;
    [SerializeField] private float maxDrawDistance = 150.0f;
    [SerializeField] private float windDisableDistance = 50.0f; // Distance to stop wind calculations

    [Header("Density Scaling")]
    [SerializeField] private bool enableDensityScaling = true;
    [SerializeField] private float minDensity = 0.1f; // Minimum density at max distance
    [SerializeField] private float densityFalloffStart = 50.0f; // Distance where density starts dropping
    [SerializeField, Range(0, 2)] private float widthCompensation = 1.0f; // Adjust grass width in falloff

    [Header("Generation Settings")]
    [SerializeField] private float clumpScale = 0.05f;
    [SerializeField] private float clumpStrength = 0.8f;
    [SerializeField] private float heightScale = 0.05f;
    [SerializeField] private float heightFactor = 0.5f;
    [SerializeField, Range(0, 1)] private float angleVariation = 1.0f;
    // > 0 turns the height noise into cushions (see _CushionSpread in GrassCompute).
    [SerializeField, Range(0, 0.5f)] private float cushionSpread = 0f;
    [SerializeField, Range(0, 1)] private float cameraFacing = 0.0f; // How much grass faces the camera

    [Header("References")]
    [SerializeField] private ComputeShader computeShader;
    [SerializeField] private ComputeShader hizComputeShader; // Added HiZ Compute Shader
    [SerializeField] private Material grassMaterial;
    [SerializeField] private Terrain terrain; // Added Terrain reference
    

    private Mesh grassMeshLOD0;
    private Mesh grassMeshLOD1;
    private Mesh grassMeshLOD2;

    [Header("Rendering")]
    [SerializeField] private bool castShadows = true;
    [SerializeField] private bool castShadowsLOD1 = false; // Optimization: Disable shadows for far grass
    [SerializeField] private bool castShadowsLOD2 = false;
    [SerializeField] private bool receiveShadows = true;
    [SerializeField] private bool useOcclusionCulling = true;
    [SerializeField] private float occlusionBias = 0.1f;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private bool renderInEditMode = true;

    // HiZ Variables
    private RenderTexture hizTexture;
    // A mip cannot be read and written in one dispatch on every API, so each reduce writes here first.
    private RenderTexture hizScratch;
    private int hizKernelBlit;
    private int hizKernelReduce;
    private Vector2 hizScreenSize;
    private int hizMipCount;
    // The depth pyramid is built inside the camera's render graph, where the depth texture exists;
    // culling on the next frame reads it.
    private HiZPass hizPass;
    private RTHandle hizHandle;
    private RTHandle hizScratchHandle;
    private bool hizReady;

    [Header("Debug")]
    [SerializeField] private bool showDebugUI = false;
    private uint[] debugArgsLOD0 = new uint[5];
    private uint[] debugArgsLOD1 = new uint[5];
    private uint[] debugArgsLOD2 = new uint[5];
    private int visibleCountLOD0;
    private int visibleCountLOD1;
    private int visibleCountLOD2;

    [Header("Painting")]
    [SerializeField] private Texture2D densityMap;
    [SerializeField] private float densityThreshold = 0.1f;

    // Thread group sizes of the kernels in GrassCompute.compute and HiZGenerator.compute.
    private const int HiZThreadGroupSize = 8;
    private const int MaxBladesPerRow = 46340; // the square still fits in an int
    private const int ArgsInstanceCountOffset = sizeof(uint);

    // Blades actually generated: grassCount rounded up to a full square grid.
    private int bladeCount;
    private bool ownsMeshes;

    // Compute buffer to hold grass data
    private ComputeBuffer sourceGrassBuffer;
    private ComputeBuffer culledGrassBufferLOD0;
    private ComputeBuffer culledGrassBufferLOD1;
    private ComputeBuffer culledGrassBufferLOD2;
    
    // Indirect arguments buffer for DrawMeshInstancedIndirect
    private ComputeBuffer argsBufferLOD0;
    private ComputeBuffer argsBufferLOD1;
    private ComputeBuffer argsBufferLOD2;

    private MaterialPropertyBlock visualMPB;
    
    // Grass data structure - must match compute shader
    private struct GrassData
    {
        public Vector3 position;       // 12 bytes
        public uint facing;            // 4 bytes (Packed half2)
        public uint heightWidth;       // 4 bytes (Packed half2)
        public uint windStiffness;     // 4 bytes (Packed half2)
        
        // Size in bytes: 12 + 4 + 4 + 4 = 24 bytes
        public static int Size => 24;
    }

    private Bounds renderBounds;
    private int kernelIndex;
    private int cullKernelIndex;
    private uint threadGroupSize;
    private Plane[] cameraFrustumPlanes = new Plane[6];
    private float[] frustumPlaneFloats = new float[24]; // 6 planes * 4 floats
    private bool needsUpdate = false;

    private void OnValidate()
    {
        needsUpdate = true;
    }

    /// <summary>Rebuilds the grass on the next frame, after settings were changed from code.</summary>
    public void Refresh()
    {
        needsUpdate = true;
    }

    /// <summary>Painted density map (red channel, sampled as a colour texture). Blades are kept where it is above <see cref="DensityThreshold"/>.</summary>
    public Texture2D DensityMap
    {
        get => densityMap;
        set
        {
            densityMap = value;
            needsUpdate = true;
        }
    }

    public float DensityThreshold
    {
        get => densityThreshold;
        set
        {
            densityThreshold = value;
            needsUpdate = true;
        }
    }

    /// <summary>Draw the grass outside Play mode.</summary>
    public bool RenderInEditMode
    {
        get => renderInEditMode;
        set => renderInEditMode = value;
    }

    /// <summary>Number of generated blades: grassCount rounded up to a full square grid.</summary>
    public int BladeCount => bladeCount;

    /// <summary>Height of the hollows between cushions as a share of full height (heightFactor); the grass is rebuilt on the next frame.</summary>
    public float CushionFloor
    {
        get => heightFactor;
        set
        {
            heightFactor = value;
            needsUpdate = true;
        }
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        Build();
    }

    private bool Build()
    {
        ReleaseResources();
        if (computeShader == null || grassMaterial == null)
        {
            Debug.LogWarning("GrassRenderer: assign the compute shader and the grass material.", this);
            return false;
        }

        UpdateMeshes();
        InitializeBuffers();
        DispatchComputeShader();
        return true;
    }

    private Camera ActiveCamera => mainCamera != null ? mainCamera : Camera.main;

    private void UpdateMeshes()
    {
        DestroyOwnedMeshes();
        ownsMeshes = customGrassMesh == null;
        if (customGrassMesh != null)
        {
            grassMeshLOD0 = customGrassMesh;
            grassMeshLOD1 = customGrassMesh;
            grassMeshLOD2 = customGrassMesh;
        }
        else
        {
            grassMeshLOD0 = CreateGrassBladeMesh(lod0Segments);
            grassMeshLOD1 = CreateGrassBladeMesh(lod1Segments);
            grassMeshLOD2 = CreateGrassBladeMesh(lod2Segments);
        }
    }

    private void InitializeBuffers()
    {
        // A square grid: grassCount rounded up to the next square.
        int grassPerRow = BladesPerRow(grassCount);
        bladeCount = grassPerRow * grassPerRow;

        sourceGrassBuffer = new ComputeBuffer(bladeCount, GrassData.Size);
        culledGrassBufferLOD0 = new ComputeBuffer(bladeCount, GrassData.Size, ComputeBufferType.Append);
        culledGrassBufferLOD1 = new ComputeBuffer(bladeCount, GrassData.Size, ComputeBufferType.Append);
        culledGrassBufferLOD2 = new ComputeBuffer(bladeCount, GrassData.Size, ComputeBufferType.Append);

        // Create indirect arguments buffer for LOD0
        uint[] argsLOD0 = new uint[5];
        argsLOD0[0] = grassMeshLOD0.GetIndexCount(0);
        argsLOD0[1] = 0; 
        argsLOD0[2] = grassMeshLOD0.GetIndexStart(0);
        argsLOD0[3] = grassMeshLOD0.GetBaseVertex(0);
        argsLOD0[4] = 0;

        argsBufferLOD0 = new ComputeBuffer(1, argsLOD0.Length * sizeof(uint), ComputeBufferType.IndirectArguments);
        argsBufferLOD0.SetData(argsLOD0);

        // Create indirect arguments buffer for LOD1
        uint[] argsLOD1 = new uint[5];
        argsLOD1[0] = grassMeshLOD1.GetIndexCount(0);
        argsLOD1[1] = 0; 
        argsLOD1[2] = grassMeshLOD1.GetIndexStart(0);
        argsLOD1[3] = grassMeshLOD1.GetBaseVertex(0);
        argsLOD1[4] = 0;

        argsBufferLOD1 = new ComputeBuffer(1, argsLOD1.Length * sizeof(uint), ComputeBufferType.IndirectArguments);
        argsBufferLOD1.SetData(argsLOD1);

        // Create indirect arguments buffer for LOD2
        uint[] argsLOD2 = new uint[5];
        argsLOD2[0] = grassMeshLOD2.GetIndexCount(0);
        argsLOD2[1] = 0; 
        argsLOD2[2] = grassMeshLOD2.GetIndexStart(0);
        argsLOD2[3] = grassMeshLOD2.GetBaseVertex(0);
        argsLOD2[4] = 0;

        argsBufferLOD2 = new ComputeBuffer(1, argsLOD2.Length * sizeof(uint), ComputeBufferType.IndirectArguments);
        argsBufferLOD2.SetData(argsLOD2);

        // Set render bounds (large enough to contain all grass)
        renderBounds = new Bounds(Vector3.zero, Vector3.one * terrainSize * 2);

        // Get compute shader kernel
        kernelIndex = computeShader.FindKernel("CSMain");
        cullKernelIndex = computeShader.FindKernel("CSCull");
        computeShader.GetKernelThreadGroupSizes(kernelIndex, out threadGroupSize, out _, out _);
    }

    /// <summary>Blades per grid row for a requested blade count, at least 1.</summary>
    internal static int BladesPerRow(int requestedCount)
    {
        return Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max(1, requestedCount))), 1, MaxBladesPerRow);
    }

    private void DispatchComputeShader()
    {
        int grassPerRow = BladesPerRow(grassCount);

        // Set compute shader parameters
        computeShader.SetBuffer(kernelIndex, "grassDataBuffer", sourceGrassBuffer);
        computeShader.SetVector("_ObjectPosition", transform.position); // Pass object position
        computeShader.SetFloat("_TerrainSize", terrainSize);
        computeShader.SetFloat("_MinHeight", minGrassHeight);
        computeShader.SetFloat("_MaxHeight", maxGrassHeight);
        computeShader.SetInt("_GrassCount", bladeCount);
        computeShader.SetInt("_GrassPerRow", grassPerRow);

        // New Parameters
        computeShader.SetFloat("_ClumpScale", clumpScale);
        computeShader.SetFloat("_ClumpStrength", clumpStrength);
        computeShader.SetFloat("_HeightScale", heightScale);
        computeShader.SetFloat("_HeightFactor", heightFactor);
        computeShader.SetFloat("_CushionSpread", cushionSpread);
        computeShader.SetFloat("_AngleVariation", angleVariation);

        // Terrain Integration
        if (terrain != null)
        {
            computeShader.SetTexture(kernelIndex, "_HeightMap", terrain.terrainData.heightmapTexture);
            computeShader.SetVector("_TerrainSizeData", terrain.terrainData.size);
            computeShader.SetVector("_TerrainPos", terrain.transform.position);
        }
        else
        {
            // A kernel with an unbound texture is not dispatched at all, so bind a placeholder.
            computeShader.SetTexture(kernelIndex, "_HeightMap", Texture2D.blackTexture);
            computeShader.SetVector("_TerrainSizeData", Vector4.zero);
        }

        // Density Map Integration
        if (densityMap != null)
        {
            computeShader.SetTexture(kernelIndex, "_DensityMap", densityMap);
            computeShader.SetBool("_UseDensityMap", true);
            computeShader.SetFloat("_DensityThreshold", densityThreshold);
        }
        else
        {
            // A kernel with an unbound texture is not dispatched at all, so bind a placeholder.
            computeShader.SetTexture(kernelIndex, "_DensityMap", Texture2D.whiteTexture);
            computeShader.SetBool("_UseDensityMap", false);
        }

        // Calculate thread groups needed
        int threadGroups = Mathf.CeilToInt((float)bladeCount / threadGroupSize);
        computeShader.Dispatch(kernelIndex, threadGroups, 1, 1);
    }

    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (!useOcclusionCulling || hizComputeShader == null || camera != ActiveCamera) return;

        UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
        if (cameraData == null || cameraData.scriptableRenderer == null) return;

        hizPass ??= new HiZPass();
        hizPass.Owner = this;
        hizPass.ConfigureInput(ScriptableRenderPassInput.Depth);
        cameraData.scriptableRenderer.EnqueuePass(hizPass);
    }

    private void EnsureHiZTextures(int width, int height)
    {
        // The pyramid is a power of two; the depth sits in its bottom-left corner.
        int hizWidth = Mathf.NextPowerOfTwo(width);
        int hizHeight = Mathf.NextPowerOfTwo(height);

        if (hizTexture == null || hizTexture.width != hizWidth || hizTexture.height != hizHeight)
        {
            ReleaseHiZ();

            int mipCount = Mathf.FloorToInt(Mathf.Log(Mathf.Max(hizWidth, hizHeight), 2)) + 1;
            hizTexture = CreateHiZTexture(hizWidth, hizHeight, mipCount);
            hizScratch = CreateHiZTexture(hizWidth, hizHeight, mipCount);
            hizHandle = RTHandles.Alloc(hizTexture);
            hizScratchHandle = RTHandles.Alloc(hizScratch);

            hizKernelBlit = hizComputeShader.FindKernel("BlitDepth");
            hizKernelReduce = hizComputeShader.FindKernel("ReduceDepth");
        }
    }

    private void RecordHiZ(CommandBuffer cmd, RenderTargetIdentifier depthTexture, int width, int height)
    {
        int hizWidth = hizTexture.width;
        int hizHeight = hizTexture.height;
        int mips = hizTexture.mipmapCount - 1;
        int reverseZ = SystemInfo.usesReversedZBuffer ? 1 : 0;

        // Mip 0: a copy of the depth, and far depth outside the screen.
        cmd.SetComputeTextureParam(hizComputeShader, hizKernelBlit, "_InputDepthTexture", depthTexture);
        cmd.SetComputeTextureParam(hizComputeShader, hizKernelBlit, "_OutputDepthTexture", hizTexture, 0);
        cmd.SetComputeVectorParam(hizComputeShader, "_TextureSize", new Vector4(hizWidth, hizHeight, 1f / hizWidth, 1f / hizHeight));
        cmd.SetComputeVectorParam(hizComputeShader, "_InputTextureSize", new Vector4(width, height, 1f / width, 1f / height));
        cmd.SetComputeIntParam(hizComputeShader, "_ReverseZ", reverseZ);
        cmd.DispatchCompute(hizComputeShader, hizKernelBlit, ThreadGroups(hizWidth), ThreadGroups(hizHeight), 1);

        // Each next mip keeps the farthest depth of a 2x2 block of the previous one.
        // A mip cannot be read and written in one dispatch on every API, so it goes through the scratch texture.
        for (int i = 0; i < mips; i++)
        {
            int sourceWidth = Mathf.Max(1, hizWidth >> i);
            int sourceHeight = Mathf.Max(1, hizHeight >> i);
            int nextWidth = Mathf.Max(1, hizWidth >> (i + 1));
            int nextHeight = Mathf.Max(1, hizHeight >> (i + 1));

            cmd.SetComputeTextureParam(hizComputeShader, hizKernelReduce, "_InputDepthTexture", hizTexture);
            cmd.SetComputeIntParam(hizComputeShader, "_SourceMip", i);
            cmd.SetComputeTextureParam(hizComputeShader, hizKernelReduce, "_OutputDepthTexture", hizScratch, i + 1);
            cmd.SetComputeVectorParam(hizComputeShader, "_TextureSize", new Vector4(nextWidth, nextHeight, 1f / nextWidth, 1f / nextHeight));
            cmd.SetComputeVectorParam(hizComputeShader, "_InputTextureSize", new Vector4(sourceWidth, sourceHeight, 1f / sourceWidth, 1f / sourceHeight));
            cmd.DispatchCompute(hizComputeShader, hizKernelReduce, ThreadGroups(nextWidth), ThreadGroups(nextHeight), 1);
            cmd.CopyTexture(hizScratch, 0, i + 1, hizTexture, 0, i + 1);
        }

        hizScreenSize = new Vector2(width, height);
        hizMipCount = mips + 1;
        hizReady = true;
    }

    private void ReleaseHiZ()
    {
        hizReady = false;
        hizHandle = null;
        hizScratchHandle = null;
        DestroyTexture(hizTexture);
        DestroyTexture(hizScratch);
        hizTexture = null;
        hizScratch = null;
    }

    private static void DestroyTexture(RenderTexture texture)
    {
        if (texture == null) return;
        texture.Release();
        if (Application.isPlaying) Destroy(texture);
        else DestroyImmediate(texture);
    }

    /// <summary>Builds the depth pyramid from the camera depth texture once the scene is drawn.</summary>
    private sealed class HiZPass : ScriptableRenderPass
    {
        private sealed class PassData
        {
            public GrassRenderer Owner;
            public TextureHandle Depth;
            public int Width;
            public int Height;
        }

        public GrassRenderer Owner;

        public HiZPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            profilingSampler = new ProfilingSampler("Flora HiZ");
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (Owner == null || Owner.hizComputeShader == null) return;

            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            TextureHandle depth = resources.cameraDepthTexture;
            if (!depth.IsValid()) return;

            RenderTextureDescriptor target = frameData.Get<UniversalCameraData>().cameraTargetDescriptor;
            if (target.width <= 0 || target.height <= 0) return;
            Owner.EnsureHiZTextures(target.width, target.height);

            using (IUnsafeRenderGraphBuilder builder = renderGraph.AddUnsafePass("Flora HiZ", out PassData data, profilingSampler))
            {
                data.Owner = Owner;
                data.Depth = depth;
                data.Width = target.width;
                data.Height = target.height;
                builder.UseTexture(depth, AccessFlags.Read);
                builder.UseTexture(renderGraph.ImportTexture(Owner.hizHandle), AccessFlags.ReadWrite);
                builder.UseTexture(renderGraph.ImportTexture(Owner.hizScratchHandle), AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((PassData pass, UnsafeGraphContext context) =>
                {
                    if (pass.Owner == null || pass.Owner.hizTexture == null) return;
                    RTHandle depthHandle = pass.Depth;
                    pass.Owner.RecordHiZ(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd), depthHandle, pass.Width, pass.Height);
                });
            }
        }
    }

    private static RenderTexture CreateHiZTexture(int width, int height, int mipCount)
    {
        // The mip count has to be in the descriptor: the plain constructor makes a single mip,
        // and then every level above 0 reads as empty.
        var descriptor = new RenderTextureDescriptor(width, height, RenderTextureFormat.RFloat, 0, mipCount)
        {
            enableRandomWrite = true,
            useMipMap = true,
            autoGenerateMips = false,
        };
        var texture = new RenderTexture(descriptor) { filterMode = FilterMode.Point };
        texture.Create();
        return texture;
    }

    private static int ThreadGroups(int pixels)
    {
        return Mathf.CeilToInt(pixels / (float)HiZThreadGroupSize);
    }

    private void Update()
    {
        // Edit Mode Rendering Check
        if (!Application.isPlaying && !renderInEditMode) return;

        if (needsUpdate)
        {
            needsUpdate = false;
            Build();
        }
        
        // Update material properties every frame
        grassMaterial.SetFloat("_WindDisableDistance", windDisableDistance);
        grassMaterial.SetFloat("_CameraFacing", cameraFacing);

        if (sourceGrassBuffer == null || argsBufferLOD0 == null || culledGrassBufferLOD0 == null) return;

        Camera cullingCamera = ActiveCamera;
        if (cullingCamera == null) return;

        // Get frustum planes
        GeometryUtility.CalculateFrustumPlanes(cullingCamera, cameraFrustumPlanes);

        // A patch too far away or out of view has no blade to draw: skip its culling pass and its draws.
        if (!PatchBox().CanBeDrawn(cullingCamera.transform.position, cameraFrustumPlanes, maxDrawDistance)) return;

        // 1. Frustum Culling
        // Reset counters
        culledGrassBufferLOD0.SetCounterValue(0);
        culledGrassBufferLOD1.SetCounterValue(0);
        culledGrassBufferLOD2.SetCounterValue(0);

        for (int i = 0; i < 6; i++)
        {
            Vector3 normal = cameraFrustumPlanes[i].normal;
            float distance = cameraFrustumPlanes[i].distance;
            frustumPlaneFloats[i * 4 + 0] = normal.x;
            frustumPlaneFloats[i * 4 + 1] = normal.y;
            frustumPlaneFloats[i * 4 + 2] = normal.z;
            frustumPlaneFloats[i * 4 + 3] = distance;
        }

        // Set culling parameters
        computeShader.SetBuffer(cullKernelIndex, "_SourceGrassBuffer", sourceGrassBuffer);
        computeShader.SetBuffer(cullKernelIndex, "_CulledGrassBufferLOD0", culledGrassBufferLOD0);
        computeShader.SetBuffer(cullKernelIndex, "_CulledGrassBufferLOD1", culledGrassBufferLOD1);
        computeShader.SetBuffer(cullKernelIndex, "_CulledGrassBufferLOD2", culledGrassBufferLOD2);
        computeShader.SetFloats("_FrustumPlanes", frustumPlaneFloats);
        computeShader.SetInt("_GrassCount", bladeCount);
        // Optimization: Pass squared distances to avoid sqrt in shader
        computeShader.SetFloat("_LOD0DistanceSq", lod0Distance * lod0Distance);
        computeShader.SetFloat("_LOD1DistanceSq", lod1Distance * lod1Distance);
        computeShader.SetFloat("_MaxDrawDistanceSq", maxDrawDistance * maxDrawDistance);
        computeShader.SetFloat("_MaxDrawDistance", maxDrawDistance);
        computeShader.SetVector("_CameraPosition", cullingCamera.transform.position);

        // Density Scaling
        computeShader.SetBool("_EnableDensityScaling", enableDensityScaling);
        computeShader.SetFloat("_MinDensity", minDensity);
        computeShader.SetFloat("_DensityFalloffStart", densityFalloffStart);
        computeShader.SetFloat("_WidthCompensation", widthCompensation);

        // Occlusion Culling
        bool canUseOcclusion = useOcclusionCulling && hizReady && hizTexture != null && hizComputeShader != null;

        computeShader.SetBool("_UseOcclusionCulling", canUseOcclusion);
        if (!canUseOcclusion)
        {
            // Without occlusion CSCull still declares _HiZTexture; unbound, the kernel is skipped and no grass is drawn.
            computeShader.SetTexture(cullKernelIndex, "_HiZTexture", Texture2D.blackTexture);
        }
        if (canUseOcclusion)
        {
            computeShader.SetTexture(cullKernelIndex, "_HiZTexture", hizTexture);
            computeShader.SetVector("_HiZTextureSize", hizScreenSize);
            computeShader.SetInt("_HiZMipCount", hizMipCount);
            computeShader.SetBool("_ReverseZ", SystemInfo.usesReversedZBuffer);
            
            // Calculate VP Matrix
            Matrix4x4 proj = GL.GetGPUProjectionMatrix(cullingCamera.projectionMatrix, false);
            Matrix4x4 vp = proj * cullingCamera.worldToCameraMatrix;
            computeShader.SetMatrix("_VPMatrix", vp);
            
            computeShader.SetFloat("_OcclusionBias", occlusionBias);

            // Calculate ZBufferParams for LinearEyeDepth
            float near = cullingCamera.nearClipPlane;
            float far = cullingCamera.farClipPlane;
            Vector4 zBufferParams;

            // Unity uses reversed Z buffer on most modern platforms (DX11, DX12, Metal, Consoles)
            if (SystemInfo.usesReversedZBuffer)
            {
                zBufferParams = new Vector4(-1.0f + far / near, 1.0f, (-1.0f + far / near) / far, 1.0f / far);
            }
            else
            {
                zBufferParams = new Vector4(1.0f - far / near, far / near, (1.0f - far / near) / far, (far / near) / far);
            }
            computeShader.SetVector("_ZBufferParams", zBufferParams);
        }

        // Dispatch culling
        int threadGroups = Mathf.CeilToInt((float)bladeCount / threadGroupSize);
        computeShader.Dispatch(cullKernelIndex, threadGroups, 1, 1);

        // Copy count to args buffers
        ComputeBuffer.CopyCount(culledGrassBufferLOD0, argsBufferLOD0, ArgsInstanceCountOffset);
        ComputeBuffer.CopyCount(culledGrassBufferLOD1, argsBufferLOD1, ArgsInstanceCountOffset);
        ComputeBuffer.CopyCount(culledGrassBufferLOD2, argsBufferLOD2, ArgsInstanceCountOffset);

        // Debug Readback (Warning: Causes GPU stall, only use for debugging)
        if (showDebugUI)
        {
            argsBufferLOD0.GetData(debugArgsLOD0);
            argsBufferLOD1.GetData(debugArgsLOD1);
            argsBufferLOD2.GetData(debugArgsLOD2);
            visibleCountLOD0 = (int)debugArgsLOD0[1];
            visibleCountLOD1 = (int)debugArgsLOD1[1];
            visibleCountLOD2 = (int)debugArgsLOD2[1];
        }

        // Initialize MaterialPropertyBlocks if needed
        if (visualMPB == null) visualMPB = new MaterialPropertyBlock();

        // Update bounds to follow object
        renderBounds.center = transform.position;

        // 2. Render LOD0 (High Quality)
        visualMPB.SetBuffer("_GrassDataBuffer", culledGrassBufferLOD0);
        Graphics.DrawMeshInstancedIndirect(
            grassMeshLOD0,
            0,
            grassMaterial,
            renderBounds,
            argsBufferLOD0,
            0,
            visualMPB,
            castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off,
            receiveShadows,
            0,
            null
        );

        // 3. Render LOD1 (Medium Quality)
        visualMPB.SetBuffer("_GrassDataBuffer", culledGrassBufferLOD1);
        Graphics.DrawMeshInstancedIndirect(
            grassMeshLOD1,
            0,
            grassMaterial,
            renderBounds,
            argsBufferLOD1,
            0,
            visualMPB,
            (castShadows && castShadowsLOD1) ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off,
            receiveShadows,
            0,
            null
        );

        // 4. Render LOD2 (Low Quality)
        visualMPB.SetBuffer("_GrassDataBuffer", culledGrassBufferLOD2);
        Graphics.DrawMeshInstancedIndirect(
            grassMeshLOD2,
            0,
            grassMaterial,
            renderBounds,
            argsBufferLOD2,
            0,
            visualMPB,
            (castShadows && castShadowsLOD2) ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off,
            receiveShadows,
            0,
            null
        );
    }

    // Where the placing shader can put a blade: the square, the jitter of one grid cell, the clump offset, and the
    // ground anywhere between the object's height and the terrain's range.
    private GrassPatchBox PatchBox()
    {
        Vector3 centre = transform.position;
        float lowestGround = centre.y;
        float highestGround = centre.y;
        if (terrain != null && terrain.terrainData != null)
        {
            float terrainBase = terrain.transform.position.y;
            lowestGround = Mathf.Min(lowestGround, terrainBase);
            highestGround = Mathf.Max(highestGround, terrainBase + terrain.terrainData.size.y);
        }

        float cellSize = terrainSize / BladesPerRow(grassCount);
        // The height factor scales a blade's height and is 1 at most unless set higher on purpose.
        float tallestBlade = Mathf.Max(minGrassHeight, maxGrassHeight) * Mathf.Max(1f, heightFactor);
        return new GrassPatchBox(centre, terrainSize, cellSize + Mathf.Abs(clumpStrength), lowestGround, highestGround, tallestBlade);
    }

    /// <summary>
    /// Creates a simple grass blade mesh (quad that's thin and tall)
    /// </summary>
    private Mesh CreateGrassBladeMesh(int segments)
    {
        Mesh mesh = new Mesh();
        mesh.name = "GrassBlade";

        // Validate segments
        segments = Mathf.Max(1, segments);

        float height = 1f; // Will be scaled by grass height
        float baseWidth = 0.05f; // Fixed base width, actual width controlled by shader

        // Vertices
        // We have (segments) levels of quads, but the last one converges to a point.
        // Levels 0 to segments-1 are pairs of vertices.
        // Level segments is a single vertex (the tip).
        // Total vertices: segments * 2 + 1
        
        int numVerts = segments * 2 + 1;
        Vector3[] vertices = new Vector3[numVerts];
        Vector2[] uvs = new Vector2[numVerts];
        Vector3[] normals = new Vector3[numVerts];
        
        for (int i = 0; i < segments; i++)
        {
            float t = i / (float)segments; // 0 to almost 1
            float y = t * height;
            
            // Taper width: starts at baseWidth, goes to 0 at top
            // Using a slight curve for more organic look: width * (1 - t^2) or similar
            // Let's stick to the previous look: slightly wider at bottom
            float w = baseWidth * (1.0f - t); 
            
            // Left vertex
            vertices[i * 2] = new Vector3(-w * 0.5f, y, 0);
            uvs[i * 2] = new Vector2(0, t);
            normals[i * 2] = Vector3.forward;
            
            // Right vertex
            vertices[i * 2 + 1] = new Vector3(w * 0.5f, y, 0);
            uvs[i * 2 + 1] = new Vector2(1, t);
            normals[i * 2 + 1] = Vector3.forward;
        }
        
        // Top vertex (Tip)
        vertices[numVerts - 1] = new Vector3(0, height, 0);
        uvs[numVerts - 1] = new Vector2(0.5f, 1);
        normals[numVerts - 1] = Vector3.forward;
        
        // Triangles
        // (segments - 1) quads + 1 top triangle
        // Each quad is 2 triangles (6 indices)
        // Top triangle is 3 indices
        int numTriangles = (segments - 1) * 2 + 1;
        int[] triangles = new int[numTriangles * 3];
        
        int triIndex = 0;
        for (int i = 0; i < segments - 1; i++)
        {
            int baseIndex = i * 2;
            // Triangle 1
            triangles[triIndex++] = baseIndex;
            triangles[triIndex++] = baseIndex + 2;
            triangles[triIndex++] = baseIndex + 1;
            
            // Triangle 2
            triangles[triIndex++] = baseIndex + 1;
            triangles[triIndex++] = baseIndex + 2;
            triangles[triIndex++] = baseIndex + 3;
        }
        
        // Top triangle
        int lastBaseIndex = (segments - 1) * 2;
        triangles[triIndex++] = lastBaseIndex;
        triangles[triIndex++] = numVerts - 1; // Top tip
        triangles[triIndex++] = lastBaseIndex + 1;

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.normals = normals;
        mesh.triangles = triangles;
        
        mesh.RecalculateBounds();
        
        return mesh;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        ReleaseResources();
    }

    private void OnDestroy()
    {
        ReleaseResources();
    }

    private void ReleaseResources()
    {
        sourceGrassBuffer?.Release();
        culledGrassBufferLOD0?.Release();
        culledGrassBufferLOD1?.Release();
        culledGrassBufferLOD2?.Release();
        argsBufferLOD0?.Release();
        argsBufferLOD1?.Release();
        argsBufferLOD2?.Release();
        sourceGrassBuffer = null;
        culledGrassBufferLOD0 = null;
        culledGrassBufferLOD1 = null;
        culledGrassBufferLOD2 = null;
        argsBufferLOD0 = null;
        argsBufferLOD1 = null;
        argsBufferLOD2 = null;
        ReleaseHiZ();
        DestroyOwnedMeshes();
    }

    private void DestroyOwnedMeshes()
    {
        if (ownsMeshes)
        {
            DestroyMesh(grassMeshLOD0);
            DestroyMesh(grassMeshLOD1);
            DestroyMesh(grassMeshLOD2);
        }

        grassMeshLOD0 = null;
        grassMeshLOD1 = null;
        grassMeshLOD2 = null;
        ownsMeshes = false;
    }

    private static void DestroyMesh(Mesh mesh)
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    [ContextMenu("Regenerate Grass")]
    private void RegenerateGrass()
    {
        Build();
    }

    // Gizmos for visualization in editor
    private void OnDrawGizmosSelected()
    {
        // Draw Bounds (Green)
        Gizmos.color = new Color(0, 1, 0, 0.5f);
        Gizmos.DrawWireCube(transform.position, new Vector3(terrainSize, maxGrassHeight, terrainSize));

        // Draw LOD Ranges around the camera (if available)
        Camera cam = mainCamera;
        if (cam == null) cam = Camera.main;

        if (cam != null)
        {
            // LOD0 Range (Yellow)
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(cam.transform.position, lod0Distance);

            // LOD1 Range (Cyan)
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(cam.transform.position, lod1Distance);
            
            // Max Draw Distance (Red)
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(cam.transform.position, maxDrawDistance);
        }
    }

    private void OnGUI()
    {
        if (!showDebugUI) return;

        GUILayout.BeginArea(new Rect(10, 10, 350, 600), GUI.skin.box);
        GUILayout.Label("Grass Renderer Debug", GUI.skin.button);
        GUILayout.Space(5);
        
        GUILayout.Label($"Total Grass: {bladeCount:N0}");
        GUILayout.Label($"Visible LOD0: {visibleCountLOD0:N0}");
        GUILayout.Label($"Visible LOD1: {visibleCountLOD1:N0}");
        GUILayout.Label($"Visible LOD2: {visibleCountLOD2:N0}");
        GUILayout.Label($"Total Visible: {visibleCountLOD0 + visibleCountLOD1 + visibleCountLOD2:N0}");
        
        GUILayout.Space(10);
        GUILayout.Label("Occlusion Culling");
        
        if (hizComputeShader == null)
        {
            GUI.color = Color.red;
            GUILayout.Label("ERROR: HiZ Compute Shader missing!");
            GUILayout.Label("Assign 'HiZGenerator' in Inspector.");
            GUI.color = Color.white;
        }
        
        bool newOcclusion = GUILayout.Toggle(useOcclusionCulling, "Use Occlusion Culling");
        if (newOcclusion != useOcclusionCulling)
        {
            useOcclusionCulling = newOcclusion;
        }

        if (useOcclusionCulling)
        {
            if (!hizReady)
            {
                GUI.color = Color.yellow;
                GUILayout.Label("Waiting for the camera depth texture.");
                GUI.color = Color.white;
            }

            if (hizTexture != null)
            {
                GUILayout.Label($"HiZ Texture: {hizTexture.width}x{hizTexture.height}");
                GUILayout.Label("HiZ Preview (Mips):");
                Rect rHiz = GUILayoutUtility.GetRect(300, 150);
                GUI.DrawTexture(rHiz, hizTexture, ScaleMode.ScaleToFit, false);
            }

            GUILayout.Label($"Bias: {occlusionBias}");
            float newBias = GUILayout.HorizontalSlider(occlusionBias, 0.0f, 1.0f);
            if (Mathf.Abs(newBias - occlusionBias) > 0.001f)
            {
                occlusionBias = newBias;
            }
        }

        GUILayout.EndArea();
    }
}
}
