using System;
using Unity.Mathematics;
using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    public static class QuadtreeMath
    {
        public static Vector4[] GetFrustumPlanes(Matrix4x4 m)
        {
            var planes = new Vector4[6];
            GetFrustumPlanes(m, planes);
            return planes;
        }

        // Fills the first six entries of a caller's array, so a per frame caller can reuse one array and allocate nothing.
        public static void GetFrustumPlanes(Matrix4x4 m, Vector4[] frustumPlanes)
        {
            if (frustumPlanes == null || frustumPlanes.Length < 6)
                throw new ArgumentException("Needs an array of at least six planes.", nameof(frustumPlanes));

            // Each plane is in the form (A, B, C, D): the plane equation is Ax + By + Cz + D = 0

            // Left
            frustumPlanes[0] = m.GetRow(3) + m.GetRow(0);
            // Right
            frustumPlanes[1] = m.GetRow(3) - m.GetRow(0);
            // Bottom
            frustumPlanes[2] = m.GetRow(3) + m.GetRow(1);
            // Top
            frustumPlanes[3] = m.GetRow(3) - m.GetRow(1);
            // Near
            frustumPlanes[4] = m.GetRow(3) + m.GetRow(2);
            // Far
            frustumPlanes[5] = m.GetRow(3) - m.GetRow(2);

            // Normalize planes
            for (int i = 0; i < 6; i++)
            {
                Vector3 normal = new Vector3(frustumPlanes[i].x, frustumPlanes[i].y, frustumPlanes[i].z);
                float length = normal.magnitude;
                frustumPlanes[i] /= length;
            }
        }

        // Extension method to round I to the nearest multiple of RoundTo
        public static int RoundOff(float I, float roundTo)
        {
            return (int)(math.round(I / roundTo) * roundTo);
        }
    }
}
