using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    /// <summary>
    /// The level-of-detail tint: a global 0 to 1 amount (_TerrainLeafLodTint) that the Leaf Debug shader and the
    /// wireframe fill read to colour each level with its own pastel colour. Shaders built on the leaf stages can read
    /// it too. Setting it allocates nothing, so it can be animated every frame.
    /// </summary>
    public static class TerrainLodTint
    {
        private static readonly int AmountId = Shader.PropertyToID("_TerrainLeafLodTint");

        public static float Amount
        {
            get => Shader.GetGlobalFloat(AmountId);
            set => Shader.SetGlobalFloat(AmountId, Mathf.Clamp01(value));
        }
    }
}
