using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    /// <summary>How the wireframe is drawn.</summary>
    public enum TerrainWireframeMode
    {
        /// <summary>Lines over the shaded terrain.</summary>
        Overlay = 0,
        /// <summary>Lines on the fill colour, hiding the shaded terrain.</summary>
        WireOnly = 1
    }

    /// <summary>
    /// Debug view: draws the terrain's tessellated triangles (after the hull and domain stages) as thin anti-aliased
    /// lines, so the density change between levels of detail and the crack-free borders show. It is a second draw of
    /// the leaves with its own material; the terrain material is never changed. Disabled, or at opacity 0, it draws
    /// nothing and costs nothing. Opacity, mode and colours can be set every frame without allocating.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Terrain/Terrain Wireframe")]
    // Late in LateUpdate, so values another script sets this frame are drawn this frame.
    [DefaultExecutionOrder(1000)]
    public sealed class TerrainWireframe : MonoBehaviour
    {
        private const string ShaderName = "DanielFuzesi/Terrain Quadtree/Leaf Wireframe";
        private static readonly int ColourId = Shader.PropertyToID("_WireColour");
        private static readonly int FillColourId = Shader.PropertyToID("_WireFillColour");
        private static readonly int WidthId = Shader.PropertyToID("_WireWidth");
        private static readonly int OpacityId = Shader.PropertyToID("_WireOpacity");
        private static readonly int FillId = Shader.PropertyToID("_WireFill");
        private static readonly int FadeStartId = Shader.PropertyToID("_WireFadeStart");

        [Tooltip("The terrain to draw. Empty: LinearQuadTreeManager.Instance.")]
        [SerializeField] private LinearQuadTreeManager manager;
        [Tooltip("The Leaf Wireframe shader of this package.")]
        [SerializeField] private Shader shader;
        [Tooltip("0 hides the wireframe (nothing is drawn), 1 shows it fully.")]
        [SerializeField, Range(0f, 1f)] private float opacity = 1f;
        [SerializeField] private TerrainWireframeMode mode = TerrainWireframeMode.Overlay;
        [SerializeField] private Color lineColour = new Color(0.40f, 0.49f, 0.58f, 1f);
        [Tooltip("Colour behind the lines in Wire Only mode, usually the background colour.")]
        [SerializeField] private Color fillColour = new Color(0.79f, 0.83f, 0.86f, 1f);
        [Tooltip("Line width in pixels.")]
        [SerializeField, Range(0.5f, 4f)] private float lineWidth = 1f;
        [Tooltip("Distance where the lines start to fade, as a fraction of the distance the terrain covers.")]
        [SerializeField, Range(0f, 0.95f)] private float fadeStart = 0.45f;

        private Material material;

        /// <summary>0 to 1. At 0 nothing is drawn.</summary>
        public float Opacity
        {
            get => opacity;
            set => opacity = Mathf.Clamp01(value);
        }

        public TerrainWireframeMode Mode
        {
            get => mode;
            set => mode = value;
        }

        public Color LineColour
        {
            get => lineColour;
            set => lineColour = value;
        }

        public Color FillColour
        {
            get => fillColour;
            set => fillColour = value;
        }

        /// <summary>Line width in pixels.</summary>
        public float LineWidth
        {
            get => lineWidth;
            set => lineWidth = Mathf.Max(0.5f, value);
        }

        public LinearQuadTreeManager Manager
        {
            get => manager;
            set => manager = value;
        }

#if UNITY_EDITOR
        private void Reset()
        {
            shader = Shader.Find(ShaderName);
        }
#endif

        private void OnEnable()
        {
            if (shader == null) shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError("TerrainWireframe needs the " + ShaderName + " shader.", this);
                enabled = false;
                return;
            }
            if (!SystemInfo.supportsGeometryShaders || !SystemInfo.supportsTessellationShaders)
            {
                Debug.LogWarning("TerrainWireframe needs geometry and tessellation shaders, which this graphics device does not support.", this);
                enabled = false;
                return;
            }
            if (!shader.isSupported)
            {
                Debug.LogWarning("TerrainWireframe: the Leaf Wireframe shader is not supported on this graphics device.", this);
                enabled = false;
                return;
            }
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        private void OnDisable()
        {
            if (material == null) return;
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
            material = null;
        }

        // After the manager's Update, which sets this frame's uniforms on the terrain material.
        private void LateUpdate()
        {
            if (opacity <= 0f || material == null) return;
            LinearQuadTreeManager target = manager != null ? manager : LinearQuadTreeManager.Instance;
            if (target == null) return;
            material.SetColor(ColourId, lineColour);
            material.SetColor(FillColourId, fillColour);
            material.SetFloat(WidthId, lineWidth);
            material.SetFloat(OpacityId, opacity);
            material.SetFloat(FillId, mode == TerrainWireframeMode.WireOnly ? 1f : 0f);
            material.SetFloat(FadeStartId, fadeStart);
            target.DrawLeaves(material);
        }
    }
}
