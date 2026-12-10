using System.Runtime.InteropServices;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace DanielFuzesi.Terrain.Quadtree.Tests
{
    internal static class GpuTestUtility
    {
        public static ComputeBuffer KeyBuffer(params MortonKeyDecoder.QuadTreeKey[] keys)
        {
            var buffer = new ComputeBuffer(keys.Length, Marshal.SizeOf<MortonKeyDecoder.QuadTreeKey>(), ComputeBufferType.Structured);
            buffer.SetData(keys);
            return buffer;
        }

        public static ComputeBuffer Counters(uint leafCount)
        {
            var buffer = new ComputeBuffer(3, sizeof(uint), ComputeBufferType.Structured);
            buffer.SetData(new uint[] { 0, leafCount, 0 });
            return buffer;
        }

        public static ComputeBuffer DispatchArgs(int rowLength, uint leafCount)
        {
            uint groups = (uint)Mathf.CeilToInt(rowLength / (float)TerrainLeafLayout.GenerationGroupSize);
            var buffer = new ComputeBuffer(3, sizeof(uint), ComputeBufferType.IndirectArguments);
            buffer.SetData(new uint[] { groups, groups, leafCount });
            return buffer;
        }

        public static MortonKeyDecoder.QuadTreeKey Key(uint morton, uint level, uint gen, int index, Vector2 wsPosition = default)
        {
            return new MortonKeyDecoder.QuadTreeKey
            {
                morton = morton, level = level, gen = gen, index = index, ws_position = new float2(wsPosition.x, wsPosition.y)
            };
        }

        public static T[] Read<T>(ComputeBuffer buffer) where T : struct
        {
            AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(buffer);
            request.WaitForCompletion();
            if (request.hasError) throw new System.InvalidOperationException("GPU readback failed.");
            return request.GetData<T>().ToArray();
        }

        public static Vector4[] ReadLayer(RenderTexture texture, int layer)
        {
            AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(texture, 0, 0, texture.width, 0, texture.height, layer, 1);
            request.WaitForCompletion();
            if (request.hasError) throw new System.InvalidOperationException("GPU texture readback failed.");
            return request.GetData<Vector4>().ToArray();
        }
    }
}
