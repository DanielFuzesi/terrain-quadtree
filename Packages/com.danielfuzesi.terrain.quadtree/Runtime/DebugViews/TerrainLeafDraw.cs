using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    /// <summary>
    /// Copies what the leaf stages (TerrainLeafStages.hlsl) read from the terrain material to a second material, so a
    /// debug draw of the same leaves gets the same tessellation. Property IDs are cached; nothing allocates.
    /// </summary>
    internal static class TerrainLeafDraw
    {
        private static readonly int CulledKeysId = Shader.PropertyToID("culled_keys");
        private static readonly int TexArrayId = Shader.PropertyToID("_TexArray");
        private static readonly int CamPosUvId = Shader.PropertyToID("cam_pos_uv");
        private static readonly int QuadtreePositionId = Shader.PropertyToID("quadtree_position");
        private static readonly int MaxTerrainHeightId = Shader.PropertyToID("maxTerrainHeight");
        private static readonly int RTanHFovId = Shader.PropertyToID("rTan_hFOV");
        private static readonly int QuadtreeSizeId = Shader.PropertyToID("quadtree_size");
        private static readonly int CoveredDistanceId = Shader.PropertyToID("terrain_covered_distance");
        private static readonly int PlaneSizeId = Shader.PropertyToID("plane_size");
        private static readonly int RowLengthId = Shader.PropertyToID("rowLength");
        private static readonly int KId = Shader.PropertyToID("k");

        public static void CopyBindings(Material source, Material target, ComputeBuffer culledKeys, Texture heightNormal)
        {
            target.SetBuffer(CulledKeysId, culledKeys);
            target.SetTexture(TexArrayId, heightNormal);
            target.SetVector(CamPosUvId, source.GetVector(CamPosUvId));
            target.SetVector(QuadtreePositionId, source.GetVector(QuadtreePositionId));
            target.SetFloat(MaxTerrainHeightId, source.GetFloat(MaxTerrainHeightId));
            target.SetFloat(RTanHFovId, source.GetFloat(RTanHFovId));
            target.SetFloat(CoveredDistanceId, source.GetFloat(CoveredDistanceId));
            target.SetInt(QuadtreeSizeId, source.GetInt(QuadtreeSizeId));
            target.SetInt(PlaneSizeId, source.GetInt(PlaneSizeId));
            target.SetInt(RowLengthId, source.GetInt(RowLengthId));
            target.SetInt(KId, source.GetInt(KId));
        }
    }
}
