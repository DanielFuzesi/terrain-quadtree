using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DanielFuzesi.Terrain.Quadtree.Samples
{
    /// <summary>Tints each level of detail of the leaf debug shader with its own pastel colour. Press T to toggle.</summary>
    public sealed class EndlessDemoLodTint : MonoBehaviour
    {
        private static readonly int LodTintId = Shader.PropertyToID("_TerrainLeafLodTint");

        [SerializeField] private bool tintLevels = true;

        private float applied = -1f;

        public bool TintLevels
        {
            get => tintLevels;
            set => tintLevels = value;
        }

        private void OnEnable()
        {
            Apply(true);
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame) tintLevels = !tintLevels;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.T)) tintLevels = !tintLevels;
#endif
            Apply(false);
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(LodTintId, 0f);
            applied = -1f;
        }

        private void Apply(bool force)
        {
            float value = tintLevels ? 1f : 0f;
            if (!force && value == applied) return;
            Shader.SetGlobalFloat(LodTintId, value);
            applied = value;
        }
    }
}
