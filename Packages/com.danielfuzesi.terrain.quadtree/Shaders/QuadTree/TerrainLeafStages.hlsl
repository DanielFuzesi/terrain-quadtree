#ifndef TERRAIN_LEAF_STAGES_INCLUDED
#define TERRAIN_LEAF_STAGES_INCLUDED

// Building blocks for a tessellated leaf material. Include after the URP Core library. The including shader
// declares its own domain output struct and the stage entry points with the hull attributes
// ([domain("quad")], [outputcontrolpoints(4)], [outputtopology("triangle_cw")], [partitioning("integer")],
// [patchconstantfunc("CalculateTessellationFactors")]).
#include "LinearQuadtreeExtension.cginc"
#include "TerrainLeafLayout.hlsl"
#include "TerrainLeafStructures.hlsl"
#include "TessellationHelpers.cginc"

// Texture array holding noise and normal map for the terrain
Texture2DArray<float4> _TexArray;
SamplerState terrain_linear_clamp_sampler;

StructuredBuffer<QuadTreeKey> culled_keys;

float4 SampleTerrainHeightNormal(float2 terrainUV, uint keyId)
{
    float2 sampleUV = get_terrain_texel_center_uv(terrainUV);
    return _TexArray.SampleLevel(terrain_linear_clamp_sampler, float3(sampleUV, (float)keyId), 0);
}

VS_OUTPUT terrain_leaf_vertex(appdata v)
{
    VS_OUTPUT o;
    QuadTreeKey key = culled_keys[v.instanceID];

    // Decode uv 0 - 1 scale and translation
    float scale = get_node_scale(key);
    float2 translation = get_node_translation(key, scale);
    float2 position = v.vertex.xz * scale + translation;

    float3 objectPos = float3(position.x, 0, position.y);
    float4 worldPos = float4(objectPos, 1.0f);
    worldPos.xz += quadtree_position;

    o.worldPos = worldPos;
    o.objectPos = objectPos;
    o.uv = v.uv;
    o.key_id = key.index;
    o.scale = scale;

    return o;
}

HS_OUTPUT terrain_leaf_hull(InputPatch<VS_OUTPUT,4> patchVS, uint id)
{
    HS_OUTPUT o;

    o.worldPos = patchVS[id].worldPos;
    o.objectPos = patchVS[id].objectPos;

    // scaling the xz back to world space as height is already in world space
    o.worldPos.xz *= quadtree_size;
    o.objectPos.xz *= quadtree_size;

    o.uv = patchVS[id].uv;
    o.key_id = patchVS[id].key_id;

    return o;
}

// Corner positions and UVs of the patch, the interpolated terrain UV, the height sample and the world position.
float3 terrain_leaf_domain_position(OutputPatch<HS_OUTPUT,4> patch, float2 uv, out float2 texUV)
{
    // Note about patch ordering:
    // bl = patch[0];
    // tl = patch[1];
    // tr = patch[2];
    // br = patch[3];

    // Bilinear interpolation for quad
    float3 p00 = patch[0].worldPos.xyz;
    float3 p10 = patch[1].worldPos.xyz;
    float3 p01 = patch[2].worldPos.xyz;
    float3 p11 = patch[3].worldPos.xyz;
    
    float2 uv00 = patch[0].uv;
    float2 uv10 = patch[1].uv;
    float2 uv01 = patch[2].uv;
    float2 uv11 = patch[3].uv;

    texUV = bilinear_interpolate_xz(uv00, uv10, uv01, uv11, uv);

    // Grid UV is used only for terrain height and biome-weight lookup.
    float4 terrainSample = SampleTerrainHeightNormal(texUV, (uint)patch[0].key_id);
    float3 worldPos = bilinear_interpolate_xyz(p00, p10, p01, p11, uv);
    worldPos.y = terrainSample.w * maxTerrainHeight;
    return worldPos;
}

#endif
