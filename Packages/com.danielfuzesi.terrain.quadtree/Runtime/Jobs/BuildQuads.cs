using System.Collections;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree
{
    [BurstCompile]
    public struct BuildQuads : IJobFor {
      [NativeDisableParallelForRestriction] public NativeArray<int> QuadIndices;
      public int N; // chunkNxNSize

      public void Execute(int qi) {
        int rowSize = N + 1;
        int x = qi % N;
        int z = qi / N;

        int a = z * rowSize + x;     // bottom-left
        int b = a + 1;               // bottom-right
        int c = a + rowSize;         // top-left
        int d = c + 1;               // top-right

        int bq = qi * 4;
        QuadIndices[bq+0] = a;
        QuadIndices[bq+1] = c;
        QuadIndices[bq+2] = d;
        QuadIndices[bq+3] = b;  
      }
    }
}
