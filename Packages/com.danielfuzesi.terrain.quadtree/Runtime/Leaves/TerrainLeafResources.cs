using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    /// <summary>The per-leaf GPU resources and dimensions a height source writes into.</summary>
    public sealed class TerrainLeafResources
    {
        public int MaxSize { get; }
        public int RowLength { get; }          // texels per leaf row
        public int PlaneSize { get; }          // quads per leaf row
        public int QuadTreeSize { get; }       // metres covered by the root leaf
        public int MaxLevel { get; }
        public int LayerWeightCount { get; }   // 0 when LayerWeights is not allocated
        public float MaxTerrainHeight { get; }
        public float NormalSampleStep { get; }
        public TerrainLeafChannels Channels { get; }
        public RenderTexture HeightNormal { get; private set; }   // "_TexArray"
        public RenderTexture SurfaceMask { get; private set; }    // "_ErosionMaskArray" or null
        public ComputeBuffer LayerWeights { get; private set; }   // "biome_weights_buffer" / "biome_weights" or null
        public ComputeBuffer NodeCounters { get; }                // "node_count": current, last (= leaf count), culled

        private readonly bool ownsResources;

        /// <summary>Wraps resources the caller owns (used by LinearQuadTreeManager). Release() does nothing for these.</summary>
        public TerrainLeafResources(int maxSize, int rowLength, int planeSize, int quadTreeSize, int maxLevel,
            float maxTerrainHeight, float normalSampleStep, TerrainLeafChannels channels, int layerWeightCount,
            ComputeBuffer nodeCounters, RenderTexture heightNormal, RenderTexture surfaceMask, ComputeBuffer layerWeights)
            : this(maxSize, rowLength, planeSize, quadTreeSize, maxLevel, maxTerrainHeight, normalSampleStep, channels,
                layerWeightCount, nodeCounters, heightNormal, surfaceMask, layerWeights, false)
        {
        }

        private TerrainLeafResources(int maxSize, int rowLength, int planeSize, int quadTreeSize, int maxLevel,
            float maxTerrainHeight, float normalSampleStep, TerrainLeafChannels channels, int layerWeightCount,
            ComputeBuffer nodeCounters, RenderTexture heightNormal, RenderTexture surfaceMask, ComputeBuffer layerWeights,
            bool ownsResources)
        {
            MaxSize = maxSize;
            RowLength = rowLength;
            PlaneSize = planeSize;
            QuadTreeSize = quadTreeSize;
            MaxLevel = maxLevel;
            MaxTerrainHeight = maxTerrainHeight;
            NormalSampleStep = normalSampleStep;
            Channels = channels;
            LayerWeightCount = layerWeights != null ? layerWeightCount : 0;
            NodeCounters = nodeCounters;
            HeightNormal = heightNormal;
            SurfaceMask = surfaceMask;
            LayerWeights = layerWeights;
            this.ownsResources = ownsResources;
        }

        /// <summary>Allocates the channel resources through TerrainLeafLayout (tests, other modules' demos). Release() frees them; nodeCounters stays the caller's.</summary>
        public static TerrainLeafResources Allocate(int maxSize, int planeSize, int quadTreeSize, int maxLevel,
            float maxTerrainHeight, float normalSampleStep, TerrainLeafChannels channels, int layerWeightCount,
            ComputeBuffer nodeCounters)
        {
            int rowLength = planeSize + 1;
            RenderTexture heightNormal = TerrainLeafLayout.CreateHeightNormal(rowLength, maxSize);
            RenderTexture surfaceMask = (channels & TerrainLeafChannels.SurfaceMask) != 0
                ? TerrainLeafLayout.CreateSurfaceMask(rowLength, maxSize)
                : null;
            ComputeBuffer layerWeights = (channels & TerrainLeafChannels.LayerWeights) != 0 && layerWeightCount > 0
                ? TerrainLeafLayout.CreateLayerWeights(rowLength, layerWeightCount, maxSize)
                : null;
            return new TerrainLeafResources(maxSize, rowLength, planeSize, quadTreeSize, maxLevel, maxTerrainHeight,
                normalSampleStep, channels, layerWeightCount, nodeCounters, heightNormal, surfaceMask, layerWeights, true);
        }

        public void Release()
        {
            if (!ownsResources) return;
            if (HeightNormal != null)
            {
                HeightNormal.Release();
                Object.DestroyImmediate(HeightNormal);
                HeightNormal = null;
            }
            if (SurfaceMask != null)
            {
                SurfaceMask.Release();
                Object.DestroyImmediate(SurfaceMask);
                SurfaceMask = null;
            }
            LayerWeights?.Release();
            LayerWeights = null;
        }

        /// <summary>
        /// Binds the persistent generation inputs, in the order the quadtree always used:
        /// node_count, _TexArray, _ErosionMaskArray (if allocated), biome_weights_buffer (if allocated),
        /// maxTerrainHeight, elements_per_texture, rowLength, plane_size, quadtree_size, normal_sample_step, regenerate = 0.
        /// </summary>
        public void BindGenerationInputs(ComputeShader shader, int kernel)
        {
            shader.SetBuffer(kernel, TerrainLeafLayout.NodeCountId, NodeCounters);
            shader.SetTexture(kernel, TerrainLeafLayout.HeightNormalId, HeightNormal);
            if (SurfaceMask != null) shader.SetTexture(kernel, TerrainLeafLayout.SurfaceMaskId, SurfaceMask);
            if (LayerWeights != null) shader.SetBuffer(kernel, TerrainLeafLayout.LayerWeightsComputeId, LayerWeights);

            shader.SetFloat(TerrainLeafLayout.MaxTerrainHeightId, MaxTerrainHeight);
            shader.SetInt(TerrainLeafLayout.ElementsPerTextureId, RowLength * RowLength);
            shader.SetInt(TerrainLeafLayout.RowLengthId, RowLength);
            shader.SetInt(TerrainLeafLayout.PlaneSizeId, PlaneSize);
            shader.SetInt(TerrainLeafLayout.QuadtreeSizeId, QuadTreeSize);
            // Shared world-space footprint keeps heights and normals identical at shared LOD vertices.
            shader.SetFloat(TerrainLeafLayout.NormalSampleStepId, NormalSampleStep);
            shader.SetInt(TerrainLeafLayout.RegenerateId, 0);
        }
    }
}
