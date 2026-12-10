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
    public struct BuildVertices : IJobFor {
      [WriteOnly] public NativeArray<float3> Vertices;
      public int N; // chunkNxNSize

      public void Execute(int vi) {
        int rowSize = N + 1;
        int x = vi % rowSize;
        int z = vi / rowSize;

        float fx = x / (float)N;
        float fz = z / (float)N;
        Vertices[vi] = new float3(fx, 0, fz);
      }
    }
}
