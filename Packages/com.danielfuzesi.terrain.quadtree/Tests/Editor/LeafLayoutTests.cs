using System.Runtime.InteropServices;
using NUnit.Framework;
using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree.Tests
{
    public class LeafLayoutTests
    {
        [Test]
        public void QuadTreeKeyMatchesHlslLayout()
        {
            Assert.AreEqual(24, Marshal.SizeOf<MortonKeyDecoder.QuadTreeKey>());
            Assert.AreEqual(0, (int)Marshal.OffsetOf<MortonKeyDecoder.QuadTreeKey>("morton"));
            Assert.AreEqual(4, (int)Marshal.OffsetOf<MortonKeyDecoder.QuadTreeKey>("level"));
            Assert.AreEqual(8, (int)Marshal.OffsetOf<MortonKeyDecoder.QuadTreeKey>("gen"));
            Assert.AreEqual(12, (int)Marshal.OffsetOf<MortonKeyDecoder.QuadTreeKey>("ws_position"));
            Assert.AreEqual(20, (int)Marshal.OffsetOf<MortonKeyDecoder.QuadTreeKey>("index"));
        }

        [Test]
        public void LayerWeightIndexMatchesMaterialFormula()
        {
            Assert.AreEqual((64 * 65 + 64) * 3 + 255 * 65 * 65 * 3 + 2, TerrainLeafLayout.LayerWeightIndex(64, 64, 255, 2, 65, 3));
            Assert.AreEqual(0, TerrainLeafLayout.LayerWeightIndex(0, 0, 0, 0, 65, 3));
        }

        [Test]
        public void NodeTranslationMatchesHlsl()
        {
            var key = new MortonKeyDecoder.QuadTreeKey { morton = 6, level = 2 };
            float scale = MortonKeyDecoder.GetNodeScale(key);
            Assert.AreEqual(0.25f, scale);
            Assert.AreEqual(new Vector2(0.5f, 0.5f), MortonKeyDecoder.GetNodeTranslation(key, scale));

            var root = new MortonKeyDecoder.QuadTreeKey { morton = 0, level = 0 };
            Assert.AreEqual(Vector2.zero, MortonKeyDecoder.GetNodeTranslation(root, MortonKeyDecoder.GetNodeScale(root)));
        }

        [Test]
        public void RoundOffMatchesOriginal()
        {
            Assert.AreEqual(1000, QuadtreeMath.RoundOff(1234.5f, 1000f));
            Assert.AreEqual(-2000, QuadtreeMath.RoundOff(-1600f, 1000f));
            Assert.AreEqual(3000, QuadtreeMath.RoundOff(3499f, 1000f));
        }
    }
}
