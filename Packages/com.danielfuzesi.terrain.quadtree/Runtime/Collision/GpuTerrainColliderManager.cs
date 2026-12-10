using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace DanielFuzesi.Terrain.Quadtree
{
    /// <summary>
    /// Builds a bounded set of MeshColliders from immutable GPU snapshots of terrain heights.
    /// Terrain heights remain GPU-only.
    /// </summary>
    public sealed class GpuTerrainColliderManager : MonoBehaviour
    {
        public static GpuTerrainColliderManager Instance { get; private set; }

        [Header("Collision snapshot")]
        [SerializeField, Min(1)] private int snapshotCapacity = 128;
        [SerializeField, Min(0f)] private float selectionRadius = 12f;
        [SerializeField, Min(0.1f)] private float updateInterval = 0.1f;
        [SerializeField, Min(1)] private int snapshotMemoryBudgetMb = 16;
        [SerializeField, Min(1)] private int colliderMemoryBudgetMb = 256;
        [SerializeField, Min(1)] private int maxCachedTiles = 128;
        [SerializeField, Min(1)] private int maxColliderCooksPerFrame = 2;

        public Transform Target { get; set; }
        public int EffectiveSnapshotCapacity { get; private set; }
        public int CachedTileCount => tileCache.Count;
        public int ActiveTileCount => activeTiles.Count;
        public int CacheHits { get; private set; }
        public long SnapshotMetadataBytes { get; private set; }
        public long HeightReadbackBytes { get; private set; }
        public int ColliderCooks { get; private set; }
        public int SnapshotOverflows { get; private set; }
        public int ReadbackErrors { get; private set; }
        public bool IsReadbackPending => snapshotInFlight;

        private static readonly ProfilerMarker SnapshotDispatchMarker = new("Terrain.Collision.SnapshotDispatch");
        private static readonly ProfilerMarker SnapshotReadbackMarker = new("Terrain.Collision.SnapshotReadback");
        private static readonly ProfilerMarker ColliderCookMarker = new("Terrain.Collision.CookMeshCollider");

        private static readonly int MetadataBufferId = Shader.PropertyToID("_CollisionSnapshotMetadata");
        private static readonly int HeightsBufferId = Shader.PropertyToID("_CollisionSnapshotHeights");
        private static readonly int TargetId = Shader.PropertyToID("_CollisionTargetXZ");
        private static readonly int RadiusId = Shader.PropertyToID("_CollisionSelectionRadius");
        private static readonly int CapacityId = Shader.PropertyToID("_CollisionCapacity");
        private static readonly int RowLengthId = Shader.PropertyToID("_CollisionRowLength");
        private static readonly int VertexCountId = Shader.PropertyToID("_CollisionVertexCount");
        private static readonly int QuadtreePositionId = Shader.PropertyToID("quadtree_position");

        private readonly Dictionary<TileIdentity, TileRecord> tileCache = new();
        private readonly List<TileRecord> allRecords = new();
        private readonly List<TileRecord> activeTiles = new();
        private GameObject worldRoot;
        private ComputeBuffer snapshotMetadata;
        private ComputeBuffer snapshotHeights;
        private ComputeShader collisionCompute;
        private int resetKernel;
        private int selectKernel;
        private int copyKernel;
        private int rowLength;
        private int vertexCount;
        private int maxTreeNodes;
        private int treeWarmupFrames;
        private float maxTerrainHeight;
        private double nextSnapshotTime;
        private Vector3[] workingVertices;
        private int[] workingTriangles;
        private bool configured;
        private bool runtimeActive;
        private bool snapshotInFlight;
        private bool resourcesRetireRequested;
        private int outstandingRequests;
        private int resourceGeneration;
        private SnapshotBatch processingBatch;
        private int effectiveRecordLimit;
        private bool warnedMissingLayer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void OnEnable()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            runtimeActive = true;
            resourceGeneration++;
            nextSnapshotTime = 0;
            if (configured && outstandingRequests == 0) AllocateSnapshotBuffers();
        }

        private void Update()
        {
            if (!runtimeActive) return;
            CookReadyTiles();
            TryCommitBatch();
        }

        /// <summary>Called by LinearQuadTreeManager when its GPU resources are initialized.</summary>
        public void Configure(ComputeShader compute, int sourceRowLength, float sourceMaxHeight,
            int sourceMaxNodes, int warmupFrames)
        {
            RetireRuntime();
            runtimeActive = isActiveAndEnabled;
            if (runtimeActive) Instance = this;
            resourceGeneration++;
            configured = false;
            processingBatch = null;

            if (!SystemInfo.supportsComputeShaders || !SystemInfo.supportsAsyncGPUReadback)
            {
                Debug.LogError("GPU terrain colliders require compute shaders and asynchronous GPU readback support.", this);
                return;
            }

            if (sourceRowLength < 2 || sourceMaxNodes < 1 || !float.IsFinite(sourceMaxHeight) || sourceMaxHeight <= 0)
            {
                Debug.LogError("GPU terrain collision dimensions and height must be finite and positive.", this);
                return;
            }
            collisionCompute = compute;
            rowLength = sourceRowLength;
            vertexCount = checked(rowLength * rowLength);
            maxTreeNodes = sourceMaxNodes;
            maxTerrainHeight = sourceMaxHeight;
            treeWarmupFrames = warmupFrames;
            if (collisionCompute == null)
            {
                Debug.LogError("GPU terrain collisions need the TerrainCollision compute shader.", this);
                return;
            }

            resetKernel = collisionCompute.FindKernel("collision_reset");
            selectKernel = collisionCompute.FindKernel("select_collision_tiles");
            copyKernel = collisionCompute.FindKernel("copy_collision_tiles");
            configured = true;
            resourcesRetireRequested = outstandingRequests > 0;
            EnsureWorldRoot();
            if (outstandingRequests == 0)
            {
                ReleaseSnapshotBuffers();
                AllocateSnapshotBuffers();
            }
        }

        /// <summary>
        /// Select and snapshot nearby uncullled leaves. Call before the quadtree buffers
        /// are swapped so metadata and source heights describe the same GPU frame.
        /// </summary>
        public void CaptureIfDue(ComputeBuffer activeNodes, ComputeBuffer nodeCounters,
            RenderTexture heightTexture, Vector2 quadtreePositionUv, int quadtreeSize,
            int currentTreeFrame)
        {
            if (!runtimeActive || !configured || collisionCompute == null || snapshotMetadata == null ||
                snapshotInFlight || processingBatch != null || outstandingRequests != 0 ||
                currentTreeFrame < treeWarmupFrames || Time.unscaledTimeAsDouble < nextSnapshotTime)
                return;

            Transform target = ResolveTarget();
            if (target == null || activeNodes == null || nodeCounters == null || heightTexture == null)
                return;

            nextSnapshotTime = Time.unscaledTimeAsDouble + updateInterval;
            collisionCompute.SetInt("quadtree_size", quadtreeSize);
            collisionCompute.SetInt("plane_size", rowLength - 1);
            collisionCompute.SetInt(RowLengthId, rowLength);
            collisionCompute.SetInt(VertexCountId, vertexCount);
            collisionCompute.SetInt(CapacityId, EffectiveSnapshotCapacity);
            collisionCompute.SetFloat(RadiusId, selectionRadius);
            collisionCompute.SetVector(TargetId, new Vector4(target.position.x, target.position.z, 0f, 0f));
            collisionCompute.SetVector(QuadtreePositionId, new Vector4(
                quadtreePositionUv.x, quadtreePositionUv.y, 0f, 0f));

            using (SnapshotDispatchMarker.Auto())
            {
                collisionCompute.SetBuffer(resetKernel, MetadataBufferId, snapshotMetadata);
                collisionCompute.Dispatch(resetKernel, 1, 1, 1);

                collisionCompute.SetBuffer(selectKernel, "write_list", activeNodes);
                collisionCompute.SetBuffer(selectKernel, "node_count", nodeCounters);
                collisionCompute.SetBuffer(selectKernel, MetadataBufferId, snapshotMetadata);
                collisionCompute.Dispatch(selectKernel, Mathf.CeilToInt(maxTreeNodes / 64f), 1, 1);

                collisionCompute.SetBuffer(copyKernel, MetadataBufferId, snapshotMetadata);
                collisionCompute.SetBuffer(copyKernel, HeightsBufferId, snapshotHeights);
                collisionCompute.SetTexture(copyKernel, "_TexArray", heightTexture);
                collisionCompute.Dispatch(copyKernel, Mathf.CeilToInt(vertexCount / 256f), EffectiveSnapshotCapacity, 1);
            }

            snapshotInFlight = true;
            int generation = resourceGeneration;
            outstandingRequests++;
            AsyncGPUReadback.Request(snapshotMetadata, request => OnMetadataReadback(request, generation));
        }

        /// <summary>True only when active cooked colliders cover the full XZ margin.</summary>
        public bool IsReadyAt(Vector3 position, float margin)
        {
            if (!runtimeActive || worldRoot == null || !worldRoot.activeInHierarchy || activeTiles.Count == 0)
                return false;
            margin = Mathf.Max(0f, margin);
            double minX = position.x - margin;
            double maxX = position.x + margin;
            double minZ = position.z - margin;
            double maxZ = position.z + margin;
            double requiredArea = (maxX - minX) * (maxZ - minZ);

            if (requiredArea <= 0.000001d)
            {
                foreach (TileRecord tile in activeTiles)
                    if (tile.Ready && Contains(tile.Identity, position.x, position.z)) return true;
                return false;
            }

            double coveredArea = 0d;
            foreach (TileRecord tile in activeTiles)
            {
                if (!tile.Ready) continue;
                double tileMinX = tile.Identity.OriginX;
                double tileMaxX = tileMinX + tile.Identity.Size;
                double tileMinZ = tile.Identity.OriginZ;
                double tileMaxZ = tileMinZ + tile.Identity.Size;
                double overlapX = Math.Max(0d, Math.Min(maxX, tileMaxX) - Math.Max(minX, tileMinX));
                double overlapZ = Math.Max(0d, Math.Min(maxZ, tileMaxZ) - Math.Max(minZ, tileMinZ));
                coveredArea += overlapX * overlapZ;
            }

            return coveredArea >= requiredArea * 0.9999d;
        }

        private Transform ResolveTarget()
        {
            if (Target != null && Target.gameObject.activeInHierarchy) return Target;
            TerrainCollisionTarget marker = FindFirstObjectByType<TerrainCollisionTarget>();
            if (marker != null && marker.gameObject.activeInHierarchy) return Target = marker.transform;
            Camera mainCamera = Camera.main;
            return mainCamera != null ? mainCamera.transform : null;
        }

        private void OnMetadataReadback(AsyncGPUReadbackRequest request, int generation)
        {
            using (SnapshotReadbackMarker.Auto())
            {
                if (generation != resourceGeneration || !runtimeActive)
                {
                    snapshotInFlight = false;
                    FinishRequest();
                    return;
                }

                if (request.hasError)
                {
                    ReadbackErrors++;
                    Debug.LogWarning("GPU terrain collision metadata readback failed; retaining existing collider coverage.", this);
                    snapshotInFlight = false;
                    FinishRequest();
                    return;
                }

                NativeArray<uint> data = request.GetData<uint>();
                SnapshotMetadataBytes += (long)data.Length * sizeof(uint);
                uint selectedCount = data.Length >= 2 ? data[0] : 0;
                bool overflow = data.Length < 2 || data[1] != 0 || selectedCount > EffectiveSnapshotCapacity;
                if (overflow)
                {
                    SnapshotOverflows++;
                    Debug.LogWarning($"GPU terrain collision snapshot exceeded its bounded capacity ({EffectiveSnapshotCapacity}); retaining existing collider coverage.", this);
                    snapshotInFlight = false;
                    FinishRequest();
                    return;
                }

                if (selectedCount == 0)
                {
                    snapshotInFlight = false;
                    FinishRequest();
                    return;
                }

                SnapshotBatch batch = new()
                {
                    Tiles = new TileTarget[selectedCount],
                    ReadbacksComplete = false
                };

                for (int i = 0; i < selectedCount; i++)
                {
                    int offset = 2 + i * 6;
                    TileIdentity identity = new(
                        ReadFloat(data[offset + 3]),
                        ReadFloat(data[offset + 4]),
                        ReadFloat(data[offset + 5]),
                        unchecked((int)data[offset + 1]));
                    TileTarget tile = new()
                    {
                        Identity = identity,
                        Morton = data[offset],
                        SourceIndex = unchecked((int)data[offset + 2]),
                        SnapshotIndex = i
                    };

                    if (tileCache.TryGetValue(identity, out TileRecord cached) && cached.Ready)
                    {
                        tile.Record = cached;
                        // Pin all hits before reserving misses so an inactive cached tile
                        // selected later in this snapshot cannot be evicted mid-batch.
                        cached.Reserved = true;
                        CacheHits++;
                        cached.LastUse = Time.frameCount;
                    }
                    tile.NeedsHeights = tile.Record == null;
                    batch.Tiles[i] = tile;
                }

                for (int i = 0; i < batch.Tiles.Length; i++)
                {
                    TileTarget tile = batch.Tiles[i];
                    if (tile.NeedsHeights)
                    {
                        tile.Record = ReserveRecord(tile.Identity);
                        if (tile.Record == null)
                        {
                            AbortUncookedTargets(batch);
                            Debug.LogWarning("GPU terrain collider cache is full; retaining existing collider coverage.", this);
                            snapshotInFlight = false;
                            FinishRequest();
                            return;
                        }
                        batch.Tiles[i] = tile;
                    }
                }

                processingBatch = batch;
                List<(int Start, int Count)> ranges = BuildMissingRanges(batch);
                batch.PendingRanges = ranges.Count;
                if (ranges.Count == 0)
                {
                    batch.ReadbacksComplete = true;
                    snapshotInFlight = false;
                    FinishRequest();
                    return;
                }

                int requestGeneration = resourceGeneration;
                foreach ((int start, int count) in ranges)
                {
                    int byteOffset = checked(start * vertexCount * sizeof(float));
                    int byteSize = checked(count * vertexCount * sizeof(float));
                    outstandingRequests++;
                    AsyncGPUReadback.Request(snapshotHeights, byteSize, byteOffset,
                        heightRequest => OnHeightReadback(heightRequest, batch, start, count, requestGeneration));
                }
                FinishRequest();
            }
        }

        private void OnHeightReadback(AsyncGPUReadbackRequest request, SnapshotBatch batch,
            int startTile, int count, int generation)
        {
            if (generation == resourceGeneration && runtimeActive && processingBatch == batch)
            {
                if (request.hasError)
                {
                    ReadbackErrors++;
                    batch.Failed = true;
                }
                else
                {
                    NativeArray<float> data = request.GetData<float>();
                    HeightReadbackBytes += (long)data.Length * sizeof(float);
                    for (int offset = 0; offset < count; offset++)
                    {
                        TileTarget tile = batch.Tiles[startTile + offset];
                        float[] heights = new float[vertexCount];
                        int sourceOffset = offset * vertexCount;
                        for (int sample = 0; sample < vertexCount; sample++)
                            heights[sample] = data[sourceOffset + sample];
                        tile.Heights = heights;
                        tile.HasHeights = true;
                        batch.Tiles[startTile + offset] = tile;
                    }
                }

                batch.PendingRanges--;
                if (batch.PendingRanges == 0)
                {
                    batch.ReadbacksComplete = true;
                    snapshotInFlight = false;
                    if (batch.Failed)
                    {
                        AbortUncookedTargets(batch);
                        processingBatch = null;
                    }
                }
            }
            FinishRequest();
        }

        private List<(int Start, int Count)> BuildMissingRanges(SnapshotBatch batch)
        {
            List<(int Start, int Count)> ranges = new();
            int start = -1;
            for (int i = 0; i < batch.Tiles.Length; i++)
            {
                if (batch.Tiles[i].NeedsHeights)
                {
                    if (start < 0) start = i;
                }
                else if (start >= 0)
                {
                    ranges.Add((start, i - start));
                    start = -1;
                }
            }
            if (start >= 0) ranges.Add((start, batch.Tiles.Length - start));
            return ranges;
        }

        private void CookReadyTiles()
        {
            SnapshotBatch batch = processingBatch;
            if (batch == null || batch.Failed) return;
            int cookedThisFrame = 0;

            while (batch.NextTileToCook < batch.Tiles.Length && cookedThisFrame < maxColliderCooksPerFrame)
            {
                int tileIndex = batch.NextTileToCook;
                TileTarget tile = batch.Tiles[tileIndex];
                if (tile.NeedsHeights && !tile.HasHeights) break;
                if (tile.NeedsHeights)
                {
                    using (ColliderCookMarker.Auto()) CookTile(tile.Record, tile.Identity, tile.Heights);
                    tile.Heights = null;
                    batch.Tiles[tileIndex] = tile;
                    ColliderCooks++;
                    cookedThisFrame++;
                }
                batch.NextTileToCook++;
            }
        }

        private void TryCommitBatch()
        {
            SnapshotBatch batch = processingBatch;
            if (batch == null || batch.Failed || !batch.ReadbacksComplete ||
                batch.NextTileToCook < batch.Tiles.Length) return;

            List<TileRecord> replacement = new(batch.Tiles.Length);
            foreach (TileTarget target in batch.Tiles)
            {
                if (target.Record == null || !target.Record.Ready) return;
                replacement.Add(target.Record);
            }

            bool unchanged = worldRoot != null && worldRoot.activeInHierarchy && replacement.Count == activeTiles.Count;
            foreach (TileRecord tile in replacement)
            {
                tile.Reserved = false;
                if (!tile.Active) unchanged = false;
            }
            if (unchanged)
            {
                processingBatch = null;
                return;
            }

            EnsureWorldRoot();
            worldRoot.SetActive(true);
            foreach (TileRecord tile in replacement)
            {
                tile.Object.transform.SetPositionAndRotation(
                    new Vector3(tile.Identity.OriginX, 0f, tile.Identity.OriginZ), Quaternion.identity);
                tile.Object.SetActive(true);
                tile.Active = true;
                tile.LastUse = Time.frameCount;
            }
            foreach (TileRecord tile in activeTiles)
            {
                if (replacement.Contains(tile)) continue;
                tile.Object.SetActive(false);
                tile.Active = false;
            }

            activeTiles.Clear();
            activeTiles.AddRange(replacement);
            Physics.SyncTransforms();
            processingBatch = null;
        }

        private TileRecord ReserveRecord(TileIdentity identity)
        {
            TileRecord record = null;
            foreach (TileRecord candidate in allRecords)
            {
                if (candidate.Active || candidate.Reserved) continue;
                if (candidate.Ready && allRecords.Count < effectiveRecordLimit) continue;
                if (record == null || candidate.LastUse < record.LastUse) record = candidate;
            }

            if (record == null)
            {
                if (allRecords.Count >= effectiveRecordLimit) return null;
                record = CreateRecord();
                allRecords.Add(record);
            }
            else if (record.Ready)
            {
                tileCache.Remove(record.Identity);
                record.MeshCollider.sharedMesh = null;
                record.Ready = false;
            }

            record.Identity = identity;
            record.Reserved = true;
            tileCache[identity] = record;
            return record;
        }

        private TileRecord CreateRecord()
        {
            EnsureWorldRoot();
            int terrainLayer = LayerMask.NameToLayer("Terrain");
            if (terrainLayer < 0 && !warnedMissingLayer)
            {
                warnedMissingLayer = true;
                Debug.LogWarning("A Unity layer named 'Terrain' is missing; GPU terrain colliders will use the Default layer.", this);
            }

            GameObject colliderObject = new("GPU Terrain Collider")
            {
                layer = terrainLayer >= 0 ? terrainLayer : 0
            };
            colliderObject.transform.SetParent(worldRoot.transform, false);
            colliderObject.SetActive(false);
            MeshCollider meshCollider = colliderObject.AddComponent<MeshCollider>();
            meshCollider.convex = false;
            meshCollider.cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation |
                                          MeshColliderCookingOptions.EnableMeshCleaning;
            Mesh mesh = new() { name = "GPU Terrain Collision Mesh" };
            if (vertexCount > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            return new TileRecord { Object = colliderObject, MeshCollider = meshCollider, Mesh = mesh };
        }

        private void CookTile(TileRecord record, TileIdentity identity, float[] normalizedHeights)
        {
            int vertex = 0;
            float step = identity.Size / (rowLength - 1);
            for (int z = 0; z < rowLength; z++)
            {
                for (int x = 0; x < rowLength; x++)
                {
                    workingVertices[vertex] = new Vector3(x * step,
                        normalizedHeights[vertex] * maxTerrainHeight, z * step);
                    vertex++;
                }
            }

            bool needsTopology = record.Mesh.vertexCount != vertexCount;
            record.Mesh.SetVertices(workingVertices);
            if (needsTopology) record.Mesh.SetTriangles(workingTriangles, 0, false);
            record.Mesh.RecalculateBounds();
            record.Object.transform.SetPositionAndRotation(
                new Vector3(identity.OriginX, 0f, identity.OriginZ), Quaternion.identity);
            record.MeshCollider.sharedMesh = null;
            record.MeshCollider.sharedMesh = record.Mesh;
            record.Identity = identity;
            record.Ready = true;
            record.Reserved = false;
            record.LastUse = Time.frameCount;
        }

        private void AbortUncookedTargets(SnapshotBatch batch)
        {
            if (batch?.Tiles == null) return;
            foreach (TileTarget tile in batch.Tiles)
            {
                if (tile.Record == null) continue;
                tile.Record.Reserved = false;
                if (!tile.Record.Ready) tileCache.Remove(tile.Identity);
            }
        }

        private void EnsureWorldRoot()
        {
            if (worldRoot != null) return;
            worldRoot = new GameObject("GPU Terrain Collider World Root");
            worldRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            worldRoot.transform.localScale = Vector3.one;
            if (Application.isPlaying) DontDestroyOnLoad(worldRoot);
        }

        private void AllocateSnapshotBuffers()
        {
            if (!configured || outstandingRequests != 0 || snapshotMetadata != null || snapshotHeights != null)
                return;

            long heightBytesPerTile = (long)vertexCount * sizeof(float);
            long snapshotBudgetBytes = (long)snapshotMemoryBudgetMb * 1024 * 1024;
            int heightCapacity = (int)Math.Min(int.MaxValue, snapshotBudgetBytes / (heightBytesPerTile + 24));

            long approxMeshBytes = (long)vertexCount * 12L +
                                   (long)(rowLength - 1) * (rowLength - 1) * 6L * sizeof(int);
            long colliderBudgetBytes = (long)colliderMemoryBudgetMb * 1024 * 1024;
            int recordCapacity = (int)Math.Min(int.MaxValue, colliderBudgetBytes / Math.Max(1L, approxMeshBytes * 2L));
            if (heightCapacity < 1 || recordCapacity < 2)
            {
                configured = false;
                Debug.LogError("GPU terrain collision tile resolution exceeds the configured memory budget.", this);
                return;
            }
            effectiveRecordLimit = (int)Math.Min(Math.Max(2L, (long)maxCachedTiles * 2), recordCapacity);
            int memoryBoundBatchCapacity = Math.Max(1, effectiveRecordLimit / 2);
            EffectiveSnapshotCapacity = Math.Max(1, Math.Min(snapshotCapacity,
                Math.Min(heightCapacity, memoryBoundBatchCapacity)));

            long totalHeightValues = (long)EffectiveSnapshotCapacity * vertexCount;
            if (totalHeightValues > int.MaxValue)
            {
                EffectiveSnapshotCapacity = (int)Math.Max(1, int.MaxValue / Math.Max(1, vertexCount));
                totalHeightValues = (long)EffectiveSnapshotCapacity * vertexCount;
            }

            snapshotMetadata = new ComputeBuffer(2 + EffectiveSnapshotCapacity * 6, sizeof(uint), ComputeBufferType.Structured);
            snapshotHeights = new ComputeBuffer((int)totalHeightValues, sizeof(float), ComputeBufferType.Structured);
            workingVertices = new Vector3[vertexCount];
            workingTriangles = new int[(rowLength - 1) * (rowLength - 1) * 6];
            int triangle = 0;
            for (int z = 0; z < rowLength - 1; z++)
            for (int x = 0; x < rowLength - 1; x++)
            {
                int lowerLeft = z * rowLength + x;
                int upperLeft = lowerLeft + rowLength;
                int lowerRight = lowerLeft + 1;
                int upperRight = upperLeft + 1;
                workingTriangles[triangle++] = lowerLeft;
                workingTriangles[triangle++] = upperLeft;
                workingTriangles[triangle++] = lowerRight;
                workingTriangles[triangle++] = lowerRight;
                workingTriangles[triangle++] = upperLeft;
                workingTriangles[triangle++] = upperRight;
            }
            Debug.Log($"GPU terrain colliders ready: snapshot capacity {EffectiveSnapshotCapacity}, record limit {effectiveRecordLimit}, {vertexCount} samples per tile.", this);
        }

        private void FinishRequest()
        {
            outstandingRequests = Math.Max(0, outstandingRequests - 1);
            if (outstandingRequests != 0) return;
            if (resourcesRetireRequested) ReleaseSnapshotBuffers();
            if (runtimeActive && configured && snapshotMetadata == null) AllocateSnapshotBuffers();
        }

        private void ReleaseSnapshotBuffers()
        {
            snapshotMetadata?.Release();
            snapshotHeights?.Release();
            snapshotMetadata = null;
            snapshotHeights = null;
            workingVertices = null;
            workingTriangles = null;
            resourcesRetireRequested = false;
        }

        /// <summary>Stops dispatches and drains async requests without waiting on the GPU.</summary>
        public void ShutdownFromTerrain()
        {
            configured = false;
            RetireRuntime();
        }

        private void RetireRuntime()
        {
            runtimeActive = false;
            resourceGeneration++;
            processingBatch = null;
            snapshotInFlight = false;
            nextSnapshotTime = 0;
            resourcesRetireRequested = true;
            ClearCachedColliders();
            if (outstandingRequests == 0) ReleaseSnapshotBuffers();
        }

        private void OnDisable()
        {
            RetireRuntime();
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            configured = false;
            RetireRuntime();
            if (worldRoot != null) DestroyUnityObject(worldRoot);
            if (Instance == this) Instance = null;
        }

        private void ClearCachedColliders()
        {
            if (worldRoot != null) worldRoot.SetActive(false);
            foreach (TileRecord record in allRecords)
            {
                if (record.Object != null) DestroyUnityObject(record.Object);
                if (record.Mesh != null) DestroyUnityObject(record.Mesh);
            }
            allRecords.Clear();
            tileCache.Clear();
            activeTiles.Clear();
        }

        private static void DestroyUnityObject(UnityEngine.Object value)
        {
            if (value == null) return;
    #if UNITY_EDITOR
            if (!Application.isPlaying) DestroyImmediate(value);
            else Destroy(value);
    #else
            Destroy(value);
    #endif
        }

        private static bool Contains(TileIdentity identity, float x, float z) =>
            x >= identity.OriginX && x <= identity.OriginX + identity.Size &&
            z >= identity.OriginZ && z <= identity.OriginZ + identity.Size;

        private static float ReadFloat(uint value)
        {
            FloatUIntUnion union = new() { UInt = value };
            return union.Float;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit)]
        private struct FloatUIntUnion
        {
            [System.Runtime.InteropServices.FieldOffset(0)] public uint UInt;
            [System.Runtime.InteropServices.FieldOffset(0)] public float Float;
        }

        private readonly struct TileIdentity : IEquatable<TileIdentity>
        {
            public readonly float OriginX;
            public readonly float OriginZ;
            public readonly float Size;
            public readonly int Level;

            public TileIdentity(float originX, float originZ, float size, int level)
            {
                OriginX = originX;
                OriginZ = originZ;
                Size = size;
                Level = level;
            }

            public bool Equals(TileIdentity other) => OriginX.Equals(other.OriginX) &&
                OriginZ.Equals(other.OriginZ) && Size.Equals(other.Size) && Level == other.Level;
            public override bool Equals(object obj) => obj is TileIdentity other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(OriginX, OriginZ, Size, Level);
        }

        private sealed class TileRecord
        {
            public GameObject Object;
            public MeshCollider MeshCollider;
            public Mesh Mesh;
            public TileIdentity Identity;
            public bool Ready;
            public bool Reserved;
            public bool Active;
            public int LastUse;
        }

        private struct TileTarget
        {
            public TileIdentity Identity;
            public uint Morton;
            public int SourceIndex;
            public int SnapshotIndex;
            public bool NeedsHeights;
            public bool HasHeights;
            public TileRecord Record;
            public float[] Heights;
        }

        private sealed class SnapshotBatch
        {
            public TileTarget[] Tiles;
            public int NextTileToCook;
            public int PendingRanges;
            public bool ReadbacksComplete;
            public bool Failed;
        }
    }
}
