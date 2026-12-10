using System.Collections;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    [BurstCompile]
    public class GridMeshGenerator : MonoBehaviour
    {
        public static void GenerateChunkMeshInstance(ref Mesh instancedMesh, int ChunkNxNSize)
        {
            int N = ChunkNxNSize;
            int vertCount = (N + 1) * (N + 1);
            int quadCount = N * N;

            var vertices = new NativeArray<float3>(vertCount, Allocator.TempJob);
            var quadIndices = new NativeArray<int>(quadCount * 4, Allocator.TempJob);

            var vJob = new BuildVertices
            {
                Vertices = vertices,
                N = N
            };
            var h1 = vJob.ScheduleParallel(vertCount, 8, default);

            var qJob = new BuildQuads
            {
                QuadIndices = quadIndices,
                N = N
            };
            var h2 = qJob.ScheduleParallel(quadCount, 8, h1);

            h2.Complete();

            instancedMesh.Clear();
            instancedMesh.SetVertices(vertices);
            instancedMesh.SetIndices(
              quadIndices.ToArray(),
              MeshTopology.Quads,
              0
            );

            instancedMesh.SetUVs(0, GetUVs(vertices));

            instancedMesh.RecalculateNormals();
            instancedMesh.RecalculateUVDistributionMetrics();
            instancedMesh.RecalculateTangents();
            instancedMesh.RecalculateBounds();

            vertices.Dispose();
            quadIndices.Dispose();
        }

        private static NativeArray<float2> GetUVs(NativeArray<float3> vertices)
        {
            var uvs = new NativeArray<float2>(vertices.Length, Allocator.Temp);

            for (int i = 0; i < vertices.Length; i++)
            {
                uvs[i] = new float2(vertices[i].x, vertices[i].z);
            }

            return uvs;
        }
    }
}
