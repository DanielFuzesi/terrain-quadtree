using UnityEngine;
using UnityEngine.Rendering;

namespace DanielFuzesi.Terrain.Quadtree
{
    /// <summary>Names, formats and sizes shared by the quadtree, height sources and leaf materials.</summary>
    public static class TerrainLeafLayout
    {
        /// <summary>Height kernels are [numthreads(8,8,1)]; id.xy is the texel, id.z the index into write_list.</summary>
        public const int GenerationGroupSize = 8;

        public const string HeightNormalName = "_TexArray";
        public const string SurfaceMaskName = "_ErosionMaskArray";
        public const string LayerWeightsComputeName = "biome_weights_buffer";
        public const string LayerWeightsMaterialName = "biome_weights";

        public static readonly int HeightNormalId = Shader.PropertyToID(HeightNormalName);
        public static readonly int SurfaceMaskId = Shader.PropertyToID(SurfaceMaskName);
        public static readonly int LayerWeightsComputeId = Shader.PropertyToID(LayerWeightsComputeName);
        public static readonly int LayerWeightsMaterialId = Shader.PropertyToID(LayerWeightsMaterialName);
        public static readonly int NodeCountId = Shader.PropertyToID("node_count");
        public static readonly int ActiveLeavesId = Shader.PropertyToID("write_list");
        public static readonly int QuadtreePositionId = Shader.PropertyToID("quadtree_position");
        public static readonly int RegenerateId = Shader.PropertyToID("regenerate");
        public static readonly int MaxTerrainHeightId = Shader.PropertyToID("maxTerrainHeight");
        public static readonly int ElementsPerTextureId = Shader.PropertyToID("elements_per_texture");
        public static readonly int RowLengthId = Shader.PropertyToID("rowLength");
        public static readonly int PlaneSizeId = Shader.PropertyToID("plane_size");
        public static readonly int QuadtreeSizeId = Shader.PropertyToID("quadtree_size");
        public static readonly int NormalSampleStepId = Shader.PropertyToID("normal_sample_step");

        /// <summary>Index into the layer-weight buffer; same formula as the material's get_biome_weight_index.</summary>
        public static int LayerWeightIndex(int x, int y, int leafIndex, int layer, int rowLength, int layerCount)
            => (y * rowLength + x) * layerCount + leafIndex * rowLength * rowLength * layerCount + layer;

        /// <summary>Height and normal per leaf: ARGBFloat Tex2DArray, random write, no mips, Trilinear, Clamp.</summary>
        public static RenderTexture CreateHeightNormal(int rowLength, int maxSize)
        {
            var texture = new RenderTexture(rowLength, rowLength, 0, RenderTextureFormat.ARGBFloat)
            {
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = maxSize,
                enableRandomWrite = true,
                useMipMap = false,
                autoGenerateMips = false,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            texture.Create();
            return texture;
        }

        /// <summary>Surface mask per leaf: RGHalf, same dimensions, Bilinear, Clamp.</summary>
        public static RenderTexture CreateSurfaceMask(int rowLength, int maxSize)
        {
            var texture = new RenderTexture(rowLength, rowLength, 0, RenderTextureFormat.RGHalf)
            {
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = maxSize,
                enableRandomWrite = true,
                useMipMap = false,
                autoGenerateMips = false,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            texture.Create();
            return texture;
        }

        /// <summary>Layer weights per leaf texel: rowLength * rowLength * layerCount * maxSize floats, Structured.</summary>
        public static ComputeBuffer CreateLayerWeights(int rowLength, int layerCount, int maxSize)
        {
            return new ComputeBuffer(rowLength * rowLength * layerCount * maxSize, sizeof(float), ComputeBufferType.Structured);
        }

        /// <summary>False (with a message) when the kernel is missing, unsupported, or not 8x8x1.</summary>
        public static bool IsGenerationKernel(ComputeShader shader, int kernel, out string error)
        {
            if (shader == null)
            {
                error = "The height kernel's compute shader is missing.";
                return false;
            }
            if (kernel < 0)
            {
                error = $"The compute shader {shader.name} has no such height kernel.";
                return false;
            }
            if (!shader.IsSupported(kernel))
            {
                error = $"The height kernel {kernel} of {shader.name} is not supported on this device or failed to compile.";
                return false;
            }
            shader.GetKernelThreadGroupSizes(kernel, out uint x, out uint y, out uint z);
            if (x != GenerationGroupSize || y != GenerationGroupSize || z != 1)
            {
                error = $"The height kernel {kernel} of {shader.name} is [numthreads({x},{y},{z})]; height kernels must be [numthreads(8,8,1)].";
                return false;
            }
            error = null;
            return true;
        }
    }
}
