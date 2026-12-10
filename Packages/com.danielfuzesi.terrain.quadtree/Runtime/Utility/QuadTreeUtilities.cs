using System.Collections;
using System.Collections.Generic;
using Unity.Burst;
using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    [BurstCompile]
    public class QuadTreeUtilities : MonoBehaviour
    {
        // Return the size of a chunk at specific LOD
        public static float GetQuadSizeAtLOD(int lod, int quadTreeSize)
        {
            // Calculate the size of the node at the requested LOD
            float sizeAtLOD = quadTreeSize / Mathf.Pow(2, lod);

            // Clamp to ensure it's within valid bounds
            return sizeAtLOD;
        }

        // Method to find closest quadtree center point based on a LOD
        public static Vector2 GetClosestQuadTreePosition(Camera cam, int recenterLOD, int maxLevel, int quadTreeSize, Bounds renderBounds, out Vector3 center, out Vector3 position)
        {
            var playerPosition = cam.transform.position;
            var smallestNodeSize = GetQuadSizeAtLOD(Mathf.Clamp(recenterLOD, 0, maxLevel), quadTreeSize);
            var c = new Vector2(Mathf.RoundToInt(QuadtreeMath.RoundOff(playerPosition.x, smallestNodeSize)), Mathf.RoundToInt(QuadtreeMath.RoundOff(playerPosition.z, smallestNodeSize)));

            // Set output parameter to quadtree center
            center = new Vector3(c.x, 0, c.y);

            // Offset for bottom left corner
            c.x -= renderBounds.extents.x;
            c.y -= renderBounds.extents.z;

            // Set output paramter to bottom left corner position
            position = new Vector3(c.x, 0, c.y);

            return c;
        }
    }
}
