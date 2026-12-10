using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    /// <summary>What a height source needs for this frame's generation dispatch.</summary>
    public readonly struct TerrainLeafFrame
    {
        public readonly ComputeBuffer ActiveLeaves;   // "write_list" this frame
        public readonly ComputeBuffer DispatchArgs;   // x, y = ceil(RowLength / 8), z = leaf count (written on the GPU by copy_pass)
        public readonly Vector2 QuadTreePositionUV;   // "quadtree_position"
        public readonly bool Regenerate;              // true for the one frame after RegenerateTerrain

        public TerrainLeafFrame(ComputeBuffer activeLeaves, ComputeBuffer dispatchArgs, Vector2 quadTreePositionUV, bool regenerate)
        {
            ActiveLeaves = activeLeaves;
            DispatchArgs = dispatchArgs;
            QuadTreePositionUV = quadTreePositionUV;
            Regenerate = regenerate;
        }

        /// <summary>SetBuffer(kernel, write_list); SetVector(quadtree_position); SetInt(regenerate). No allocation.</summary>
        public void BindPerFrame(ComputeShader shader, int kernel)
        {
            shader.SetBuffer(kernel, TerrainLeafLayout.ActiveLeavesId, ActiveLeaves);
            shader.SetVector(TerrainLeafLayout.QuadtreePositionId, (Vector4)QuadTreePositionUV);
            shader.SetInt(TerrainLeafLayout.RegenerateId, Regenerate ? 1 : 0);
        }
    }
}
