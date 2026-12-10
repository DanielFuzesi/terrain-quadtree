using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    /// <summary>
    /// Fills the leaf channels for every new or moved leaf. Lives on the LinearQuadTreeManager's GameObject
    /// (or is assigned to its heightSource field). Generate runs once per frame, between the quadtree update
    /// and finalize_nodes, and must make one immediate-mode DispatchIndirect with frame.DispatchArgs and no allocation.
    /// Kernels start with terrain_leaf_begin (TerrainLeafGeneration.hlsl).
    /// </summary>
    public abstract class TerrainHeightSource : MonoBehaviour
    {
        public abstract TerrainLeafChannels Channels { get; }
        public virtual int LayerWeightCount => 0;
        /// <summary>Bind persistent inputs. False: the manager logs and disables itself.</summary>
        public abstract bool Initialize(TerrainLeafResources leaves);
        /// <summary>After RegenerateTerrain or a shader reimport: bind persistent inputs again.</summary>
        public abstract void Rebind(TerrainLeafResources leaves);
        public abstract void Generate(in TerrainLeafFrame frame);
        /// <summary>Extra material bindings; the manager already binds the channels and quadtree uniforms.</summary>
        public virtual void BindMaterial(Material material) { }
        public virtual void Release() { }
    }
}
