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

        [Test]
        public void FrustumPlanesIntoArrayMatchAllocatingVersion()
        {
            var planes = new Vector4[6];
            foreach (Matrix4x4 m in Matrices())
            {
                Vector4[] expected = QuadtreeMath.GetFrustumPlanes(m);
                QuadtreeMath.GetFrustumPlanes(m, planes);
                for (int i = 0; i < 6; i++)
                    for (int c = 0; c < 4; c++)
                        Assert.AreEqual(BitConverter.SingleToInt32Bits(expected[i][c]), BitConverter.SingleToInt32Bits(planes[i][c]),
                            $"plane {i} component {c} of {m}");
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
