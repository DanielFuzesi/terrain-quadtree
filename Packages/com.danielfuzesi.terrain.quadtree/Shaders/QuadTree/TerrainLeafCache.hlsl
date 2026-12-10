#ifndef TERRAIN_LEAF_CACHE_INCLUDED
#define TERRAIN_LEAF_CACHE_INCLUDED

bool is_same_ws_pos(float2 pos1, float2 pos2) {
    return all(abs(pos1 - pos2) < 1e-4f);
}

#endif
