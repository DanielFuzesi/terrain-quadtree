using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    /// <summary>Flat ground plus sine hills, computed on the GPU. Needs no other module.</summary>
    public sealed class AnalyticHeightSource : TerrainHeightSource
    {
        private static readonly int BaseHeightId = Shader.PropertyToID("analytic_base_height");
        private static readonly int HillAmplitudeId = Shader.PropertyToID("analytic_hill_amplitude");
        private static readonly int HillWavelengthId = Shader.PropertyToID("analytic_hill_wavelength");

        [SerializeField] private ComputeShader heightsCompute;
        [Tooltip("Height of the flat ground in metres.")]
        [SerializeField] private float baseHeight = 160f;
        [Tooltip("Height of the hills above and below the ground, in metres.")]
        [SerializeField] private float hillAmplitude = 140f;
        [Tooltip("Distance between hill tops, in metres.")]
        [SerializeField, Min(1f)] private float hillWavelength = 1800f;

        private int kernel = -1;

        public override TerrainLeafChannels Channels => TerrainLeafChannels.None;

        public override bool Initialize(TerrainLeafResources leaves)
        {
            if (heightsCompute == null)
            {
                Debug.LogError("The analytic height source needs the AnalyticHeights compute shader.", this);
                return false;
            }
            kernel = heightsCompute.FindKernel("analytic_heights");
            if (!TerrainLeafLayout.IsGenerationKernel(heightsCompute, kernel, out string error))
            {
                Debug.LogError(error, this);
                return false;
            }
            Rebind(leaves);
            return true;
        }

        public override void Rebind(TerrainLeafResources leaves)
        {
            leaves.BindGenerationInputs(heightsCompute, kernel);
            heightsCompute.SetFloat(BaseHeightId, baseHeight);
            heightsCompute.SetFloat(HillAmplitudeId, hillAmplitude);
            heightsCompute.SetFloat(HillWavelengthId, hillWavelength);
        }

        public override void Generate(in TerrainLeafFrame frame)
        {
            frame.BindPerFrame(heightsCompute, kernel);
            heightsCompute.DispatchIndirect(kernel, frame.DispatchArgs);
        }

        /// <summary>Height in metres at a world XZ position, with this component's values.</summary>
        public float SampleHeight(Vector2 worldXZ) => Height(worldXZ, baseHeight, hillAmplitude, hillWavelength);

        /// <summary>C# mirror of analytic_height in AnalyticHeights.compute: keep both identical.</summary>
        public static float Height(Vector2 p, float baseHeight, float hillAmplitude, float hillWavelength)
        {
            float f = 6.2831853f / Mathf.Max(hillWavelength, 1f);
            float a = Mathf.Sin(p.x * f) * Mathf.Cos(p.y * f);
            float b = Mathf.Sin((p.x * 0.6f + p.y * 0.8f) * f * 2.3f + 1.7f);
            return baseHeight + hillAmplitude * (0.65f * a + 0.35f * b);
        }
    }
}
