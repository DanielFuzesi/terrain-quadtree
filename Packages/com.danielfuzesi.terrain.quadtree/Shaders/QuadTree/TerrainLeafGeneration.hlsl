#ifndef TERRAIN_LEAF_GENERATION_INCLUDED
#define TERRAIN_LEAF_GENERATION_INCLUDED

// Height-source kernels: [numthreads(8,8,1)], id.xy = texel in the leaf, id.z = index into write_list.
// Start every kernel with terrain_leaf_begin. Does not declare _TexArray, maxTerrainHeight or rowLength:
// the kernel file declares the channels it writes.
#include "LinearQuadtreeExtension.cginc"
#include "TerrainLeafCache.hlsl"

uint plane_size; // number of quads in a row/column
uint quadtree_size;
// Non-zero for one frame after RegenerateTerrain: every leaf is generated again.
uint regenerate;

float2 calculate_position(uint3 id, float scale, float2 node_position, out float step) {
    float x = id.x;
    float y = id.y;

    float node_size_ws = quadtree_size * scale;
    float2 node_position_ws = node_position * quadtree_size;
    step = node_size_ws / plane_size; // step between each vertex in the node

    float2 pos = float2(x, y) * step + node_position_ws; // -step to align edges

    return pos;
}

// Bounds check, key read, slot check, cache skip and position, in this order.
// Returns false when this thread writes nothing.
bool terrain_leaf_begin(uint3 id, out QuadTreeKey node, out float2 P, out float step)
{
    node = (QuadTreeKey)0;
    P = 0.0f;
    step = 0.0f;

    if (id.x > plane_size || id.y > plane_size || id.z >= node_count[1])
        return false;

    node = write_list[id.z];
    int node_index = node.index;

    if (node_index < 0) return false;

    float scale = get_node_scale(node);
    float2 translation = get_node_translation(node, scale);
    float2 node_position = translation + quadtree_position;

    // Check if this exact world position already has generated noise
    if (regenerate == 0 && node.gen > 0 && is_same_ws_pos(node.ws_position, node_position)) {
        return false; // Skip if already generated for this position
    }

    P = calculate_position(id, scale, node_position, step);
    return true;
}

#endif
