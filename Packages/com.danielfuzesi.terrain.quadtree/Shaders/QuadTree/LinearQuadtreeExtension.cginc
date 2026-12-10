#ifndef LINEAR_QUADTREE_EXTENSION_INCLUDED
#define LINEAR_QUADTREE_EXTENSION_INCLUDED

// Extension methods needed to generate the linear quadtree

#ifndef VALID_CHUNK_INDEX_MANAGER_INCLUDED
#include "../Common/LifoStack.cginc"
#endif

// Data structure holding the morton code and level for the quadtree
struct QuadTreeKey {
    uint morton;
    uint level;
    uint gen;
    float2 ws_position; // Needed to check if node noise needs to be regenerated
    int index; // Index in the texture array
};

// Ping pong buffers holding the keys
StructuredBuffer<QuadTreeKey> read_list; // Input nodes
RWStructuredBuffer<QuadTreeKey> write_list; // Output nodes

uint buffer_max_size; // max size of the read/write buffers
uint max_level; // max lod level
float2 quadtree_position; // quadtree uv position in world space

// Atomic counter buffers
RWStructuredBuffer<uint> node_count; // current, last, culled

// Retrieve the local node scale
float get_node_scale(QuadTreeKey key) {
    return (1.0f / (1 << key.level));
}

// Retrieve the local node position
float2 get_node_translation(QuadTreeKey key, float scale) {
    uint x = 0;
    uint y = 0;

    for (uint i = 0; i < key.level; ++i) {
        uint bits = (key.morton >> (i * 2)) & 0x3;
        x |= (bits & 0x1) << i;
        y |= ((bits >> 1) & 0x1) << i;
    }

    float2 pos = float2(x, y) * scale;

    pos.y = 1.0 - pos.y - scale;

    return pos;
}

// Generate the children for a specific quadtree key
void generate_children(QuadTreeKey parentKey, out QuadTreeKey children[4]) {
    uint morton = parentKey.morton;
    uint level = parentKey.level;
    
    for (uint i = 0; i < 4; i++) {
        QuadTreeKey key;
        uint childMorton = (morton << 2) | i;
        uint childLevel = level + 1;
        
        key.morton = childMorton;
        key.level = childLevel;
        key.gen = 0; // Reset generation for new children
        key.index = -1;
        key.ws_position = get_node_translation(key, get_node_scale(key)) + quadtree_position;

        children[i] = key;
    }
}

// Check if key is the top left child
// Usually used with merge function to merge only once and avoid duplicate keys
bool is_upper_left_child(QuadTreeKey key) {
    return ((key.morton & 3) == 0);
}

// Retrieve the parent key or root node at lowest lod
QuadTreeKey get_parent_key(QuadTreeKey key) {
    if (key.level <= 0) return key;

    QuadTreeKey parent;
    parent.morton = key.morton >> 2;
    parent.level = key.level - 1;
    parent.gen = 0; // Reset generation for parent
    parent.index = -1;
    parent.ws_position = get_node_translation(parent, get_node_scale(parent)) + quadtree_position;

    return parent;
}

// Merge the node via the top left child
void merge(QuadTreeKey key) {
    // Only free the index if it's valid
    if (key.index >= 0) {
        Push(key.index);
    }

    if (is_upper_left_child(key)) {
        QuadTreeKey parentKey = get_parent_key(key);
        
        uint id;
        InterlockedAdd(node_count[0], 1, id);

        // OVERFLOW PROTECTION: Check if we're exceeding buffer size
        if (id < buffer_max_size) {
            write_list[id] = parentKey;
        }
    }
}

// Keep the node
void keep(QuadTreeKey key) {
    uint id;
    InterlockedAdd(node_count[0], 1, id);

    // OVERFLOW PROTECTION: Check if we're exceeding buffer size
    if (id < buffer_max_size) {
        write_list[id] = key;
    }
}

// Split the node into 4 new children
void split(QuadTreeKey key) {
    if (key.level >= max_level) {
        keep(key);
        return;
    }

    // Only free the index if it's valid
    if (key.index >= 0) {
        Push(key.index);
    }
    
    QuadTreeKey children[4];
    generate_children(key, children);

    for (uint i = 0; i < 4; i++) {        
        uint id;
        InterlockedAdd(node_count[0], 1, id);

        // OVERFLOW PROTECTION: Check if we're exceeding buffer size
        if (id < buffer_max_size) {
            write_list[id] = children[i];
        } else {
            // If we hit the buffer limit, stop subdividing
            // This creates a natural LOD fallback
            break;
        }
    }
}

#endif // LINEAR_QUADTREE_EXTENSION_INCLUDED
