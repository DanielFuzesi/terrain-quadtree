using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree.Tests
{
    public class LeafContractTests
    {
        private const string ProbePath = "Packages/com.danielfuzesi.terrain.quadtree/Tests/Editor/Shaders/LeafContractProbe.compute";
        private const int ProbeSide = 72;

        private static ComputeShader LoadProbe()
        {
            var probe = AssetDatabase.LoadAssetAtPath<ComputeShader>(ProbePath);
            Assert.IsNotNull(probe, "Could not load " + ProbePath);
            return probe;
        }

        [Test]
        public void BindingsReachKernel()
        {
            if (!SystemInfo.supportsComputeShaders) Assert.Ignore("No compute support.");
            ComputeShader probe = LoadProbe();
            int kernel = probe.FindKernel("probe_bindings");
            ComputeBuffer counters = GpuTestUtility.Counters(3);
            ComputeBuffer list = GpuTestUtility.KeyBuffer(GpuTestUtility.Key(6, 2, 0, 1));
            ComputeBuffer args = GpuTestUtility.DispatchArgs(65, 1);
            ComputeBuffer output = new ComputeBuffer(13, sizeof(float));
            TerrainLeafResources leaves = null;
            try
            {
                leaves = TerrainLeafResources.Allocate(4, 64, 1024, 2, 500f, 16f, TerrainLeafChannels.None, 0, counters);
                leaves.BindGenerationInputs(probe, kernel);
                new TerrainLeafFrame(list, args, new Vector2(0.25f, -0.5f), true).BindPerFrame(probe, kernel);
                probe.SetBuffer(kernel, "probe_out", output);
                probe.Dispatch(kernel, 1, 1, 1);
                float[] v = GpuTestUtility.Read<float>(output);
                Assert.AreEqual(64f, v[0], "plane_size");
                Assert.AreEqual(1024f, v[1], "quadtree_size");
                Assert.AreEqual(65f, v[2], "rowLength");
                Assert.AreEqual(500f, v[3], "maxTerrainHeight");
                Assert.AreEqual(16f, v[4], "normal_sample_step");
                Assert.AreEqual(1f, v[5], "regenerate");
                Assert.AreEqual(0.25f, v[6], "quadtree_position.x");
                Assert.AreEqual(-0.5f, v[7], "quadtree_position.y");
                Assert.AreEqual(3f, v[8], "node_count[1]");
                Assert.AreEqual(6f, v[9], "write_list[0].morton");
                Assert.AreEqual(2f, v[10], "write_list[0].level");
                Assert.AreEqual(65f, v[11], "_TexArray width");
                Assert.AreEqual(4f, v[12], "_TexArray elements");
            }
            finally
            {
                leaves?.Release();
                counters.Release();
                list.Release();
                args.Release();
                output.Release();
            }
        }

        [Test]
        public void LeafBeginSkipsCachedLeaves()
        {
            if (!SystemInfo.supportsComputeShaders) Assert.Ignore("No compute support.");
            ComputeShader probe = LoadProbe();
            int kernel = probe.FindKernel("probe_begin");
            // Key 2 (level 1, morton 1) sits at UV (0.5, 0.5) with the quadtree at the origin.
            var cachedPosition = new Vector2(0.5f, 0.5f);
            ComputeBuffer counters = GpuTestUtility.Counters(3);
            ComputeBuffer list = GpuTestUtility.KeyBuffer(
                GpuTestUtility.Key(0, 0, 0, 0),
                GpuTestUtility.Key(0, 1, 0, -1),
                GpuTestUtility.Key(1, 1, 1, 2, cachedPosition),
                GpuTestUtility.Key(2, 1, 0, 3));
            ComputeBuffer args = GpuTestUtility.DispatchArgs(65, 3);
            ComputeBuffer output = new ComputeBuffer(4 * ProbeSide * ProbeSide, sizeof(float) * 4);
            TerrainLeafResources leaves = null;
            try
            {
                leaves = TerrainLeafResources.Allocate(4, 64, 1024, 2, 500f, 16f, TerrainLeafChannels.None, 0, counters);
                leaves.BindGenerationInputs(probe, kernel);
                probe.SetBuffer(kernel, "begin_out", output);

                new TerrainLeafFrame(list, args, Vector2.zero, false).BindPerFrame(probe, kernel);
                probe.Dispatch(kernel, 9, 9, 4);
                Vector4[] cached = GpuTestUtility.Read<Vector4>(output);

                new TerrainLeafFrame(list, args, Vector2.zero, true).BindPerFrame(probe, kernel);
                probe.Dispatch(kernel, 9, 9, 4);
                Vector4[] regenerated = GpuTestUtility.Read<Vector4>(output);

                for (int y = 0; y < ProbeSide; y++)
                for (int x = 0; x < ProbeSide; x++)
                {
                    bool inside = x <= 64 && y <= 64;
                    Vector4 root = cached[Index(0, x, y)];
                    Assert.AreEqual(inside ? 1f : 0f, root.x, $"root texel ({x}, {y})");
                    if (inside)
                    {
                        Assert.AreEqual(x * 16f, root.y, 1e-3f, $"root P.x ({x}, {y})");
                        Assert.AreEqual(y * 16f, root.z, 1e-3f, $"root P.y ({x}, {y})");
                        Assert.AreEqual(16f, root.w, 1e-3f, "root step");
                    }
                    Assert.AreEqual(0f, cached[Index(1, x, y)].x, $"key with no slot ({x}, {y})");
                    Assert.AreEqual(0f, cached[Index(2, x, y)].x, $"cached key, regenerate 0 ({x}, {y})");
                    Assert.AreEqual(inside ? 1f : 0f, regenerated[Index(2, x, y)].x, $"cached key, regenerate 1 ({x}, {y})");
                    Assert.AreEqual(0f, cached[Index(3, x, y)].x, $"key beyond the count ({x}, {y})");
                    Assert.AreEqual(0f, regenerated[Index(3, x, y)].x, $"key beyond the count, regenerate 1 ({x}, {y})");
                }
            }
            finally
            {
                leaves?.Release();
                counters.Release();
                list.Release();
                args.Release();
                output.Release();
            }
        }

        private static int Index(int z, int x, int y) => (z * ProbeSide + y) * ProbeSide + x;
    }
}
