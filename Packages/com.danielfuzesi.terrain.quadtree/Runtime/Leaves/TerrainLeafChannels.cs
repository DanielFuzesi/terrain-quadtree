using System;

namespace DanielFuzesi.Terrain.Quadtree
{
    /// <summary>Optional per-leaf channels a height source asks the quadtree to allocate. HeightNormal always exists.</summary>
    [Flags]
    public enum TerrainLeafChannels
    {
        None = 0,
        SurfaceMask = 1,   // "_ErosionMaskArray", RGHalf
        LayerWeights = 2   // compute "biome_weights_buffer", material "biome_weights"
    }
}
