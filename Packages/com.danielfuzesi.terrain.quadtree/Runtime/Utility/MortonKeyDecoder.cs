using System.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    public static class MortonKeyDecoder
    {
        public struct QuadTreeKey
        {
            public uint morton;
            public uint level;
            public uint gen;
            public float2 ws_position; // World space position for noise regeneration check
            public int index;
        }

        // Retrieve the local node scale
        public static float GetNodeScale(QuadTreeKey key)
        {
            return 1.0f / (1 << (int)key.level);
        }

        // Retrieve the local node position (UV space: bottom-left origin, flipped Y)
        public static Vector2 GetNodeTranslation(QuadTreeKey key, float scale)
        {
            uint x = 0;
            uint y = 0;

            for (int i = 0; i < key.level; ++i)
            {
                uint bits = (key.morton >> (i * 2)) & 0x3;
                x |= (bits & 0x1u) << i;
                y |= ((bits >> 1) & 0x1u) << i;
            }

            Vector2 pos = new Vector2(x, y) * scale;
            pos.y = 1.0f - pos.y - scale;

            return pos;
        }
    }
}
