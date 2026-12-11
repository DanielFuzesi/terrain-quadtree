using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static System.Runtime.InteropServices.Marshal;

namespace DanielFuzesi.Terrain.Quadtree
{
    [BurstCompile]
    public class LinearQuadTreeManager : MonoBehaviour
    {
        public static LinearQuadTreeManager Instance { get; private set; }

        [Header("Debug")]
        [SerializeField] private bool sendColliderData = true;
        [SerializeField] private bool printDebugInfo = true;
        [SerializeField] private bool printBufferUsage = false;

        [Header("Optimization Settings")]
        [SerializeField][Range(0.0f, 1.0f)] private float bufferSizingFactor = 0.6f; // Adjust based on your culling efficiency

        [Header("QuadTree Settings")]
        [SerializeField] private ComputeShader linearQuadTree;
        [SerializeField] private TerrainHeightSource heightSource;
        [SerializeField] private ComputeShader cullQuadTreeCompute;
        [SerializeField] private ComputeShader collisionCompute;
        [Space]
        [SerializeField] private Camera cam;
        [SerializeField] private Material instancedMaterial;
        [SerializeField] private int quadTreeSize = 1000;
        [SerializeField] private float maxTerrainHeight = 1000;
        [Range(1, 12)][SerializeField] private int k = 8;
        [Range(0, 16)][SerializeField] private int maxLevel = 8;
        [Range(0, 4)][SerializeField] private int recenterLOD = 1;
        [SerializeField] private HeightMapResolution chunkNxNSize = HeightMapResolution.Low;

        // public field variables
        public float MaxTerrainHeight => maxTerrainHeight;
        // Finest mesh spacing in world units. Computed from the serialized fields so it is valid in Edit mode.
        // Distance from the camera the terrain always reaches: half the quadtree, less the half recentre
        // cell the camera can drift from its centre. The material is fully haze before it, so the edge
        // and the nodes that appear after a recentre are never seen. Valid in Edit mode.
        public float CoveredDistance => quadTreeSize * 0.5f * (1f - 1f / (1 << Mathf.Clamp(recenterLOD, 0, maxLevel)));
        public float NormalSampleStep => quadTreeSize / (float)(1 << maxLevel) / ((int)chunkNxNSize / 2 * 2);
        public bool TerrainCollisionsEnabled => sendColliderData;
        // Counts RegenerateTerrain calls, so what stands on the terrain can tell the ground has moved.
        public int TerrainGeneration { get; private set; }
        public float2 QuadTreePositionUV { get; private set; }
        public int PlaneSize { get; private set; }
        public int QuadTreeSize { get; private set; }
        public int ChunkNxNSize { get; private set; }
        public int MaxSize { get; private set; }
        public int RowLengthTesselated { get; private set; }
        public int RowLength { get; private set; }
        public TerrainHeightSource HeightSource => heightSource;
        public TerrainLeafResources LeafResources => leafResources;

        // Compute buffers
        private ComputeBuffer BiomeWeightsBuffer;
        private ComputeBuffer ReadBuffer, WriteBuffer, WriteCulledBuffer;
        private ComputeBuffer CounterBuffer;
        private ComputeBuffer FreeIndexBuffer;
        private ComputeBuffer DispatchTreeBuffer, DispatchNoiseBuffer, ArgsBuffer;
        private ComputeBuffer FrustumPlanesBuffer;
        private readonly Vector4[] frustumPlanes = new Vector4[6]; // reused every frame so the culling update allocates nothing
        private TerrainLeafResources leafResources;

        // Texture2D arrays
        [SerializeField] private RenderTexture HeightNormalMapArray;
        // r = erosion ridge/gully mask, g = horizon tangent towards the sun (terrain shadows). Same layout
        // as HeightNormalMapArray. Half precision: 4 bytes per texel.
        private RenderTexture ErosionMaskArray;

        // Instanced mesh grid of NxN size
        private Mesh InstancedMesh;

        // Bounds settings
        private Bounds RenderBounds;

        private GpuTerrainColliderManager gpuColliders;
        private bool hasStarted;
        private bool initialized;
        private bool collisionsConfigured;
        private int finalizeKernel;
        private int treeFrame;
        private bool regeneratePending;

        private enum HeightMapResolution
        {
            Minimum = 2,
            Test = 4,
            Tiny = 8,
            VeryLow = 16,
            Low = 32,
            Medium = 64,
            High = 128,
            Ultra = 256,
            Extreme = 512,
            Insane = 1024
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                if (transform.parent == null) DontDestroyOnLoad(gameObject);
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            SetDimensions();
        }

        private void SetDimensions()
        {
            QuadTreePositionUV = new Vector2(transform.position.x, transform.position.z) / quadTreeSize;
            ChunkNxNSize = (int)chunkNxNSize / 2;
            PlaneSize = ChunkNxNSize * 2;
            QuadTreeSize = quadTreeSize;
            MaxSize = Mathf.CeilToInt(Mathf.Pow(4, maxLevel) * bufferSizingFactor);
            RowLengthTesselated = (ChunkNxNSize * 2) + 1;
            RowLength = ChunkNxNSize + 1;
        }

        // Start is called before the first frame update
        private void Start()
        {
            hasStarted = true;
            InitializeTerrain();
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
            if (hasStarted && Instance == this) InitializeTerrain();
        }

        private void InitializeTerrain()
        {
            if (initialized || Instance != this) return;
            cam = cam != null && cam.isActiveAndEnabled ? cam : Camera.main;
            if (heightSource == null) heightSource = GetComponent<TerrainHeightSource>();
            if (cam == null || linearQuadTree == null || heightSource == null || cullQuadTreeCompute == null || instancedMaterial == null)
            {
                Debug.LogError("Terrain requires an active camera, the quadtree compute shaders, a material and a TerrainHeightSource.", this);
                enabled = false;
                return;
            }
            if ((heightSource.Channels & TerrainLeafChannels.LayerWeights) != 0 && heightSource.LayerWeightCount < 1)
            {
                Debug.LogError("A height source that asks for layer weights needs a LayerWeightCount of at least 1.", this);
                enabled = false;
                return;
            }
            SetDimensions();

            InstancedMesh = new Mesh();
            Vector3 boundsSize = new(quadTreeSize, quadTreeSize, quadTreeSize);
            RenderBounds = new Bounds(Vector3.zero, boundsSize);

            GridMeshGenerator.GenerateChunkMeshInstance(ref InstancedMesh, ChunkNxNSize);
            InitializeBuffers();
            SetBufferData();
            finalizeKernel = linearQuadTree.FindKernel("finalize_nodes");
            if (!heightSource.Initialize(leafResources))
            {
                Debug.LogError("The terrain height source failed to initialise.", this);
                enabled = false;
                return;
            }
            SetPersistentBindings();
            treeFrame = 0;
            initialized = true;
            ConfigureCollisions();
            DebugInfo();
        }

        // Generates every node again on the next frame, for when the height source changed
        // during Play mode. A shader reimport drops the compute and material bindings, so they are set again,
        // and reconfiguring the colliders drops the ones cooked from the old heights.
        public void RegenerateTerrain()
        {
            if (!initialized) return;
            SetPersistentBindings();
            heightSource.Rebind(leafResources);
            regeneratePending = true;
            TerrainGeneration++;
            if (collisionsConfigured)
                gpuColliders.Configure(collisionCompute, RowLengthTesselated, MaxTerrainHeight, MaxSize, maxLevel + 1);
        }

        private void ConfigureCollisions()
        {
            if (!sendColliderData || collisionsConfigured) return;
            gpuColliders = GetComponent<GpuTerrainColliderManager>();
            if (gpuColliders == null) gpuColliders = gameObject.AddComponent<GpuTerrainColliderManager>();
            gpuColliders.enabled = true;
            gpuColliders.Configure(collisionCompute, RowLengthTesselated, MaxTerrainHeight, MaxSize, maxLevel + 1);
            collisionsConfigured = true;
        }

        private void Update()
        {
            if (!initialized) return;
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null) return;
            DispatchShader();
            if (printBufferUsage) MonitorBufferUsage();

            Graphics.DrawMeshInstancedIndirect(
                InstancedMesh,
                0,
                instancedMaterial,
                RenderBounds,
                ArgsBuffer,
                0,
                null,
                ShadowCastingMode.On,
                true
            );
        }

        private void DispatchShader()
        {
            var camObjPos = cam.transform.position;
            var camUVPos = new Vector2(camObjPos.x, camObjPos.z) / quadTreeSize;

            // Get closest quadtree position to player for endlessness
            var quadTreePosition = QuadTreeUtilities.GetClosestQuadTreePosition(cam, recenterLOD, maxLevel, quadTreeSize, RenderBounds, out Vector3 center, out Vector3 position);
            QuadTreePositionUV = quadTreePosition / quadTreeSize;

            // Set new bounds and transform position
            RenderBounds = new Bounds(center, RenderBounds.size);
            transform.position = position;

            // Build a transform to map the VP matrix to leaf node coords
            Matrix4x4 T = Matrix4x4.Translate(transform.position);
            Matrix4x4 S = Matrix4x4.Scale(new Vector3(quadTreeSize, 1, quadTreeSize));

            // Find camera matrix
            Matrix4x4 P = GL.GetGPUProjectionMatrix(cam.projectionMatrix, false);
            Matrix4x4 V = cam.worldToCameraMatrix;

            Matrix4x4 VP_UV = P * V * T * S;

            // Get frustum planes data and send to shader
            QuadtreeMath.GetFrustumPlanes(VP_UV, frustumPlanes);
            FrustumPlanesBuffer.SetData(frustumPlanes);

            // Linear quadtree dispatch parameters
            linearQuadTree.SetBuffer(0, "read_list", ReadBuffer);
            linearQuadTree.SetBuffer(0, "write_list", WriteBuffer);
            linearQuadTree.SetBuffer(2, "write_list", WriteBuffer);
            linearQuadTree.SetVector("quadtree_position", (Vector2)QuadTreePositionUV);
            linearQuadTree.SetVector("cam_pos_uv", camUVPos);

            // Culling compute shader parameters
            cullQuadTreeCompute.SetBuffer(0, "write_list", WriteBuffer);
            cullQuadTreeCompute.SetBuffer(0, "_FrustumPlanes", FrustumPlanesBuffer);
            cullQuadTreeCompute.SetMatrix("MATRIX_VP", VP_UV);

            // Update the quadtree and append all indices to the free index buffer
            linearQuadTree.DispatchIndirect(0, DispatchTreeBuffer);

            // Update the dispatch args and counters
            linearQuadTree.Dispatch(1, 1, 1, 1);

            // Consume all indices from the free index buffer
            linearQuadTree.DispatchIndirect(2, DispatchTreeBuffer);

            // Generate the height, normal and source channels of all new leaves in one pass
            heightSource.Generate(new TerrainLeafFrame(WriteBuffer, DispatchNoiseBuffer, (Vector2)QuadTreePositionUV, regeneratePending));
            linearQuadTree.SetBuffer(finalizeKernel, "write_list", WriteBuffer);
            linearQuadTree.Dispatch(finalizeKernel, Mathf.CeilToInt(MaxSize / 64f), 1, 1);
            treeFrame++;
            // The frame carried the regenerate flag; the cache skip is back from the next frame.
            regeneratePending = false;

            // Cull the quadtree nodes based on the camera frustum
            cullQuadTreeCompute.DispatchIndirect(0, DispatchTreeBuffer);

            // Update the dispatch args and counters for culled nodes
            cullQuadTreeCompute.Dispatch(1, 1, 1, 1);

            // Snapshot unculled leaves and heights from this same generation before slot reuse.
            if (sendColliderData)
            {
                ConfigureCollisions();
                gpuColliders.CaptureIfDue(WriteBuffer, CounterBuffer, HeightNormalMapArray,
                    (Vector2)QuadTreePositionUV, QuadTreeSize, treeFrame);
            }
            else if (collisionsConfigured)
            {
                gpuColliders.ShutdownFromTerrain();
                collisionsConfigured = false;
            }

            (ReadBuffer, WriteBuffer) = (WriteBuffer, ReadBuffer);

            instancedMaterial.SetVector("cam_pos_uv", camUVPos);
            instancedMaterial.SetVector("quadtree_position", (Vector2)QuadTreePositionUV);
        }

        // Method to initialze all compute buffers
        private void InitializeBuffers()
        {
            // Quadtree key buffers
            ReadBuffer = new ComputeBuffer(MaxSize, SizeOf(typeof(MortonKeyDecoder.QuadTreeKey)), ComputeBufferType.Structured);
            WriteBuffer = new ComputeBuffer(MaxSize, SizeOf(typeof(MortonKeyDecoder.QuadTreeKey)), ComputeBufferType.Structured);
            WriteCulledBuffer = new ComputeBuffer(MaxSize, SizeOf(typeof(MortonKeyDecoder.QuadTreeKey)), ComputeBufferType.Structured);

            // Layer weights buffer, only when the height source asks for it
            int layerWeightCount = (heightSource.Channels & TerrainLeafChannels.LayerWeights) != 0 ? heightSource.LayerWeightCount : 0;
            BiomeWeightsBuffer = layerWeightCount > 0 ? TerrainLeafLayout.CreateLayerWeights(RowLengthTesselated, layerWeightCount, MaxSize) : null;

            Debug.Log($"Buffer size: {RowLengthTesselated * RowLengthTesselated * layerWeightCount * MaxSize}");
            Debug.Log($"RowLengthTesselated: {RowLengthTesselated}, PlaneSize: {PlaneSize}");

            // Texture2D array for height and normal maps
            HeightNormalMapArray = TerrainLeafLayout.CreateHeightNormal(RowLengthTesselated, MaxSize);

            // Surface mask array, only when the height source asks for it
            ErosionMaskArray = (heightSource.Channels & TerrainLeafChannels.SurfaceMask) != 0
                ? TerrainLeafLayout.CreateSurfaceMask(RowLengthTesselated, MaxSize)
                : null;

            // Counter buffer
            CounterBuffer = new ComputeBuffer(3, sizeof(uint));

            // Index management buffer
            FreeIndexBuffer = new ComputeBuffer(MaxSize, sizeof(uint), ComputeBufferType.Append);

            // Dispatch args buffers
            DispatchTreeBuffer = new ComputeBuffer(3, sizeof(uint), ComputeBufferType.IndirectArguments);
            DispatchNoiseBuffer = new ComputeBuffer(3, sizeof(uint), ComputeBufferType.IndirectArguments);
            ArgsBuffer = new ComputeBuffer(1, sizeof(uint) * 5, ComputeBufferType.IndirectArguments);

            // Frustum plane buffer
            FrustumPlanesBuffer = new ComputeBuffer(6, sizeof(float) * 4);

            leafResources = new TerrainLeafResources(MaxSize, RowLengthTesselated, PlaneSize, QuadTreeSize, maxLevel,
                MaxTerrainHeight, NormalSampleStep, heightSource.Channels, layerWeightCount,
                CounterBuffer, HeightNormalMapArray, ErosionMaskArray, BiomeWeightsBuffer);
        }

        private void SetBufferData()
        {
            // Initialize the quadtree key with default values
            MortonKeyDecoder.QuadTreeKey key = new()
            {
                morton = (uint)Convert.ToInt32("0000", 2),
                level = (uint)Convert.ToInt32("0000", 2),
                gen = 0,
                index = MaxSize - 1
            };

            Debug.Log("Init path: " + Convert.ToString(key.morton, 2) + " Level: " + Convert.ToString(key.morton, 2));
            Debug.Log("Max buffer Size: " + MaxSize);

            // Initialize args buffer array values
            var args = new uint[5];
            args[0] = InstancedMesh.GetIndexCount(0);
            args[1] = 0;
            args[2] = InstancedMesh.GetIndexStart(0);
            args[3] = InstancedMesh.GetBaseVertex(0);
            args[4] = 0;

            Debug.Log("Counter value: " + (MaxSize - 1));
            Debug.Log("Root node index value: " + key.index);

            // Initialize free index buffer values
            var initFL = new uint[MaxSize - 1];
            for (int i = 0; i < MaxSize - 1; i++)
            {
                initFL[i] = (uint)i; // Initialize free index buffer with indices
            }

            uint noiseThreadGroups = (uint)Mathf.CeilToInt(RowLengthTesselated / 8.0f);

            // Set buffer data
            ReadBuffer.SetData(new MortonKeyDecoder.QuadTreeKey[] { key });
            CounterBuffer.SetData(new uint[] { 0, 1, 0 });
            FreeIndexBuffer.SetData(initFL);
            FreeIndexBuffer.SetCounterValue((uint)MaxSize - 1);
            DispatchTreeBuffer.SetData(new uint[] { 1, 1, 1 });
            DispatchNoiseBuffer.SetData(new uint[] { noiseThreadGroups, noiseThreadGroups, 1 }); // Z depth will be updated before dispatch
            ArgsBuffer.SetData(args);
        }

        // Method to set all persistent bindings that won't change during the game
        private void SetPersistentBindings()
        {
            var hFOV = Camera.VerticalToHorizontalFieldOfView(cam.fieldOfView, cam.aspect) * Mathf.Deg2Rad;
            hFOV = Mathf.Tan(hFOV / 2);

            // Set linear quad tree compute shader parameters
            linearQuadTree.SetBuffer(0, "write_culled_list", WriteCulledBuffer);
            linearQuadTree.SetBuffer(0, "node_count", CounterBuffer);
            linearQuadTree.SetBuffer(0, "free_indices", FreeIndexBuffer);

            linearQuadTree.SetBuffer(1, "node_count", CounterBuffer);
            linearQuadTree.SetBuffer(1, "dispatch_tree_command", DispatchTreeBuffer);
            linearQuadTree.SetBuffer(1, "dispatch_noise_command", DispatchNoiseBuffer);

            linearQuadTree.SetBuffer(2, "node_count", CounterBuffer);
            linearQuadTree.SetBuffer(2, "free_indices_cons", FreeIndexBuffer);

            linearQuadTree.SetFloat("rTan_hFOV", hFOV);
            linearQuadTree.SetInt("quadtree_size", quadTreeSize);
            linearQuadTree.SetInt("k", k);
            linearQuadTree.SetInt("max_level", maxLevel);
            linearQuadTree.SetInt("buffer_max_size", MaxSize);
            linearQuadTree.SetBuffer(finalizeKernel, "node_count", CounterBuffer);

            // Set culling compute shader parameters
            cullQuadTreeCompute.SetBuffer(0, "write_culled_list", WriteCulledBuffer);
            cullQuadTreeCompute.SetBuffer(0, "node_count", CounterBuffer);
            cullQuadTreeCompute.SetBuffer(1, "node_count", CounterBuffer);
            cullQuadTreeCompute.SetBuffer(1, "args_buffer", ArgsBuffer);
            cullQuadTreeCompute.SetFloat("maxTerrainHeight", MaxTerrainHeight + 10.0f); // Add a small buffer to avoid clipping

            // Set instanced material parameters
            instancedMaterial.SetBuffer("culled_keys", WriteCulledBuffer);
            if (BiomeWeightsBuffer != null) instancedMaterial.SetBuffer("biome_weights", BiomeWeightsBuffer);

            instancedMaterial.SetTexture("_TexArray", HeightNormalMapArray);
            if (ErosionMaskArray != null) instancedMaterial.SetTexture("_ErosionMaskArray", ErosionMaskArray);
            instancedMaterial.SetFloat("maxTerrainHeight", MaxTerrainHeight);
            instancedMaterial.SetFloat("rTan_hFOV", hFOV);
            instancedMaterial.SetInt("quadtree_size", quadTreeSize);
            instancedMaterial.SetFloat("terrain_covered_distance", CoveredDistance);
            instancedMaterial.SetInt("plane_size", PlaneSize);
            instancedMaterial.SetInt("rowLength", RowLengthTesselated);
            instancedMaterial.SetInt("k", k);
            heightSource.BindMaterial(instancedMaterial);
        }

        /// <summary>
        /// Draws this frame's leaves once more with another material, for debug views such as TerrainWireframe. The
        /// material's shader must build on TerrainLeafStages.hlsl. The leaf bindings and this frame's uniforms are
        /// copied from the terrain material, so the second draw has the same triangles. Call it after this
        /// manager's Update (from LateUpdate). Does nothing before the terrain is initialised or while it has no camera (the
        /// terrain skips those frames too).
        /// </summary>
        public void DrawLeaves(Material material)
        {
            if (!initialized || material == null || cam == null) return;
            TerrainLeafDraw.CopyBindings(instancedMaterial, material, WriteCulledBuffer, HeightNormalMapArray);
            Graphics.DrawMeshInstancedIndirect(InstancedMesh, 0, material, RenderBounds, ArgsBuffer, 0, null,
                ShadowCastingMode.Off, false);
        }

        private void DebugInfo()
        {
            if (!printDebugInfo) return;
            Debug.Log($"Buffer size optimization: Theoretical max: {Mathf.Pow(4, maxLevel)}, " +
                $"Allocated: {MaxSize}, Reduction: {(1.0f - MaxSize / Mathf.Pow(4, maxLevel)) * 100:F1}%");

            Debug.Log("");
            Debug.Log("QuadTree Size: " + QuadTreeSize);
            Debug.Log("Chunk NxN Size: " + ChunkNxNSize);
            Debug.Log("Plane Size: " + PlaneSize);
            Debug.Log("Max Size: " + MaxSize);
            Debug.Log("Row Length Tesselated: " + RowLengthTesselated);
            Debug.Log("Row Length: " + RowLength);
        }

        private void MonitorBufferUsage()
        {
            if (Time.frameCount % 60 == 0) // Check every 60 frames
            {
                AsyncGPUReadback.Request(CounterBuffer, request =>
                {
                    if (!request.hasError)
                    {
                        uint currentNodes = request.GetData<uint>()[1];
                        Debug.Log($"Current active nodes: {currentNodes}");
                        float usage = (float)currentNodes / MaxSize;

                        if (usage > 0.85f)
                        {
                            Debug.LogWarning($"Buffer usage high: {usage:P} - consider increasing bufferSizingFactor");
                        }
                        else if (usage < 0.5f)
                        {
                            Debug.Log($"Buffer usage low: {usage:P} - could reduce bufferSizingFactor");
                        }
                        else
                        {
                            Debug.Log($"Buffer usage optimal: {usage:P}");
                        }
                    }
                });
            }
        }

        private void OnDisable()
        {
            if (heightSource != null) heightSource.Release();
            gpuColliders?.ShutdownFromTerrain();
            collisionsConfigured = false;
            initialized = false;
            ReadBuffer?.Release();
            WriteBuffer?.Release();
            CounterBuffer?.Release();
            FreeIndexBuffer?.Release();
            DispatchTreeBuffer?.Release();
            DispatchNoiseBuffer?.Release();
            ArgsBuffer?.Release();
            WriteCulledBuffer?.Release();
            FrustumPlanesBuffer?.Release();
            if (HeightNormalMapArray != null)
            {
                HeightNormalMapArray.Release();
                Destroy(HeightNormalMapArray);
            }
            if (ErosionMaskArray != null)
            {
                ErosionMaskArray.Release();
                Destroy(ErosionMaskArray);
            }
            if (InstancedMesh != null) Destroy(InstancedMesh);
            InstancedMesh = null;
            BiomeWeightsBuffer?.Release();

            ReadBuffer = null;
            WriteBuffer = null;
            WriteCulledBuffer = null;
            CounterBuffer = null;
            FreeIndexBuffer = null;
            DispatchTreeBuffer = null;
            DispatchNoiseBuffer = null;
            ArgsBuffer = null;
            FrustumPlanesBuffer = null;
            HeightNormalMapArray = null;
            ErosionMaskArray = null;
            BiomeWeightsBuffer = null;
            leafResources = null;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
