#ifndef TERRAIN_LEAF_LAYOUT_INCLUDED
#define TERRAIN_LEAF_LAYOUT_INCLUDED

uint plane_size;        // quads per leaf row
uint rowLength;         // texels per leaf row (plane_size + 1)
float maxTerrainHeight; // HeightNormal.w * maxTerrainHeight = height in metres

uint2 get_clamped_terrain_grid_index(uint2 index)
{
    uint maxIndex = rowLength > 0 ? min(plane_size, rowLength - 1) : 0;
    return min(index, uint2(maxIndex, maxIndex));
}

// Return the four neighboring terrain vertices and the bilinear interpolation factor.
void get_terrain_grid_sample(float2 localTerrainUV, out uint2 lower, out uint2 upper, out float2 blend)
{
    float2 gridPosition = saturate(localTerrainUV) * (float)plane_size;
    lower = get_clamped_terrain_grid_index((uint2)floor(gridPosition));
    upper = get_clamped_terrain_grid_index(lower + 1u);
    blend = saturate(gridPosition - (float2)lower);
}

// The terrain texture stores normal.xz; y is always positive, so it is rebuilt here.
float3 unpack_terrain_normal(float2 packedNormal)
{
    return float3(packedNormal.x, sqrt(saturate(1.0f - dot(packedNormal, packedNormal))), packedNormal.y);
}

// Terrain arrays have plane_size + 1 texels in each dimension. Sampling their centers
// keeps the linear clamp sampler on the valid endpoint texels at UV 0 and 1.
float2 get_terrain_texel_center_uv(float2 localTerrainUV)
{
    return (saturate(localTerrainUV) * (float)plane_size + 0.5f) / ((float)plane_size + 1.0f);
}

// Bilinear helpers; skipped when UtilityExtensions.cginc of the game was included first.
#ifndef UTILITY_EXTENSIONS_INCLUDED
// Bilinear interpolation in XZ plane
float3 bilinear_interpolate_xyz(float3 bl, float3 tl, float3 tr, float3 br, float2 uv) {
    float3 bottom = lerp(bl, br, uv.x);
    float3 top = lerp(tl, tr, uv.x);
    return lerp(top, bottom, uv.y);
}

// Bilinear interpolation in XZ plane
float2 bilinear_interpolate_xz(float2 bl, float2 tl, float2 tr, float2 br, float2 uv) {
    float2 bottom = lerp(bl, br, uv.x);
    float2 top = lerp(tl, tr, uv.x);
    return lerp(top, bottom, uv.y);
}
#endif

#endif
