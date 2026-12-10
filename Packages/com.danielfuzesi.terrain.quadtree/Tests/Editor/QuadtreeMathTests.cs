using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace DanielFuzesi.Terrain.Quadtree.Tests
{
    public class QuadtreeMathTests
    {
        private static Matrix4x4[] Matrices()
        {
            Matrix4x4 projection = GL.GetGPUProjectionMatrix(Matrix4x4.Perspective(70, 16f / 9f, 0.3f, 14000), false);
            return new[]
            {
                Matrix4x4.identity,
                Matrix4x4.Perspective(60, 1f, 0.1f, 1000),
                projection * Matrix4x4.TRS(new Vector3(120, -340, 75), Quaternion.Euler(20, 35, 0), Vector3.one)
                    * Matrix4x4.Translate(new Vector3(-8000, 0, -8000)) * Matrix4x4.Scale(new Vector3(16000, 1, 16000)),
                projection * Matrix4x4.TRS(new Vector3(-2.5f, -900, 13), Quaternion.Euler(-10, 250, 5), Vector3.one)
                    * Matrix4x4.Translate(new Vector3(-4000, 0, -4000)) * Matrix4x4.Scale(new Vector3(8000, 1, 8000)),
                Matrix4x4.Ortho(-50, 50, -30, 30, 0.5f, 500),
            };
        }

        // Frozen copy of GetFrustumPlanes as it was before the overload that fills a caller's array. Both current
        // overloads must give the same bits, so a change to the shared body fails the test below.
        private static Vector4[] FrozenAllocatingFrustumPlanes(Matrix4x4 m)
        {
            Vector4[] frustumPlanes = new Vector4[6];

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

            return frustumPlanes;
        }

        [Test]
        public void FrustumPlanesIntoArrayMatchAllocatingVersion()
        {
            var planes = new Vector4[6];
            foreach (Matrix4x4 m in Matrices())
            {
                Vector4[] expected = FrozenAllocatingFrustumPlanes(m);
                Vector4[] allocated = QuadtreeMath.GetFrustumPlanes(m);
                QuadtreeMath.GetFrustumPlanes(m, planes);
                for (int i = 0; i < 6; i++)
                    for (int c = 0; c < 4; c++)
                    {
                        Assert.AreEqual(BitConverter.SingleToInt32Bits(expected[i][c]), BitConverter.SingleToInt32Bits(planes[i][c]),
                            $"plane {i} component {c} of {m}, filled array");
                        Assert.AreEqual(BitConverter.SingleToInt32Bits(expected[i][c]), BitConverter.SingleToInt32Bits(allocated[i][c]),
                            $"plane {i} component {c} of {m}, allocating overload");
                    }
            }
        }

        [Test]
        public void FrustumPlanesIntoArrayAllocatesNothing()
        {
            var planes = new Vector4[6];
            Matrix4x4 m = Matrices()[2];
            QuadtreeMath.GetFrustumPlanes(m, planes);
            Assert.That(() => QuadtreeMath.GetFrustumPlanes(m, planes), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void FrustumPlanesIntoArrayRejectsShortArray()
        {
            Assert.Throws<ArgumentException>(() => QuadtreeMath.GetFrustumPlanes(Matrix4x4.identity, new Vector4[5]));
            Assert.Throws<ArgumentException>(() => QuadtreeMath.GetFrustumPlanes(Matrix4x4.identity, null));
        }
    }
}
