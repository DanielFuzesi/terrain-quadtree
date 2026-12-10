using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    /// <summary>
    /// Shared by every player body: holds it until the GPU terrain colliders cover its position, and
    /// reports where the ground is once per spawn or terrain regeneration so the caller can lift a
    /// body that started below it. The caller applies the lift, since that depends on the body type.
    /// </summary>
    public struct TerrainCoverageGate
    {
        private bool _spawnChecked;
        private int _terrainGeneration;

        public void Reset() => _spawnChecked = false;

        /// <param name="minimumY">NaN unless this call resolved the spawn check; then the lowest valid transform Y.</param>
        public bool IsReady(Transform body, float margin, float footOffset, float skin, out float minimumY)
        {
            minimumY = float.NaN;
            var terrain = LinearQuadTreeManager.Instance;
            if (terrain == null || !terrain.TerrainCollisionsEnabled) return true;
            // The terrain was regenerated in place and may now be above the player: check the spawn again.
            if (_terrainGeneration != terrain.TerrainGeneration)
            {
                _terrainGeneration = terrain.TerrainGeneration;
                _spawnChecked = false;
            }
            var collisions = GpuTerrainColliderManager.Instance;
            if (collisions == null || !collisions.isActiveAndEnabled) return false;
            collisions.Target = body;
            Vector3 position = body.position;
            if (!collisions.IsReadyAt(position, margin)) return false;

            // The scene seed is random: its authored spawn may be below the terrain.
            // Correct only the initial spawn, retaining normal jumping/falling afterwards.
            if (!_spawnChecked)
            {
                int terrainLayer = LayerMask.NameToLayer("Terrain");
                if (terrainLayer < 0) return false;
                var origin = new Vector3(position.x, terrain.MaxTerrainHeight + 100f, position.z);
                if (!Physics.Raycast(origin, Vector3.down, out var hit,
                    terrain.MaxTerrainHeight * 2f + 200f, 1 << terrainLayer, QueryTriggerInteraction.Ignore)) return false;
                minimumY = hit.point.y - footOffset + skin;
                _spawnChecked = true;
            }
            return true;
        }
    }
}
