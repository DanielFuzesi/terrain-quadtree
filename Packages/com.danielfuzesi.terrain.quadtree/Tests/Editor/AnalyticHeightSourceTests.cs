using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree.Tests
{
    public class AnalyticHeightSourceTests
    {
        private const string ComputePath = "Packages/com.danielfuzesi.terrain.quadtree/Shaders/QuadTree/AnalyticHeights.compute";

        private static Vector4[] GenerateRootLeaf()
        {
            var go = new GameObject("Analytic Height Source Test") { hideFlags = HideFlags.HideAndDontSave };
            ComputeBuffer counters = GpuTestUtility.Counters(1);
            ComputeBuffer list = GpuTestUtility.KeyBuffer(GpuTestUtility.Key(0, 0, 0, 0));
            ComputeBuffer args = GpuTestUtility.DispatchArgs(65, 1);
            TerrainLeafResources leaves = null;
            try
            {
                var source = go.AddComponent<AnalyticHeightSource>();
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputePath);
                Assert.IsNotNull(compute, "Could not load " + ComputePath);
                var so = new SerializedObject(source);
                so.FindProperty("heightsCompute").objectReferenceValue = compute;
                so.ApplyModifiedPropertiesWithoutUndo();

                leaves = TerrainLeafResources.Allocate(4, 64, 1024, 2, 500f, 16f, TerrainLeafChannels.None, 0, counters);
                Assert.IsTrue(source.Initialize(leaves), "Initialize");
                source.Generate(new TerrainLeafFrame(list, args, Vector2.zero, false));
                return GpuTestUtility.ReadLayer(leaves.HeightNormal, 0);
            }
            finally
            {
                leaves?.Release();
                counters.Release();
                list.Release();
                args.Release();
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void HeightsMatchCpuMirror()
        {
            if (!SystemInfo.supportsComputeShaders) Assert.Ignore("No compute support.");
            Vector4[] texels = GenerateRootLeaf();
            Assert.AreEqual(65 * 65, texels.Length);
            for (int y = 0; y < 65; y++)
            for (int x = 0; x < 65; x++)
            {
                var p = new Vector2(x * 16f, y * 16f);
                float expected = AnalyticHeightSource.Height(p, 160f, 140f, 1800f);
                Assert.AreEqual(expected, texels[y * 65 + x].w * 500f, 0.05f, $"height at texel ({x}, {y})");
            }
        }

        [Test]
        public void NormalsAreUnitLengthAndUpward()
        {
            if (!SystemInfo.supportsComputeShaders) Assert.Ignore("No compute support.");
            Vector4[] texels = GenerateRootLeaf();
            for (int i = 0; i < texels.Length; i++)
            {
                float xz = texels[i].x * texels[i].x + texels[i].y * texels[i].y;
                Assert.Less(xz, 1f, $"normal xz at texel {i}");
                Assert.Greater(Mathf.Sqrt(1f - xz), 0f, $"normal y at texel {i}");
            }
        }
    }
}
